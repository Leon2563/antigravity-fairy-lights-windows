using System;
using System.Collections.Generic;
using System.Linq;
using AntigravityFairyLights;

namespace AntigravityFairyLights.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void Expect(bool condition, string message)
        {
            if (!condition)
            {
                Console.Error.WriteLine($"FAIL: {message}");
                _failed++;
            }
        }

        private static void RunTest(string name, Action body)
        {
            int before = _failed;
            try
            {
                body();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"EXCEPTION in {name}: {ex}");
                _failed++;
            }
            if (_failed == before)
            {
                _passed++;
                Console.WriteLine($"PASS: {name}");
            }
            else
            {
                Console.WriteLine($"FAIL: {name}");
            }
        }

        private static void TestConfigureClampsBulbCountAndCatenarySag()
        {
            var engine = new PhysicsEngine(360, 46);
            Expect(engine.Bulbs.Length >= 8 && engine.Bulbs.Length <= 12, $"Expected 8..12 bulbs at width 360, got {engine.Bulbs.Length}");

            engine.Configure(1200, 46);
            Expect(engine.Bulbs.Length >= 14 && engine.Bulbs.Length <= 20, $"Expected 14..20 bulbs at width 1200, got {engine.Bulbs.Length}");

            double startY = engine.CordY(16);
            double midSwoopX = 16 + (1200 - 32) / 6.0;
            double midY = engine.CordY(midSwoopX);
            Expect(midY > startY + 8.0, $"Expected mid-swoop cordY ({midY}) > startY ({startY}) + 8");

            engine.Configure(2560, 46);
            Expect(engine.Bulbs.Length <= 24 && engine.Bulbs.Length >= 18, $"Expected clamped <=24 bulbs at 2560, got {engine.Bulbs.Length}");
        }

        private static void TestStepClampsLargeDtAndBoundsAngles()
        {
            var engine = new PhysicsEngine(1100, 46);
            var b = engine.Bulbs[4];
            engine.ApplyCursorMove(b.AnchorX, b.AnchorY + 14, 12000);
            engine.Step(2.5);
            foreach (var bulb in engine.Bulbs)
            {
                Expect(!double.IsNaN(bulb.Angle) && !double.IsNaN(bulb.AngularVelocity), $"Bulb {bulb.Index} became NaN");
                Expect(Math.Abs(bulb.Angle) <= 1.25, $"Bulb {bulb.Index} angle {bulb.Angle} exceeded 1.25");
            }
        }

        private static void TestCursorBrushStrumsAndRespectsCooldown()
        {
            var engine = new PhysicsEngine(1100, 46);
            var b3 = engine.Bulbs[3];

            var cues1 = engine.ApplyCursorMove(b3.AnchorX, b3.AnchorY + 14, 480);
            Expect(Math.Abs(engine.Bulbs[3].AngularVelocity) > 0.5, "Expected non-zero angularVelocity after brush");
            Expect(cues1.Any(c => c.Kind == SoundCueKind.BulbChime && c.Index == 3), "Expected bulbChime for bulb 3");

            engine.Step(0.02);
            var cues2 = engine.ApplyCursorMove(b3.AnchorX, b3.AnchorY + 14, 480);
            Expect(!cues2.Any(c => c.Kind == SoundCueKind.BulbChime && c.Index == 3), "Expected cooldown to suppress duplicate chime");

            for (int i = 0; i < 12; i++) engine.Step(0.016);
            var cues3 = engine.ApplyCursorMove(b3.AnchorX, b3.AnchorY + 14, 480);
            Expect(cues3.Any(c => c.Kind == SoundCueKind.BulbChime && c.Index == 3), "Expected chime again after cooldown");
        }

        private static void TestWindowInertiaSwaysAllBulbs()
        {
            var engine = new PhysicsEngine(1100, 46);
            engine.ApplyWindowDeltaX(25);
            foreach (var b in engine.Bulbs)
                Expect(b.AngularVelocity < -0.1, $"Expected opposite angularVelocity for bulb {b.Index}");
        }

        private static void TestRepairModeRunsFullAutoFixSequence()
        {
            var engine = new PhysicsEngine(1100, 46);
            engine.SetMode(StrandMode.Repair);

            bool emittedSputter = false;
            var bonkStrikes = new List<int>();
            bool emittedPass = false;
            bool sawFaulty = engine.Bulbs.Any(b => b.IsFaulty);
            bool reachedFault = false;

            int faultIdx = Array.FindIndex(engine.Bulbs, b => b.IsFaulty);
            double faultX = engine.Bulbs[faultIdx >= 0 ? faultIdx : engine.Bulbs.Length / 2].AnchorX;

            for (int i = 0; i < 420; i++)
            {
                var cues = engine.Step(1.0 / 60.0);
                if (engine.Bulbs.Any(b => b.IsFaulty)) sawFaulty = true;
                if (Math.Abs(engine.Elf.X - faultX) < 34) reachedFault = true;
                foreach (var c in cues)
                {
                    if (c.Kind == SoundCueKind.FaultSputter) emittedSputter = true;
                    if (c.Kind == SoundCueKind.WrenchBonk) bonkStrikes.Add(c.Strike);
                    if (c.Kind == SoundCueKind.PassChord) emittedPass = true;
                }
            }

            Expect(sawFaulty, "Expected faulty bulb in repair mode");
            Expect(emittedSputter, "Expected faultSputter");
            Expect(reachedFault, "Expected elf near faulty bulb");
            Expect(bonkStrikes.SequenceEqual(new[] { 1, 2 }), $"Expected [1, 2] bonks, got [{string.Join(",", bonkStrikes)}]");
            Expect(emittedPass, "Expected passChord");
            Expect(!engine.Bulbs.Any(b => b.IsFaulty), "Expected faulty cleared");
            Expect(engine.Mode == StrandMode.Idle, $"Expected idle, got {engine.Mode}");
        }

        private static void TestLatchedFaultStaysFaultedUntilPass()
        {
            var engine = new PhysicsEngine(1100, 46);
            Expect(engine.ApplyExternalCommand("  fault\n"), "Expected fault accepted");
            Expect(engine.Mode == StrandMode.Fault, "Expected Fault mode");
            for (int i = 0; i < 480; i++) engine.Step(1.0 / 60.0);
            Expect(engine.Mode == StrandMode.Fault, "Expected latched fault to persist");
            Expect(engine.Bulbs.Any(b => b.IsFaulty), "Expected faulty bulb active");
            Expect(engine.Elf.Pose.Kind == ElfPoseKind.Tinkering, $"Expected Tinkering, got {engine.Elf.Pose.Kind}");
            Expect(!engine.ApplyExternalCommand("bogus"), "Expected bogus rejected");
            Expect(engine.ApplyExternalCommand("pass"), "Expected pass accepted");
            Expect(engine.Mode == StrandMode.Pass && !engine.Bulbs.Any(b => b.IsFaulty), "Expected pass cleared fault");
        }

        private static void TestDemoModeCompletes15SecondChoreography()
        {
            var engine = new PhysicsEngine(1100, 56);
            engine.SetMode(StrandMode.Demo);

            bool sawThinking = false, sawFaulty = false, sawPass = false, sawSputter = false;
            int sawBonks = 0;
            double prevX = engine.Elf.X, maxJump = 0;

            for (int i = 0; i < 940; i++)
            {
                var cues = engine.Step(1.0 / 60.0);
                double t = (i + 1) / 60.0;
                maxJump = Math.Max(maxJump, Math.Abs(engine.Elf.X - prevX));
                prevX = engine.Elf.X;
                if (t > 3.8 && t < 6.0 && engine.Elf.Pose.Kind == ElfPoseKind.Walking) sawThinking = true;
                if (engine.Bulbs.Any(b => b.IsFaulty)) sawFaulty = true;
                foreach (var c in cues)
                {
                    if (c.Kind == SoundCueKind.FaultSputter) sawSputter = true;
                    if (c.Kind == SoundCueKind.WrenchBonk) sawBonks++;
                    if (c.Kind == SoundCueKind.PassChord) sawPass = true;
                }
            }

            Expect(sawThinking, "Expected elf walking in demo");
            Expect(sawFaulty && sawSputter && sawBonks == 2 && sawPass, $"Expected demo stages (bonks={sawBonks})");
            Expect(maxJump <= 10.0, $"Expected no elf teleportation (maxJump={maxJump})");
            Expect(engine.Mode == StrandMode.Idle, $"Expected idle after demo, got {engine.Mode}");
        }

        private static void TestSoundPCMHeadroomAndPitch()
        {
            var chimeL = SoundPCMGenerator.BulbChimeSamples(0, 16, 0.9);
            var chimeR = SoundPCMGenerator.BulbChimeSamples(15, 16, 0.9);
            var clips = new (string name, float[] samples)[]
            {
                ("chimeL", chimeL),
                ("chimeR", chimeR),
                ("sputter", SoundPCMGenerator.FaultSputterSamples()),
                ("bonk1", SoundPCMGenerator.WrenchBonkSamples(1)),
                ("bonk2", SoundPCMGenerator.WrenchBonkSamples(2)),
                ("passChord", SoundPCMGenerator.PassChordSamples()),
            };
            foreach (var (name, s) in clips)
            {
                Expect(s.Length > 0, $"{name} empty");
                float peak = 0;
                foreach (float v in s)
                {
                    Expect(float.IsFinite(v), $"{name} non-finite");
                    peak = Math.Max(peak, Math.Abs(v));
                }
                Expect(peak > 0.02f && peak <= 0.50f, $"{name} peak {peak} out of bounds");
            }

            int ZeroCrossings(float[] s)
            {
                int count = 0;
                for (int i = 1; i < Math.Min(s.Length, 4000); i++)
                    if ((s[i - 1] <= 0 && s[i] > 0) || (s[i - 1] >= 0 && s[i] < 0)) count++;
                return count;
            }
            Expect(ZeroCrossings(chimeR) > ZeroCrossings(chimeL), "Expected higher pitch on right bulb");
        }

        private static void TestBulbsStartOffAndLightOnHoverToCompletion()
        {
            var engine = new PhysicsEngine(1100, 56);
            engine.Step(1.0 / 60.0);
            Expect(engine.Bulbs.All(b => !b.IsLit && b.Brightness < 0.1), "Expected bulbs start OFF");

            var b2 = engine.Bulbs[2];
            var cues = engine.ApplyCursorMove(b2.AnchorX, b2.AnchorY + 14, 300);
            Expect(engine.Bulbs[2].IsLit && cues.Count > 0, "Expected bulb 2 lit with chime");

            bool sawChord = false;
            for (int i = 0; i < engine.Bulbs.Length; i++)
            {
                if (!engine.Bulbs[i].IsLit)
                {
                    var c = engine.ApplyCursorMove(engine.Bulbs[i].AnchorX, engine.Bulbs[i].AnchorY + 14, 320);
                    if (c.Contains(SoundCue.PassChord)) sawChord = true;
                }
            }
            Expect(engine.Bulbs.All(b => b.IsLit) && sawChord, "Expected completion passChord");

            engine.TurnAllLightsOff();
            for (int i = 0; i < 20; i++) engine.Step(1.0 / 60.0);
            Expect(engine.Bulbs.All(b => !b.IsLit && b.Brightness < 0.1), "Expected all OFF after reset");
        }

        private static void TestMultiFuseQueueFixesAllThreeBulbs()
        {
            var engine = new PhysicsEngine(1060, 56);
            engine.TurnAllLightsOn();
            engine.FuseBulb(3, true);
            engine.FuseBulb(8, true);
            engine.FuseBulb(12, true);
            Expect(engine.Bulbs.Count(b => b.IsFaulty) == 3, "Expected 3 fused bulbs");

            int bonks = 0;
            bool sawPass = false;
            for (int i = 0; i < 600; i++)
            {
                foreach (var c in engine.Step(1.0 / 60.0))
                {
                    if (c.Kind == SoundCueKind.WrenchBonk) bonks++;
                    if (c.Kind == SoundCueKind.PassChord) sawPass = true;
                }
            }
            Expect(bonks == 6 && sawPass && engine.Bulbs.All(b => !b.IsFaulty && b.IsLit), $"Expected 6 bonks & pass (bonks={bonks})");
        }

        private static void TestWindowsTrackerDpiMultiMonitorAndOcclusion()
        {
            var primary = new MonitorInfoData(new RectD(0, 0, 2560, 1440), new RectD(0, 0, 2560, 1392), 1.5, true);
            var secondary = new MonitorInfoData(new RectD(-1920, 0, 1920, 1080), new RectD(-1920, 0, 1920, 1040), 1.0, false);
            var monitors = new[] { primary, secondary };

            // Mid-screen Antigravity on 150% DPI primary monitor -> full window width, cord flush on top border
            var ag = new TrackedWindowInfo("Antigravity", "Antigravity", "Chrome_WidgetWin_1", 500, new RectD(300, 180, 1500, 900));
            var p = WindowTracker.ComputePlacement(TrackingMode.TrackAntigravity, new[] { ag }, 999, monitors);
            Expect(p.IsVisible, "Expected visible on 150% DPI monitor");
            Expect(Math.Abs(p.DpiScale - 1.5) < 0.01, "Expected 1.5 DPI scale");
            // Full window width so cord anchors flush on both left & right window edges
            Expect(Math.Abs(p.FramePx.X - 300) < 1.5, $"Expected X=300, got {p.FramePx.X}");
            Expect(Math.Abs(p.FramePx.Width - 1500) < 1.5, $"Expected W=1500, got {p.FramePx.Width}");
            // Headroom 48*1.5 = 72px above top 180 -> Y = 108
            Expect(Math.Abs(p.FramePx.Y - 108) < 1.5, $"Expected Y=108, got {p.FramePx.Y}");
            Expect(Math.Abs(p.CordBaseYDip - 48.0) < 0.5, $"Expected normal CordBaseYDip=48, got {p.CordBaseYDip}");

            // Maximized Antigravity clamps to workArea.Y (0) with full Elf hat headroom (38 DIP)
            var agMax = new TrackedWindowInfo("Antigravity", "Antigravity", "Chrome_WidgetWin_1", 500, new RectD(0, 0, 2560, 1392));
            var pMax = WindowTracker.ComputePlacement(TrackingMode.TrackAntigravity, new[] { agMax }, 999, monitors);
            Expect(pMax.IsVisible && Math.Abs(pMax.FramePx.Y) < 0.5, $"Expected clamped Y=0, got {pMax.FramePx.Y}");
            Expect(Math.Abs(pMax.CordBaseYDip - 38.0) < 0.5, $"Expected maximized CordBaseYDip=38, got {pMax.CordBaseYDip}");
            Expect(Math.Abs(pMax.FramePx.Width - 2560) < 1.5, $"Expected maximized full width 2560, got {pMax.FramePx.Width}");

            // Minimized Antigravity auto-hides
            var agMin = new TrackedWindowInfo("Antigravity", "Antigravity", "Chrome_WidgetWin_1", 500, new RectD(300, 180, 1500, 900), isMinimized: true);
            Expect(!WindowTracker.ComputePlacement(TrackingMode.TrackAntigravity, new[] { agMin }, 999, monitors).IsVisible, "Minimized should hide");

            // Secondary monitor with negative X
            var agSec = new TrackedWindowInfo("Antigravity", "Antigravity", "Chrome_WidgetWin_1", 500, new RectD(-1700, 120, 1200, 800));
            var pSec = WindowTracker.ComputePlacement(TrackingMode.TrackAntigravity, new[] { agSec }, 999, monitors);
            Expect(pSec.IsVisible && Math.Abs(pSec.DpiScale - 1.0) < 0.01 && pSec.FramePx.X < 0, "Expected secondary monitor tracking");

            // Occlusion by covering window hides overlay
            var cover = new TrackedWindowInfo("chrome", "Browser", "Chrome_WidgetWin_1", 700, new RectD(250, 140, 1600, 800));
            var pOcc = WindowTracker.ComputePlacement(TrackingMode.TrackAntigravity, new[] { cover, ag }, 999, monitors);
            Expect(!pOcc.IsVisible, "Covering window should hide overlay");
        }

        private static void TestStateFilePollerRetriesEmptyRead()
        {
            var poller = new StateFilePoller();
            var t1 = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
            Expect(poller.ConsumeIfNew(t1, "") == null, "Empty content should return null");
            Expect(poller.ConsumeIfNew(t1, "fault\n") == "fault\n", "Non-empty at same mtime should succeed");
            Expect(poller.ConsumeIfNew(t1, "fault\n") == null, "Duplicate should be skipped");
        }

        private static void TestDynamicResizeUniformLayoutSafeZoneAndHotkeyGuard()
        {
            var engine = new PhysicsEngine(640, 46);
            foreach (double w in new[] { 640.0, 1100.0, 1920.0 })
            {
                engine.Configure(w, 24);
                Expect(engine.Bulbs.Length >= 8 && engine.Bulbs.Length <= 24, $"Expected 8..24 bulbs at width {w}");
                // All bulbs stay outside the right-side Windows caption buttons safe zone
                foreach (var b in engine.Bulbs)
                    Expect(b.AnchorX <= w - WindowTracker.RightCaptionSafeZoneDip, $"Bulb {b.Index} at {b.AnchorX} entered right safe zone for width {w}");
                // Uniform spacing check
                if (engine.Bulbs.Length >= 3)
                {
                    double step0 = engine.Bulbs[1].AnchorX - engine.Bulbs[0].AnchorX;
                    for (int i = 2; i < engine.Bulbs.Length; i++)
                    {
                        double stepI = engine.Bulbs[i].AnchorX - engine.Bulbs[i - 1].AnchorX;
                        Expect(Math.Abs(stepI - step0) < 0.01, $"Non-uniform bulb spacing at width {w}");
                    }
                }
            }

            // Strictly forbid bare single-key or single-modifier global hotkeys
            Expect(!HotkeyManager.IsSafeHotkeyModifiers(0), "Bare single-key must be rejected");
            Expect(!HotkeyManager.IsSafeHotkeyModifiers(NativeMethods.MOD_CONTROL), "Single modifier must be rejected");
            Expect(HotkeyManager.IsSafeHotkeyModifiers(HotkeyManager.RequiredModifiers), "Ctrl+Alt+Shift must be allowed");
        }

        public static int Main()
        {
            RunTest("TestConfigureClampsBulbCountAndCatenarySag", TestConfigureClampsBulbCountAndCatenarySag);
            RunTest("TestStepClampsLargeDtAndBoundsAngles", TestStepClampsLargeDtAndBoundsAngles);
            RunTest("TestCursorBrushStrumsAndRespectsCooldown", TestCursorBrushStrumsAndRespectsCooldown);
            RunTest("TestWindowInertiaSwaysAllBulbs", TestWindowInertiaSwaysAllBulbs);
            RunTest("TestRepairModeRunsFullAutoFixSequence", TestRepairModeRunsFullAutoFixSequence);
            RunTest("TestLatchedFaultStaysFaultedUntilPass", TestLatchedFaultStaysFaultedUntilPass);
            RunTest("TestDemoModeCompletes15SecondChoreography", TestDemoModeCompletes15SecondChoreography);
            RunTest("TestSoundPCMHeadroomAndPitch", TestSoundPCMHeadroomAndPitch);
            RunTest("TestBulbsStartOffAndLightOnHoverToCompletion", TestBulbsStartOffAndLightOnHoverToCompletion);
            RunTest("TestMultiFuseQueueFixesAllThreeBulbs", TestMultiFuseQueueFixesAllThreeBulbs);
            RunTest("TestWindowsTrackerDpiMultiMonitorAndOcclusion", TestWindowsTrackerDpiMultiMonitorAndOcclusion);
            RunTest("TestStateFilePollerRetriesEmptyRead", TestStateFilePollerRetriesEmptyRead);
            RunTest("TestDynamicResizeUniformLayoutSafeZoneAndHotkeyGuard", TestDynamicResizeUniformLayoutSafeZoneAndHotkeyGuard);

            Console.WriteLine($"Summary: {_passed} passed, {_failed} failed");
            return _failed > 0 ? 1 : 0;
        }
    }
}
