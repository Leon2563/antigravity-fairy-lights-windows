using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace AntigravityFairyLights
{
    public partial class App : Application
    {
        private const string SingleInstanceMutexName = @"Local\AntigravityFairyLights_Win_SingleInstance";

        private Mutex? _singleInstanceMutex;
        private readonly PhysicsEngine _engine = new PhysicsEngine(1100, WindowTracker.DefaultHeadroomDip);
        private readonly SoundSynth _soundSynth = new SoundSynth();
        private readonly WindowTracker _tracker = new WindowTracker();

        private OverlayWindow? _overlayWindow;
        private HotkeyManager? _hotkeyManager;
        private NativeTrayIcon? _trayIcon;

        private DispatcherTimer? _timer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double _lastTickSec;
        private double _lastRenderSec;
        private double _lastFileCheckSec;
        private double _lastInteractionSec;
        private double _lastTrimSec = -100;
        private double? _lastWindowOriginXDip;
        private NativeMethods.POINT? _lastCursorPx;
        private OverlayPlacement _currentPlacement = OverlayPlacement.Hidden();

        private TrackingMode _trackingMode = TrackingMode.TrackAntigravity;
        private bool _lightsEnabled = true;
        private bool _hotkeysEnabled = false; // Default OFF to avoid global shortcut conflicts
        private StateFilePoller _stateFilePoller;
        private readonly string _stateFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".antigravity-fairy-state");

        protected override void OnStartup(StartupEventArgs e)
        {
            // Avoid loading ~47MB Direct3D9 driver DLLs (nvd3dumx/D3DCompiler); layered transparent windows
            // already composite via CPU surface and render 60fps in <1ms on CPU.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            base.OnStartup(e);

            foreach (string arg in e.Args)
            {
                if (arg.Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
                {
                    AutoStartManager.Remove();
                    StopOtherInstances();
                    Shutdown(0);
                    return;
                }
                if (arg.Equals("--diag", StringComparison.OrdinalIgnoreCase))
                {
                    string report = _tracker.BuildDiagnosticReport();
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), "agfl_diag.txt"), report);
                    Shutdown(0);
                    return;
                }
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            if (!createdNew)
            {
                // Wake & strum the already-running instance so double-clicking always gives feedback
                try { File.WriteAllText(_stateFilePath, "strum"); } catch { }
                Shutdown(0);
                return;
            }

            _overlayWindow = new OverlayWindow(_engine);
            _overlayWindow.Show();
            _overlayWindow.HideOverlay();

            if (_overlayWindow.HwndSourceRef != null)
            {
                _hotkeyManager = new HotkeyManager(_overlayWindow.HwndSourceRef, OnHotkey);
                // Global hotkeys are disabled by default; user can opt in via tray menu
                if (_hotkeysEnabled) _hotkeyManager.RegisterAll();
                _trayIcon = new NativeTrayIcon(_overlayWindow.HwndSourceRef, BuildTrayMenu, ToggleLightsEnabled);
            }

            SyncPlacement(applyInertia: false);
            StartLoop();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _timer?.Stop();
            _hotkeyManager?.Dispose();
            _trayIcon?.Dispose();
            _soundSynth.Dispose();
            _overlayWindow?.Close();
            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
            }
            base.OnExit(e);
        }

        private IReadOnlyList<TrayMenuItem> BuildTrayMenu()
        {
            string hk(string key) => _hotkeysEnabled ? $"  (Ctrl+Alt+Shift+{key})" : string.Empty;
            return new[]
            {
                TrayMenuItem.Item(1, _lightsEnabled ? "关闭彩灯显示（暂停）" : "开启彩灯显示", ToggleLightsEnabled),
                TrayMenuItem.Separator(),
                TrayMenuItem.Item(2, $"播放 15 秒演示动画{hk("D")}", TriggerDemo),
                TrayMenuItem.Item(3, $"触发故障与小精灵维修{hk("E")}", TriggerRepair),
                TrayMenuItem.Item(4, "熔断 3 个灯泡（小精灵冲刺）", TriggerMultiFuse),
                TrayMenuItem.Item(5, $"思考脉冲与走钢丝巡逻{hk("T")}", TriggerThinking),
                TrayMenuItem.Item(6, $"翠金庆祝微光{hk("G")}", TriggerPass),
                TrayMenuItem.Item(7, $"拨动全部彩灯{hk("S")}", TriggerStrum),
                TrayMenuItem.Separator(),
                TrayMenuItem.Item(8, "点亮全部彩灯", TriggerAllOn),
                TrayMenuItem.Item(9, $"熄灭全部彩灯{hk("R")}", TriggerAllOff),
                TrayMenuItem.Separator(),
                TrayMenuItem.Item(10, "音效开关", ToggleSound, _soundSynth.IsEnabled),
                TrayMenuItem.Item(16, "启用全局快捷键 (Ctrl+Alt+Shift+...)", ToggleHotkeys, _hotkeysEnabled),
                TrayMenuItem.Item(11, "仅跟踪 Antigravity 窗口（推荐）", () => SelectTrackingMode(TrackingMode.TrackAntigravity), _trackingMode == TrackingMode.TrackAntigravity),
                TrayMenuItem.Item(12, "置顶到屏幕顶部（演示模式）", () => SelectTrackingMode(TrackingMode.PinScreenTop), _trackingMode == TrackingMode.PinScreenTop),
                TrayMenuItem.Item(13, "开机自启动", ToggleAutoStart, AutoStartManager.IsEnabled()),
                TrayMenuItem.Separator(),
                TrayMenuItem.Item(14, "一键卸载并退出...", UninstallAndQuit),
                TrayMenuItem.Item(15, "退出 Antigravity Fairy Lights", () => Shutdown(0)),
            };
        }

        private void RefreshTrayIcon()
        {
            _trayIcon?.Update(
                _lightsEnabled,
                _lightsEnabled
                    ? "Antigravity Fairy Lights - 已开启（双击暂停）"
                    : "Antigravity Fairy Lights - 已暂停（双击开启）");
        }

        private void OnHotkey(HotkeyAction action)
        {
            if (!_lightsEnabled)
            {
                _lightsEnabled = true;
                RefreshTrayIcon();
            }
            WakeHighFps();
            switch (action)
            {
                case HotkeyAction.Demo: TriggerDemo(); break;
                case HotkeyAction.Repair: TriggerRepair(); break;
                case HotkeyAction.Thinking: TriggerThinking(); break;
                case HotkeyAction.Pass: TriggerPass(); break;
                case HotkeyAction.Strum: TriggerStrum(); break;
                case HotkeyAction.ResetOff: TriggerAllOff(); break;
            }
        }

        private void ToggleLightsEnabled()
        {
            _lightsEnabled = !_lightsEnabled;
            if (!_lightsEnabled)
            {
                _overlayWindow?.HideOverlay();
                _lastWindowOriginXDip = null;
                TrimWorkingSetIfDue(force: true);
            }
            else
            {
                WakeHighFps();
                SyncPlacement(applyInertia: false);
            }
            RefreshTrayIcon();
        }

        private void TriggerDemo() { WakeHighFps(); _engine.SetMode(StrandMode.Demo); }
        private void TriggerRepair() { WakeHighFps(); _engine.SetMode(StrandMode.Repair); }
        private void TriggerThinking() { WakeHighFps(); _engine.SetMode(StrandMode.Thinking); }
        private void TriggerPass() { WakeHighFps(); _engine.SetMode(StrandMode.Pass); }
        private void TriggerAllOff() { WakeHighFps(); _engine.TurnAllLightsOff(); }
        private void TriggerAllOn() { WakeHighFps(); _engine.TurnAllLightsOn(); }

        private void TriggerStrum()
        {
            WakeHighFps();
            foreach (var c in _engine.StrumAll()) _soundSynth.Play(c);
        }

        private void TriggerMultiFuse()
        {
            WakeHighFps();
            int n = _engine.Bulbs.Length;
            if (n < 6) { _engine.SetMode(StrandMode.Repair); return; }
            _engine.TurnAllLightsOn();
            int[] picks = { Math.Max(1, n / 5), n / 2, Math.Min(n - 2, (n * 4) / 5) };
            for (int i = 0; i < picks.Length; i++)
            {
                int idx = picks[i];
                int delayMs = i * 450;
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
                t.Tick += (_, _) =>
                {
                    t.Stop();
                    WakeHighFps();
                    foreach (var c in _engine.FuseBulb(idx, autoDispatch: true)) _soundSynth.Play(c);
                };
                t.Start();
            }
        }

        private void ToggleSound()
        {
            _soundSynth.IsEnabled = !_soundSynth.IsEnabled;
        }

        private void ToggleHotkeys()
        {
            _hotkeysEnabled = !_hotkeysEnabled;
            if (_hotkeysEnabled) _hotkeyManager?.RegisterAll();
            else _hotkeyManager?.UnregisterAll();
        }

        private void SelectTrackingMode(TrackingMode mode)
        {
            _trackingMode = mode;
            _lastWindowOriginXDip = null;
            WakeHighFps();
            SyncPlacement(applyInertia: false);
        }

        private void ToggleAutoStart()
        {
            bool next = !AutoStartManager.IsEnabled();
            AutoStartManager.SetEnabled(next);
        }

        private void UninstallAndQuit()
        {
            var result = MessageBox.Show(
                "确认卸载 Antigravity Fairy Lights？\n\n将执行：\n1. 移除开机自启动注册表项（如有）\n2. 清除状态文件与快捷方式\n3. 退出程序（不修改任何 Antigravity 核心文件）",
                "卸载 Antigravity Fairy Lights",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            AutoStartManager.Remove();
            try
            {
                if (File.Exists(_stateFilePath)) File.Delete(_stateFilePath);
            }
            catch { }

            try
            {
                string desktopLink = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "Antigravity Fairy Lights.lnk");
                if (File.Exists(desktopLink)) File.Delete(desktopLink);

                string startMenuLink = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "Antigravity Fairy Lights.lnk");
                if (File.Exists(startMenuLink)) File.Delete(startMenuLink);
            }
            catch { }

            MessageBox.Show(
                "已完成清理并移除自启动项。程序即将退出，如需彻底删除程序文件，直接删除所在目录即可。",
                "卸载完成",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
        }

        private void WakeHighFps()
        {
            _lastInteractionSec = _clock.Elapsed.TotalSeconds;
            if (_timer != null && _timer.Interval.TotalMilliseconds > 20)
            {
                _timer.Interval = TimeSpan.FromMilliseconds(16);
            }
        }

        private void StartLoop()
        {
            _lastTickSec = _clock.Elapsed.TotalSeconds;
            _lastRenderSec = _lastTickSec;
            _lastInteractionSec = _lastTickSec;
            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
        }

        private void Tick()
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastTickSec;
            _lastTickSec = now;

            if (now - _lastFileCheckSec >= 0.25)
            {
                _lastFileCheckSec = now;
                PollStateFile();
            }

            if (!_lightsEnabled)
            {
                _overlayWindow?.HideOverlay();
                SetTimerIntervalMs(250);
                TrimWorkingSetIfDue(force: false);
                return;
            }

            SyncPlacement(applyInertia: true);

            if (!_currentPlacement.IsVisible || _overlayWindow == null || !_overlayWindow.IsOverlayShown)
            {
                SetTimerIntervalMs(250);
                TrimWorkingSetIfDue(force: false);
                return;
            }

            HandleCursorPhysics(Math.Max(dt, 1.0 / 120.0), now);

            bool highFps = _engine.NeedsHighFrameRate() || (now - _lastInteractionSec) < 1.2;
            if (highFps)
            {
                SetTimerIntervalMs(16);
                StepAndRender(dt);
                _lastRenderSec = now;
            }
            else
            {
                SetTimerIntervalMs(33);
                if (now - _lastRenderSec >= 0.064)
                {
                    double renderDt = now - _lastRenderSec;
                    _lastRenderSec = now;
                    StepAndRender(renderDt);
                }
                if (now - _lastInteractionSec > 10.0)
                {
                    TrimWorkingSetIfDue(force: false);
                }
            }
        }

        private void TrimWorkingSetIfDue(bool force)
        {
            double now = _clock.Elapsed.TotalSeconds;
            if (!force && (now - _lastTrimSec) < 30.0) return;
            _lastTrimSec = now;
            try
            {
                GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
                NativeMethods.SetProcessWorkingSetSize(NativeMethods.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        private void StepAndRender(double dt)
        {
            var cues = _engine.Step(dt);
            for (int i = 0; i < cues.Count; i++)
            {
                _soundSynth.Play(cues[i]);
            }
            _overlayWindow?.Redraw();
        }

        private void SetTimerIntervalMs(int ms)
        {
            if (_timer != null && (int)_timer.Interval.TotalMilliseconds != ms)
            {
                _timer.Interval = TimeSpan.FromMilliseconds(ms);
            }
        }

        private void SyncPlacement(bool applyInertia)
        {
            if (_overlayWindow == null) return;
            var placement = _tracker.CurrentPlacement(_trackingMode);
            _currentPlacement = placement;

            if (!placement.IsVisible)
            {
                _overlayWindow.HideOverlay();
                _lastWindowOriginXDip = null;
                return;
            }

            if (applyInertia && _lastWindowOriginXDip.HasValue)
            {
                double dx = placement.WindowOriginXDip - _lastWindowOriginXDip.Value;
                if (Math.Abs(dx) > 0.5)
                {
                    _engine.ApplyWindowDeltaX(dx);
                    WakeHighFps();
                }
            }
            _lastWindowOriginXDip = placement.WindowOriginXDip;

            _engine.Configure(placement.WidthDip, placement.CordBaseYDip);
            _overlayWindow.ApplyPlacement(placement);
        }

        private void HandleCursorPhysics(double dt, double now)
        {
            if (!NativeMethods.GetCursorPos(out var cur)) return;
            var prevOpt = _lastCursorPx;
            _lastCursorPx = cur;
            if (!prevOpt.HasValue) return;

            var prev = prevOpt.Value;
            double dxPx = cur.X - prev.X;
            double dyPx = cur.Y - prev.Y;
            if (dxPx * dxPx + dyPx * dyPx < 0.25) return;

            var frame = _currentPlacement.FramePx;
            if (!frame.Contains(cur.X, cur.Y)) return;

            double scale = _currentPlacement.DpiScale;
            double localX = (cur.X - frame.X) / scale;
            double localY = (cur.Y - frame.Y) / scale;
            double velXDip = (dxPx / scale) / Math.Max(dt, 0.008);

            _lastInteractionSec = now;
            var cues = _engine.ApplyCursorMove(localX, localY, velXDip);
            for (int i = 0; i < cues.Count; i++)
            {
                _soundSynth.Play(cues[i]);
            }
        }

        private void PollStateFile()
        {
            try
            {
                if (!File.Exists(_stateFilePath)) return;
                DateTime mtime = File.GetLastWriteTimeUtc(_stateFilePath);
                string raw = File.ReadAllText(_stateFilePath);
                string? cmd = _stateFilePoller.ConsumeIfNew(mtime, raw);
                if (cmd != null)
                {
                    if (!_lightsEnabled)
                    {
                        _lightsEnabled = true;
                        RefreshTrayIcon();
                    }
                    WakeHighFps();
                    _engine.ApplyExternalCommand(cmd);
                }
            }
            catch { }
        }

        private static void StopOtherInstances()
        {
            int ownId = Environment.ProcessId;
            foreach (var p in Process.GetProcessesByName("AntigravityFairyLights"))
            {
                if (p.Id == ownId) continue;
                try { p.Kill(); p.WaitForExit(2000); } catch { }
            }
        }
    }
}
