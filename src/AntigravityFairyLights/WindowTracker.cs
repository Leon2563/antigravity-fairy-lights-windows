using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AntigravityFairyLights
{
    public enum TrackingMode
    {
        TrackAntigravity,
        PinScreenTop
    }

    public readonly struct RectD
    {
        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }
        public double Right => X + Width;
        public double Bottom => Y + Height;
        public double MidX => X + Width * 0.5;
        public double MidY => Y + Height * 0.5;

        public RectD(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Contains(double px, double py) =>
            px >= X && px <= Right && py >= Y && py <= Bottom;

        public RectD Intersect(RectD other)
        {
            double l = Math.Max(X, other.X);
            double t = Math.Max(Y, other.Y);
            double r = Math.Min(Right, other.Right);
            double b = Math.Min(Bottom, other.Bottom);
            if (r <= l || b <= t) return new RectD(0, 0, 0, 0);
            return new RectD(l, t, r - l, b - t);
        }

        public bool IsEmpty => Width <= 0 || Height <= 0;
    }

    public readonly struct MonitorInfoData
    {
        public RectD BoundsPx { get; }
        public RectD WorkAreaPx { get; }
        public double DpiScale { get; }
        public bool IsPrimary { get; }

        public MonitorInfoData(RectD boundsPx, RectD workAreaPx, double dpiScale, bool isPrimary)
        {
            BoundsPx = boundsPx;
            WorkAreaPx = workAreaPx;
            DpiScale = dpiScale > 0.25 ? dpiScale : 1.0;
            IsPrimary = isPrimary;
        }
    }

    public readonly struct TrackedWindowInfo
    {
        public string ProcessName { get; }
        public string Title { get; }
        public string ClassName { get; }
        public uint OwnerPid { get; }
        public RectD BoundsPx { get; }
        public bool IsMinimized { get; }
        public bool IsToolWindow { get; }
        public double Alpha { get; }

        public TrackedWindowInfo(
            string processName,
            string title,
            string className,
            uint ownerPid,
            RectD boundsPx,
            bool isMinimized = false,
            bool isToolWindow = false,
            double alpha = 1.0)
        {
            ProcessName = processName;
            Title = title;
            ClassName = className;
            OwnerPid = ownerPid;
            BoundsPx = boundsPx;
            IsMinimized = isMinimized;
            IsToolWindow = isToolWindow;
            Alpha = alpha;
        }
    }

    public readonly struct OverlayPlacement
    {
        public RectD FramePx { get; }
        public double WidthDip { get; }
        public double HeightDip { get; }
        public double CordBaseYDip { get; }
        public double DpiScale { get; }
        public bool IsVisible { get; }
        public double WindowOriginXDip { get; }

        public OverlayPlacement(
            RectD framePx,
            double widthDip,
            double heightDip,
            double cordBaseYDip,
            double dpiScale,
            bool isVisible,
            double windowOriginXDip)
        {
            FramePx = framePx;
            WidthDip = widthDip;
            HeightDip = heightDip;
            CordBaseYDip = cordBaseYDip;
            DpiScale = dpiScale;
            IsVisible = isVisible;
            WindowOriginXDip = windowOriginXDip;
        }

        public static OverlayPlacement Hidden(double windowOriginXDip = 0) =>
            new OverlayPlacement(new RectD(0, 0, 0, 0), 0, 0, WindowTracker.DefaultHeadroomDip, 1.0, false, windowOriginXDip);
    }

    public sealed class WindowTracker
    {
        public const double PanelHeightDip = 128.0;
        public const double DefaultHeadroomDip = 48.0;
        public const double MaximizedHeadroomDip = 38.0;
        // Visual safe zone for Windows Minimize / Maximize / Close buttons on the right
        public const double RightCaptionSafeZoneDip = 140.0;

        private static readonly HashSet<string> IgnoredOcclusionClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow",
            "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland",
            "tooltips_class32",
        };

        private static readonly HashSet<string> IgnoredOcclusionProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AntigravityFairyLights",
            "SearchHost",
            "StartMenuExperienceHost",
            "ShellExperienceHost",
            "TextInputHost",
            "ScreenClippingHost",
            "SnippingTool",
            "dwm",
        };

        private readonly Dictionary<uint, string> _pidNameCache = new Dictionary<uint, string>();
        private long _lastCacheClearTick;

        public static bool IsTargetAntigravityWindow(TrackedWindowInfo win, uint ownPid)
        {
            if (win.OwnerPid == ownPid) return false;
            if (win.IsMinimized || win.IsToolWindow || win.Alpha < 0.05) return false;
            if (win.BoundsPx.Width < 300 || win.BoundsPx.Height < 200) return false;

            string proc = win.ProcessName ?? string.Empty;
            if (proc.Equals("AntigravityFairyLights", StringComparison.OrdinalIgnoreCase)) return false;

            bool procMatches = proc.Equals("Antigravity", StringComparison.OrdinalIgnoreCase)
                || proc.Contains("antigravity", StringComparison.OrdinalIgnoreCase);
            if (!procMatches) return false;

            // Exclude auxiliary DevTools windows if opened
            if (!string.IsNullOrEmpty(win.Title) && win.Title.Contains("DevTools", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        public static OverlayPlacement ComputePlacement(
            TrackingMode mode,
            IReadOnlyList<TrackedWindowInfo> windows,
            uint ownPid,
            IReadOnlyList<MonitorInfoData> monitors)
        {
            MonitorInfoData primary = monitors.Count > 0
                ? monitors[0]
                : new MonitorInfoData(new RectD(0, 0, 1920, 1080), new RectD(0, 0, 1920, 1040), 1.0, true);
            for (int i = 0; i < monitors.Count; i++)
            {
                if (monitors[i].IsPrimary) { primary = monitors[i]; break; }
            }

            if (mode == TrackingMode.PinScreenTop)
            {
                double scale = primary.DpiScale;
                double panelHPx = Math.Round(PanelHeightDip * scale);
                var framePx = new RectD(primary.WorkAreaPx.X, primary.WorkAreaPx.Y, primary.WorkAreaPx.Width, panelHPx);
                return new OverlayPlacement(
                    framePx,
                    framePx.Width / scale,
                    PanelHeightDip,
                    MaximizedHeadroomDip,
                    scale,
                    true,
                    framePx.X / scale);
            }

            // Find top-most Antigravity window in Z-order
            int agIndex = -1;
            for (int i = 0; i < windows.Count; i++)
            {
                if (IsTargetAntigravityWindow(windows[i], ownPid))
                {
                    agIndex = i;
                    break;
                }
            }
            if (agIndex < 0) return OverlayPlacement.Hidden();

            var ag = windows[agIndex];
            MonitorInfoData matchedMonitor = primary;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (monitors[i].BoundsPx.Contains(ag.BoundsPx.MidX, ag.BoundsPx.MidY))
                {
                    matchedMonitor = monitors[i];
                    break;
                }
            }

            double monScale = matchedMonitor.DpiScale;
            double rightSafePx = RightCaptionSafeZoneDip * monScale;
            double headroomPx = DefaultHeadroomDip * monScale;
            double panelHeightPx = Math.Round(PanelHeightDip * monScale);

            double stripX = ag.BoundsPx.X;
            double stripW = Math.Max(1.0, ag.BoundsPx.Width - rightSafePx);
            var topRimStrip = new RectD(stripX, ag.BoundsPx.Y, stripW, 40.0 * monScale);

            // Check higher Z-order windows (indices before agIndex) for occlusion of the top rim
            var coveredX = new List<(double start, double end)>();
            for (int idx = 0; idx < agIndex; idx++)
            {
                var other = windows[idx];
                if (other.OwnerPid == ownPid || other.OwnerPid == ag.OwnerPid) continue;
                if (other.IsMinimized || other.IsToolWindow || other.Alpha < 0.2) continue;
                if (IgnoredOcclusionClasses.Contains(other.ClassName) || IgnoredOcclusionProcesses.Contains(other.ProcessName)) continue;

                var inter = other.BoundsPx.Intersect(topRimStrip);
                if (!inter.IsEmpty && inter.Width > 4.0 * monScale && inter.Height >= 18.0 * monScale)
                {
                    coveredX.Add((inter.X, inter.Right));
                }
            }

            if (CoveredFraction(coveredX, topRimStrip.Width) > 0.50)
            {
                return OverlayPlacement.Hidden(ag.BoundsPx.X / monScale);
            }

            // Full window width so cord anchors flush on both left & right window edges.
            // Raised vertical placement: cord rests right on the top border for normal windows,
            // and stays high (MaximizedHeadroomDip=24) when clamped at the top of the screen when maximized.
            double desiredTopPx = ag.BoundsPx.Y - headroomPx;
            double clampedTopPx = Math.Max(desiredTopPx, matchedMonitor.WorkAreaPx.Y);
            double availableAboveWindowDip = Math.Max(0.0, (ag.BoundsPx.Y - clampedTopPx) / monScale);
            double cordBaseYDip = Math.Max(MaximizedHeadroomDip, Math.Min(DefaultHeadroomDip, availableAboveWindowDip));

            double overlayXPx = Math.Round(ag.BoundsPx.X);
            double overlayWidthPx = Math.Round(Math.Max(240.0 * monScale, ag.BoundsPx.Width));
            var frame = new RectD(overlayXPx, Math.Round(clampedTopPx), overlayWidthPx, panelHeightPx);

            return new OverlayPlacement(
                frame,
                overlayWidthPx / monScale,
                PanelHeightDip,
                cordBaseYDip,
                monScale,
                true,
                ag.BoundsPx.X / monScale);
        }

        public OverlayPlacement CurrentPlacement(TrackingMode mode)
        {
            long now = Environment.TickCount64;
            if (now - _lastCacheClearTick > 5000)
            {
                _pidNameCache.Clear();
                _lastCacheClearTick = now;
            }

            uint ownPid = (uint)Environment.ProcessId;
            var monitors = EnumerateMonitors();
            IReadOnlyList<TrackedWindowInfo> windows = mode == TrackingMode.TrackAntigravity
                ? EnumerateTopLevelWindows()
                : Array.Empty<TrackedWindowInfo>();

            return ComputePlacement(mode, windows, ownPid, monitors);
        }

        public string BuildDiagnosticReport()
        {
            uint ownPid = (uint)Environment.ProcessId;
            var monitors = EnumerateMonitors();
            var windows = EnumerateTopLevelWindows();
            var placement = ComputePlacement(TrackingMode.TrackAntigravity, windows, ownPid, monitors);

            var sb = new StringBuilder();
            sb.AppendLine($"OwnPID={ownPid} Monitors={monitors.Count} VisibleWindows={windows.Count}");
            foreach (var m in monitors)
                sb.AppendLine($"  MON bounds=({m.BoundsPx.X},{m.BoundsPx.Y},{m.BoundsPx.Width}x{m.BoundsPx.Height}) work=({m.WorkAreaPx.X},{m.WorkAreaPx.Y},{m.WorkAreaPx.Width}x{m.WorkAreaPx.Height}) scale={m.DpiScale:F2} primary={m.IsPrimary}");
            sb.AppendLine($"Placement: visible={placement.IsVisible} frame=({placement.FramePx.X},{placement.FramePx.Y},{placement.FramePx.Width}x{placement.FramePx.Height}) dip=({placement.WidthDip:F1}x{placement.HeightDip:F1}) scale={placement.DpiScale:F2}");
            sb.AppendLine("Top 25 visible windows (Z-order top->bottom):");
            for (int i = 0; i < Math.Min(25, windows.Count); i++)
            {
                var w = windows[i];
                bool isTarget = IsTargetAntigravityWindow(w, ownPid);
                sb.AppendLine($"  [{i}] target={isTarget} proc='{w.ProcessName}' cls='{w.ClassName}' pid={w.OwnerPid} min={w.IsMinimized} tool={w.IsToolWindow} alpha={w.Alpha:F2} rect=({w.BoundsPx.X},{w.BoundsPx.Y},{w.BoundsPx.Width}x{w.BoundsPx.Height}) title='{w.Title}'");
            }
            return sb.ToString();
        }

        private List<MonitorInfoData> EnumerateMonitors()
        {
            var list = new List<MonitorInfoData>();
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
            {
                var mi = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
                if (NativeMethods.GetMonitorInfo(hMon, ref mi))
                {
                    double scale = 1.0;
                    if (NativeMethods.GetDpiForMonitor(hMon, NativeMethods.MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX >= 72)
                    {
                        scale = dpiX / 96.0;
                    }
                    list.Add(new MonitorInfoData(
                        new RectD(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Width, mi.rcMonitor.Height),
                        new RectD(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Width, mi.rcWork.Height),
                        scale,
                        (mi.dwFlags & 1) != 0));
                }
                return true;
            }, IntPtr.Zero);
            return list;
        }

        private List<TrackedWindowInfo> EnumerateTopLevelWindows()
        {
            var result = new List<TrackedWindowInfo>(64);
            var titleSb = new StringBuilder(256);
            var classSb = new StringBuilder(128);

            NativeMethods.EnumWindows((hWnd, _) =>
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;

                // Skip UWP/modern cloaked windows on other virtual desktops
                if (NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;

                bool minimized = NativeMethods.IsIconic(hWnd);
                long exStyle = NativeMethods.GetWindowLongPtr(hWnd, NativeMethods.GWL_EXSTYLE);
                bool isTool = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0;

                double alpha = 1.0;
                if ((exStyle & NativeMethods.WS_EX_LAYERED) != 0)
                {
                    if (NativeMethods.GetLayeredWindowAttributes(hWnd, out uint _, out byte bAlpha, out uint flags) && (flags & NativeMethods.LWA_ALPHA) != 0)
                    {
                        alpha = bAlpha / 255.0;
                    }
                }

                NativeMethods.RECT rect;
                if (NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<NativeMethods.RECT>()) != 0)
                {
                    if (!NativeMethods.GetWindowRect(hWnd, out rect)) return true;
                }
                if (rect.Width < 50 || rect.Height < 20) return true;

                NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
                string procName = ResolveProcessName(pid);

                classSb.Clear();
                NativeMethods.GetClassName(hWnd, classSb, classSb.Capacity);

                titleSb.Clear();
                if (NativeMethods.GetWindowTextLength(hWnd) > 0)
                    NativeMethods.GetWindowText(hWnd, titleSb, titleSb.Capacity);

                result.Add(new TrackedWindowInfo(
                    procName,
                    titleSb.ToString(),
                    classSb.ToString(),
                    pid,
                    new RectD(rect.Left, rect.Top, rect.Width, rect.Height),
                    minimized,
                    isTool,
                    alpha));
                return true;
            }, IntPtr.Zero);

            return result;
        }

        private string ResolveProcessName(uint pid)
        {
            if (_pidNameCache.TryGetValue(pid, out string? cached)) return cached;
            string name = string.Empty;
            try
            {
                using var p = Process.GetProcessById((int)pid);
                name = p.ProcessName;
            }
            catch
            {
                // Process may have exited or require higher privilege
            }
            _pidNameCache[pid] = name;
            return name;
        }

        private static double CoveredFraction(List<(double start, double end)> intervals, double totalSpan)
        {
            if (intervals.Count == 0 || totalSpan <= 0) return 0.0;
            intervals.Sort((a, b) => a.start.CompareTo(b.start));
            double mergedStart = intervals[0].start;
            double mergedEnd = intervals[0].end;
            double covered = 0.0;
            for (int i = 1; i < intervals.Count; i++)
            {
                var iv = intervals[i];
                if (iv.start <= mergedEnd)
                {
                    mergedEnd = Math.Max(mergedEnd, iv.end);
                }
                else
                {
                    covered += Math.Max(0.0, mergedEnd - mergedStart);
                    mergedStart = iv.start;
                    mergedEnd = iv.end;
                }
            }
            covered += Math.Max(0.0, mergedEnd - mergedStart);
            return covered / totalSpan;
        }
    }

    public struct StateFilePoller
    {
        private DateTime? _lastConsumedMtime;
        private string? _lastConsumedText;

        public string? ConsumeIfNew(DateTime mtime, string content)
        {
            string trimmed = content.Trim();
            if (string.IsNullOrEmpty(trimmed)) return null;
            if (_lastConsumedMtime.HasValue && mtime <= _lastConsumedMtime.Value && _lastConsumedText == trimmed)
                return null;

            _lastConsumedMtime = mtime;
            _lastConsumedText = trimmed;
            return content;
        }
    }
}
