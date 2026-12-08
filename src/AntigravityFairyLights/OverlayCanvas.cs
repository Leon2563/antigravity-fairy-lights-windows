using System;
using System.Windows;
using System.Windows.Media;

namespace AntigravityFairyLights
{
    public sealed class OverlayCanvas : FrameworkElement
    {
        private readonly PhysicsEngine _engine;

        private readonly struct Rgb
        {
            public readonly double R, G, B;
            public Rgb(double r, double g, double b) { R = r; G = g; B = b; }
        }

        // Cozy Scandinavian vintage holiday glass palette (exact match to macOS OverlayView.swift)
        private static readonly Rgb[] BulbPalette =
        {
            new Rgb(1.00, 0.79, 0.39), // Warm Amber Gold (#FFCA64)
            new Rgb(1.00, 0.36, 0.42), // Soft Rose-Crimson (#FF5C6C)
            new Rgb(0.30, 0.88, 0.66), // Pine-Mint Emerald (#4CE0A8)
            new Rgb(0.49, 0.83, 1.00), // Frosted Glacier Cyan (#7CD4FF)
            new Rgb(1.00, 0.94, 0.76), // Champagne Cream (#FFF0C2)
        };

        // Cached frozen pens, brushes, and static geometries to minimize per-frame GC allocations
        private static readonly Pen CordShadowPen = MakePen(Color.FromArgb(115, 0, 0, 0), 3.0);
        private static readonly Pen CordMainPen = MakePen(Color.FromArgb(245, 59, 51, 46), 2.1);
        private static readonly Pen CordHighlightPen = MakeDashedPen(Color.FromArgb(107, 158, 122, 87), 0.85, new[] { 3.5, 4.7 });

        private static readonly Brush PinBrassBrush = MakeBrush(235, 184, 143, 79);
        private static readonly Brush PinSpecBrush = MakeBrush(217, 255, 230, 173);

        private static readonly Brush StemBrush = MakeBrush(255, 51, 46, 43);
        private static readonly Brush CapBrassBrush = MakeBrush(255, 163, 125, 69);
        private static readonly Brush CapSpecBrush = MakeBrush(191, 230, 194, 122);
        private static readonly Pen CapRibPen = MakePen(Color.FromArgb(179, 87, 61, 31), 0.6);

        private static readonly Brush ElfTunicBrush = MakeBrush(255, 23, 143, 94);
        private static readonly Pen ElfTunicStroke = MakePen(Color.FromArgb(204, 13, 87, 56), 0.8);
        private static readonly Brush ElfBeltBrush = MakeBrush(255, 36, 28, 26);
        private static readonly Pen ElfBucklePen = MakePen(Color.FromArgb(255, 245, 199, 82), 1.2);
        private static readonly Brush ElfCollarBrush = MakeBrush(255, 222, 247, 232);
        private static readonly Brush ElfStockingBrush = MakeBrush(255, 250, 242, 230);
        private static readonly Brush ElfStripeBrush = MakeBrush(255, 217, 56, 71);
        private static readonly Brush ElfBootBrush = MakeBrush(255, 15, 87, 59);
        private static readonly Pen ElfBackSleevePen = MakePen(Color.FromArgb(255, 20, 125, 82), 3.0);
        private static readonly Pen ElfFrontSleevePen = MakePen(Color.FromArgb(255, 28, 158, 105), 3.1);
        private static readonly Brush ElfMittenBrush = MakeBrush(255, 245, 204, 168);
        private static readonly Brush ElfEarBrush = MakeBrush(255, 247, 204, 171);
        private static readonly Brush ElfFaceBrush = MakeBrush(255, 252, 212, 181);
        private static readonly Brush ElfBlushBrush = MakeBrush(115, 245, 128, 135);
        private static readonly Brush ElfEyeBrush = MakeBrush(255, 26, 33, 46);
        private static readonly Brush WhiteEyeSpecBrush = MakeBrush(242, 255, 255, 255);
        private static readonly Pen ElfBlinkPen = MakePen(Color.FromArgb(255, 31, 36, 46), 1.2);
        private static readonly Pen ElfMouthPen = MakePen(Color.FromArgb(230, 115, 56, 51), 1.0);
        private static readonly Brush ElfHatBrush = MakeBrush(255, 20, 133, 89);
        private static readonly Pen ElfHatStripePen = MakePen(Color.FromArgb(242, 224, 64, 77), 1.8);
        private static readonly Brush ElfHatBrimBrush = MakeBrush(255, 235, 250, 240);
        private static readonly Brush ElfBellBrush = MakeBrush(255, 250, 204, 71);
        private static readonly Brush ElfBellSpecBrush = MakeBrush(230, 255, 245, 199);

        private static readonly Pen MotionArcPen = MakePen(Color.FromArgb(199, 255, 235, 148), 2.2);
        private static readonly Brush WrenchShaftBrush = MakeBrush(255, 252, 247, 242);
        private static readonly Pen WrenchStripePen = MakePen(Color.FromArgb(255, 230, 51, 66), 1.8);
        private static readonly Brush WrenchJawBrush = MakeBrush(255, 242, 199, 87);
        private static readonly Pen WrenchJawStroke = MakePen(Color.FromArgb(217, 143, 99, 36), 0.7);

        private static readonly Geometry GlassShellGeo = BuildGlassShellGeometry();
        private static readonly Geometry FilamentGeo = BuildFilamentGeometry();
        private static readonly Geometry SpecularGeo = BuildSpecularGeometry();
        private static readonly Geometry TunicGeo = BuildTunicGeometry();
        private static readonly Geometry CollarGeo = BuildCollarGeometry();
        private static readonly Geometry LeftEarGeo = BuildLeftEarGeometry();
        private static readonly Geometry RightEarGeo = BuildRightEarGeometry();
        private static readonly Geometry WrenchJawGeo = BuildWrenchJawGeometry();
        private static readonly Geometry WrenchClipGeo = BuildRoundedRectGeo(new Rect(-1.5, -1.6, 12.5, 3.2), 1.2);
        private static readonly Geometry CapGeo = BuildRoundedRectGeo(new Rect(-3.2, 2.2, 6.4, 4.8), 1.5);
        private static readonly Geometry HatBrimGeo = BuildRoundedRectGeo(new Rect(0.3 - 7.6, -17.0 - 5.2, 15.2, 3.4), 1.7);

        // Quantized frozen brush/pen caches to eliminate per-frame allocations at 60fps
        private const int LitSteps = 16;
        private static readonly Pen[] FilamentPens = BuildQuantizedPens(i =>
        {
            double lit = (double)i / LitSteps;
            return (FromRgba(0.62 + 0.38 * lit, 0.58 + 0.41 * lit, 0.52 + 0.41 * lit, 0.38 + 0.62 * lit), 0.95 + 0.2 * lit);
        });
        private static readonly Pen[] SpecularPens = BuildQuantizedPens(i =>
        {
            double lit = (double)i / LitSteps;
            return (FromRgba(1.0, 1.0, 1.0, 0.34 + 0.24 * lit), 1.1);
        });
        private static readonly Pen[] RimPens = BuildQuantizedPens(i =>
        {
            double lit = (double)i / LitSteps;
            return (FromRgba(1.0, 1.0, 1.0, 0.22 + 0.08 * lit), 0.75);
        });

        private readonly struct BulbBrushSet
        {
            public readonly RadialGradientBrush Outer;
            public readonly RadialGradientBrush Inner;
            public readonly RadialGradientBrush Shell;
            public BulbBrushSet(RadialGradientBrush outer, RadialGradientBrush inner, RadialGradientBrush shell)
            {
                Outer = outer; Inner = inner; Shell = shell;
            }
        }

        // Key: (quantized RGB 0..15, quantized glow 0..16, quantized litMix 0..16) -> cached frozen brushes
        private static readonly System.Collections.Generic.Dictionary<int, BulbBrushSet> BulbBrushCache = new System.Collections.Generic.Dictionary<int, BulbBrushSet>(256);

        private static Pen[] BuildQuantizedPens(Func<int, (Color color, double width)> factory)
        {
            var arr = new Pen[LitSteps + 1];
            for (int i = 0; i <= LitSteps; i++)
            {
                var (c, w) = factory(i);
                arr[i] = MakePen(c, w);
            }
            return arr;
        }

        private static BulbBrushSet GetBulbBrushes(Rgb color, double glow, double litMix)
        {
            int rQ = (int)Math.Round(color.R * 15.0);
            int gQ = (int)Math.Round(color.G * 15.0);
            int bQ = (int)Math.Round(color.B * 15.0);
            int glowQ = Math.Max(0, Math.Min(16, (int)Math.Round((glow / 1.35) * 16.0)));
            int litQ = Math.Max(0, Math.Min(LitSteps, (int)Math.Round(litMix * LitSteps)));
            int key = (rQ << 20) | (gQ << 16) | (bQ << 12) | (glowQ << 6) | litQ;

            if (BulbBrushCache.TryGetValue(key, out var cached)) return cached;
            if (BulbBrushCache.Count > 512) BulbBrushCache.Clear();

            double outerAlpha = Math.Min(0.42, 0.24 * glow);
            var outer = new RadialGradientBrush
            {
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(FromRgba(color.R, color.G, color.B, outerAlpha), 0.0),
                    new GradientStop(FromRgba(color.R, color.G, color.B, outerAlpha * 0.32), 0.45),
                    new GradientStop(FromRgba(color.R, color.G, color.B, 0.0), 1.0)
                }
            };
            outer.Freeze();

            double innerAlpha = Math.Min(0.68, 0.45 * glow);
            var inner = new RadialGradientBrush
            {
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(FromRgba(1.0, 0.98, 0.92, innerAlpha), 0.0),
                    new GradientStop(FromRgba(color.R, color.G, color.B, innerAlpha * 0.45), 0.5),
                    new GradientStop(FromRgba(color.R, color.G, color.B, 0.0), 1.0)
                }
            };
            inner.Freeze();

            const double darkR = 0.17, darkG = 0.19, darkB = 0.23;
            double tintR = darkR + (color.R - darkR) * litMix;
            double tintG = darkG + (color.G - darkG) * litMix;
            double tintB = darkB + (color.B - darkB) * litMix;
            double coreR = 0.26 + (Math.Min(1.0, color.R * 0.55 + 0.45) - 0.26) * litMix;
            double coreG = 0.28 + (Math.Min(1.0, color.G * 0.55 + 0.45) - 0.28) * litMix;
            double coreB = 0.33 + (Math.Min(1.0, color.B * 0.55 + 0.45) - 0.33) * litMix;
            double glassFillAlpha = 0.72 + 0.22 * litMix;

            var shell = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(0, 15.8),
                GradientOrigin = new Point(0, 14.5),
                RadiusX = 8.5,
                RadiusY = 8.5,
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(FromRgba(coreR, coreG, coreB, glassFillAlpha), 0.0),
                    new GradientStop(FromRgba(tintR, tintG, tintB, glassFillAlpha * 0.90), 0.55),
                    new GradientStop(FromRgba(tintR * 0.65, tintG * 0.65, tintB * 0.65, glassFillAlpha * 0.88), 1.0)
                }
            };
            shell.Freeze();

            var set = new BulbBrushSet(outer, inner, shell);
            BulbBrushCache[key] = set;
            return set;
        }

        public OverlayCanvas(PhysicsEngine engine)
        {
            _engine = engine;
            IsHitTestVisible = false;
            SnapsToDevicePixels = false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            DrawCord(dc);
            var bulbs = _engine.Bulbs;
            for (int i = 0; i < bulbs.Length; i++)
            {
                DrawBulb(dc, bulbs[i]);
            }
            DrawElf(dc, _engine.Elf);
            DrawSparks(dc);
        }

        private void DrawCord(DrawingContext dc)
        {
            double startX = PhysicsEngine.CordAnchorMarginX;
            double endX = Math.Max(startX + 40.0, _engine.Width - PhysicsEngine.CordAnchorMarginX);
            int steps = Math.Max(48, (int)((endX - startX) / 8.0));

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                for (int s = 0; s <= steps; s++)
                {
                    double t = (double)s / steps;
                    double x = startX + (endX - startX) * t;
                    double y = _engine.CordY(x);
                    if (s == 0) ctx.BeginFigure(new Point(x, y), false, false);
                    else ctx.LineTo(new Point(x, y), true, true);
                }
            }
            geo.Freeze();

            dc.PushTransform(new TranslateTransform(0, 1.5));
            dc.DrawGeometry(null, CordShadowPen, geo);
            dc.Pop();

            dc.DrawGeometry(null, CordMainPen, geo);
            dc.DrawGeometry(null, CordHighlightPen, geo);

            int swoops = _engine.SwoopCount;
            for (int k = 0; k <= swoops; k++)
            {
                double x = startX + (endX - startX) * ((double)k / swoops);
                double y = _engine.CordY(x);
                dc.DrawEllipse(PinBrassBrush, null, new Point(x, y), 2.3, 2.3);
                dc.DrawEllipse(PinSpecBrush, null, new Point(x - 0.1, y - 0.4), 0.9, 0.9);
            }
        }

        private static Rgb BulbColorFor(BulbState bulb)
        {
            if (bulb.IsFaulty)
                return new Rgb(1.00, 0.17, 0.22);

            Rgb baseCol = BulbPalette[bulb.ColorIndex % BulbPalette.Length];
            if (bulb.PassGlow > 0.01)
            {
                Rgb target = bulb.Index % 2 == 0
                    ? new Rgb(0.28, 0.93, 0.65)
                    : new Rgb(1.00, 0.84, 0.42);
                double k = Math.Min(1.0, bulb.PassGlow);
                return new Rgb(
                    baseCol.R + (target.R - baseCol.R) * k,
                    baseCol.G + (target.G - baseCol.G) * k,
                    baseCol.B + (target.B - baseCol.B) * k);
            }
            return baseCol;
        }

        private static void DrawBulb(DrawingContext dc, BulbState bulb)
        {
            Rgb color = BulbColorFor(bulb);
            double glow = Math.Max(0.0, Math.Min(1.35, bulb.Brightness));
            double litMix = Math.Max(0.0, Math.Min(1.0, bulb.IsFaulty ? Math.Max(0.3, bulb.Brightness) : bulb.Brightness));

            dc.PushTransform(new TranslateTransform(bulb.AnchorX, bulb.AnchorY));
            dc.PushTransform(new RotateTransform(-bulb.Angle * (180.0 / Math.PI)));

            var bulbCenter = new Point(0, 15.5);
            var brushes = GetBulbBrushes(color, glow, litMix);
            int litBucket = Math.Max(0, Math.Min(LitSteps, (int)Math.Round(litMix * LitSteps)));

            // 1. Volumetric bloom halo + hot inner core glow
            if (glow > 0.02)
            {
                double outerRadius = bulb.IsFaulty ? (26.0 + 8.0 * glow) : (28.0 + 6.0 * glow);
                dc.DrawEllipse(brushes.Outer, null, bulbCenter, outerRadius, outerRadius);
                dc.DrawEllipse(brushes.Inner, null, bulbCenter, 12.5, 12.5);
            }

            // 2. Cord drop stem + ribbed brass socket cap
            dc.DrawRectangle(StemBrush, null, new Rect(-1.4, -1.0, 2.8, 3.6));
            dc.DrawGeometry(CapBrassBrush, null, CapGeo);
            dc.DrawRectangle(CapSpecBrush, null, new Rect(-2.0, 2.8, 1.5, 3.6));
            dc.DrawLine(CapRibPen, new Point(-3.0, 4.6), new Point(3.0, 4.6));

            // 3. Vintage teardrop Edison glass shell
            dc.PushClip(GlassShellGeo);
            dc.DrawGeometry(brushes.Shell, null, GlassShellGeo);

            // Hairpin inner tungsten filament & left shoulder specular highlight
            dc.DrawGeometry(null, FilamentPens[litBucket], FilamentGeo);
            dc.DrawGeometry(null, SpecularPens[litBucket], SpecularGeo);
            dc.Pop(); // clip

            // Delicate outer glass rim stroke
            dc.DrawGeometry(null, RimPens[litBucket], GlassShellGeo);

            dc.Pop(); // rotate
            dc.Pop(); // translate
        }

        private void DrawElf(DrawingContext dc, ElfState elf)
        {
            double baseY = elf.Y - elf.HopOffsetY;
            dc.PushTransform(new TranslateTransform(elf.X, baseY));
            if (!elf.FacingRight)
                dc.PushTransform(new ScaleTransform(-1, 1));

            bool isSitting = elf.Pose.Kind == ElfPoseKind.Sitting;
            bool isRunning = elf.Pose.Kind == ElfPoseKind.Walking || elf.Pose.Kind == ElfPoseKind.Sprinting;
            bool isCelebrating = elf.Pose.Kind == ElfPoseKind.Celebrating;

            double torsoTilt = 0;
            double crouchY = 0;
            switch (elf.Pose.Kind)
            {
                case ElfPoseKind.Sitting:
                    torsoTilt = Math.Sin(_engine.Time * 2.0) * 0.04;
                    crouchY = 3.0;
                    break;
                case ElfPoseKind.Walking:
                    torsoTilt = 0.09;
                    crouchY = Math.Abs(Math.Sin(elf.WalkPhase)) * -1.8;
                    break;
                case ElfPoseKind.Sprinting:
                    torsoTilt = 0.20;
                    crouchY = Math.Abs(Math.Sin(elf.WalkPhase)) * -2.6;
                    break;
                case ElfPoseKind.Bonking:
                    torsoTilt = elf.Pose.Progress < 0.45 ? -0.14 : 0.26;
                    crouchY = 2.5;
                    break;
                case ElfPoseKind.Tinkering:
                    torsoTilt = 0.16;
                    crouchY = 2.0;
                    break;
                case ElfPoseKind.Celebrating:
                    torsoTilt = Math.Sin(elf.WalkPhase * 0.8) * 0.10;
                    crouchY = -1.0;
                    break;
            }

            // Ground shadow on wire
            if (elf.HopOffsetY < 12.0)
            {
                double shadowAlpha = Math.Max(0, 0.35 * (1.0 - elf.HopOffsetY / 14.0));
                var shBrush = new SolidColorBrush(FromRgba(0, 0, 0, shadowAlpha));
                shBrush.Freeze();
                dc.DrawEllipse(shBrush, null, new Point(0, elf.HopOffsetY + 0.25), 8.0, 1.75);
            }

            DrawElfLegs(dc, elf, isSitting, isRunning, isCelebrating);

            dc.PushTransform(new TranslateTransform(0, -9.5 + crouchY));
            dc.PushTransform(new RotateTransform(torsoTilt * (180.0 / Math.PI)));

            DrawElfBackArm(dc, elf);

            // Forest-emerald tunic
            dc.DrawGeometry(ElfTunicBrush, ElfTunicStroke, TunicGeo);

            // Leather belt + warm brass buckle
            dc.DrawRectangle(ElfBeltBrush, null, new Rect(-6.6, -4.2, 13.2, 2.8));
            dc.DrawRectangle(null, ElfBucklePen, new Rect(-1.8, -4.4, 3.8, 3.2));

            // Mint-cream pointy collar
            dc.DrawGeometry(ElfCollarBrush, null, CollarGeo);

            DrawElfHeadAndHat(dc, elf);
            DrawElfFrontArmAndWrench(dc, elf);

            dc.Pop(); // torso rotate
            dc.Pop(); // torso translate
            if (!elf.FacingRight) dc.Pop();
            dc.Pop(); // elf base translate
        }

        private static void DrawElfLegs(DrawingContext dc, ElfState elf, bool isSitting, bool isRunning, bool isCelebrating)
        {
            if (isSitting)
            {
                double kickL = Math.Sin(elf.WalkPhase) * 0.22;
                double kickR = Math.Sin(elf.WalkPhase + 1.6) * 0.22;
                DrawSingleLeg(dc, -3.2, -5.5, kickL - 0.12, 9.5);
                DrawSingleLeg(dc, 3.2, -5.5, kickR + 0.16, 9.5);
            }
            else if (isRunning)
            {
                double stride = elf.Pose.Kind == ElfPoseKind.Sprinting ? 0.55 : 0.36;
                double a1 = Math.Sin(elf.WalkPhase) * stride;
                double a2 = Math.Sin(elf.WalkPhase + Math.PI) * stride;
                DrawSingleLeg(dc, -2.2, -9.5, a1, 9.2);
                DrawSingleLeg(dc, 2.2, -9.5, a2, 9.2);
            }
            else if (isCelebrating)
            {
                DrawSingleLeg(dc, -3.2, -9.5, -0.35, 8.8);
                DrawSingleLeg(dc, 3.2, -9.5, 0.35, 8.8);
            }
            else
            {
                DrawSingleLeg(dc, -3.5, -8.5, -0.22, 8.5);
                DrawSingleLeg(dc, 3.5, -8.5, 0.20, 8.5);
            }
        }

        private static void DrawSingleLeg(DrawingContext dc, double ox, double oy, double angleRad, double length)
        {
            dc.PushTransform(new TranslateTransform(ox, oy));
            dc.PushTransform(new RotateTransform(angleRad * (180.0 / Math.PI)));

            dc.DrawRectangle(ElfStockingBrush, null, new Rect(-2.0, 0, 4.0, length));
            dc.DrawRectangle(ElfStripeBrush, null, new Rect(-2.0, 1.6, 4.0, 1.8));
            dc.DrawRectangle(ElfStripeBrush, null, new Rect(-2.0, 5.0, 4.0, 1.8));

            var boot = new StreamGeometry();
            using (var ctx = boot.Open())
            {
                ctx.BeginFigure(new Point(-2.4, length - 1.5), true, true);
                ctx.LineTo(new Point(2.6, length - 1.5), true, false);
                ctx.QuadraticBezierTo(new Point(5.2, length + 1.4), new Point(6.2, length - 0.6), true, false);
                ctx.QuadraticBezierTo(new Point(5.6, length + 1.6), new Point(4.2, length + 1.6), true, false);
                ctx.LineTo(new Point(-2.6, length + 1.4), true, false);
            }
            boot.Freeze();
            dc.DrawGeometry(ElfBootBrush, null, boot);

            dc.Pop();
            dc.Pop();
        }

        private static void DrawElfBackArm(DrawingContext dc, ElfState elf)
        {
            dc.PushTransform(new TranslateTransform(-4.8, -9.8));
            double armAngle = elf.Pose.Kind switch
            {
                ElfPoseKind.Sitting => -0.35,
                ElfPoseKind.Walking or ElfPoseKind.Sprinting => -0.35 + Math.Sin(elf.WalkPhase) * 0.22,
                ElfPoseKind.Bonking => -0.7 - Math.Sin(elf.Pose.Progress * Math.PI) * 0.4,
                ElfPoseKind.Tinkering => 0.3,
                ElfPoseKind.Celebrating => -2.05,
                _ => -0.35
            };
            dc.PushTransform(new RotateTransform(armAngle * (180.0 / Math.PI)));
            dc.DrawLine(ElfBackSleevePen, new Point(0, 0), new Point(-7.5, 2.5));
            dc.DrawEllipse(ElfMittenBrush, null, new Point(-7.7, 2.6), 1.8, 1.8);
            dc.Pop();
            dc.Pop();
        }

        private void DrawElfHeadAndHat(DrawingContext dc, ElfState elf)
        {
            const double hx = 0.3;
            const double hy = -17.0;

            dc.DrawGeometry(ElfEarBrush, null, LeftEarGeo);
            dc.DrawGeometry(ElfEarBrush, null, RightEarGeo);

            // Warm rosy face + blush
            dc.DrawEllipse(ElfFaceBrush, null, new Point(hx, hy), 6.6, 6.2);
            dc.DrawEllipse(ElfBlushBrush, null, new Point(hx - 3.3, hy + 1.6), 1.5, 1.0);
            dc.DrawEllipse(ElfBlushBrush, null, new Point(hx + 4.1, hy + 1.6), 1.5, 1.0);

            // Eyes
            if (elf.IsBlinking)
            {
                dc.DrawLine(ElfBlinkPen, new Point(hx - 3.0, hy - 0.8), new Point(hx - 0.8, hy - 0.8));
                dc.DrawLine(ElfBlinkPen, new Point(hx + 1.8, hy - 0.8), new Point(hx + 4.0, hy - 0.8));
            }
            else
            {
                dc.DrawEllipse(ElfEyeBrush, null, new Point(hx - 1.75, hy - 0.85), 1.15, 1.25);
                dc.DrawEllipse(ElfEyeBrush, null, new Point(hx + 3.15, hy - 0.85), 1.15, 1.25);
                dc.DrawEllipse(WhiteEyeSpecBrush, null, new Point(hx - 1.85, hy - 1.35), 0.45, 0.45);
                dc.DrawEllipse(WhiteEyeSpecBrush, null, new Point(hx + 3.05, hy - 1.35), 0.45, 0.45);
            }

            // Smile or 'o' mouth during bonking
            if (elf.Pose.Kind == ElfPoseKind.Bonking)
            {
                dc.DrawEllipse(null, ElfMouthPen, new Point(hx + 1.2, hy + 2.9), 1.0, 1.0);
            }
            else
            {
                var smile = new StreamGeometry();
                using (var ctx = smile.Open())
                {
                    ctx.BeginFigure(new Point(hx - 1.2, hy + 2.4), false, false);
                    ctx.QuadraticBezierTo(new Point(hx + 0.8, hy + 4.2), new Point(hx + 2.8, hy + 2.2), true, false);
                }
                smile.Freeze();
                dc.DrawGeometry(null, ElfMouthPen, smile);
            }

            // Floppy forest-emerald hat with swaying jingle bell
            double sway = Math.Sin(_engine.Time * 3.8 + elf.WalkPhase * 0.5) * 2.4;
            double tipX = hx - 13.5 + sway;
            double tipY = hy - 11.2 + Math.Abs(sway) * 0.5;

            var hat = new StreamGeometry();
            using (var ctx = hat.Open())
            {
                ctx.BeginFigure(new Point(hx - 7.4, hy - 3.6), true, true);
                ctx.QuadraticBezierTo(new Point(hx - 4.0, hy - 17.5), new Point(tipX, tipY), true, false);
                ctx.QuadraticBezierTo(new Point(hx + 3.0, hy - 15.0), new Point(hx + 7.2, hy - 4.0), true, false);
            }
            hat.Freeze();
            dc.DrawGeometry(ElfHatBrush, null, hat);

            var stripe = new StreamGeometry();
            using (var ctx = stripe.Open())
            {
                ctx.BeginFigure(new Point(hx - 6.8, hy - 5.2), false, false);
                ctx.QuadraticBezierTo(new Point(hx, hy - 7.0), new Point(hx + 6.6, hy - 5.4), true, false);
            }
            stripe.Freeze();
            dc.DrawGeometry(null, ElfHatStripePen, stripe);

            dc.DrawGeometry(ElfHatBrimBrush, null, HatBrimGeo);

            // Gleaming gold jingle bell
            dc.DrawEllipse(ElfBellBrush, null, new Point(tipX, tipY + 0.2), 2.6, 2.6);
            dc.DrawEllipse(ElfBellSpecBrush, null, new Point(tipX - 0.4, tipY - 0.6), 0.9, 0.9);
        }

        private static void DrawElfFrontArmAndWrench(DrawingContext dc, ElfState elf)
        {
            dc.PushTransform(new TranslateTransform(4.5, -9.8));

            double armAngle;
            bool showMotionArc = false;
            switch (elf.Pose.Kind)
            {
                case ElfPoseKind.Sitting:
                    armAngle = 0.65;
                    break;
                case ElfPoseKind.Walking:
                case ElfPoseKind.Sprinting:
                    armAngle = -0.15 - Math.Sin(elf.WalkPhase) * 0.24;
                    break;
                case ElfPoseKind.Bonking:
                    double progress = elf.Pose.Progress;
                    if (progress < 0.38)
                    {
                        double u = progress / 0.38;
                        armAngle = -0.35 - 1.35 * u;
                    }
                    else if (progress < 0.58)
                    {
                        double u = (progress - 0.38) / 0.20;
                        armAngle = -1.70 + 2.65 * u;
                        showMotionArc = u > 0.25 && u < 0.98;
                    }
                    else
                    {
                        double u = (progress - 0.58) / 0.42;
                        armAngle = 0.95 - 1.10 * u;
                    }
                    break;
                case ElfPoseKind.Tinkering:
                    armAngle = 0.15 + Math.Sin(elf.WalkPhase * 2.0) * 0.42;
                    break;
                case ElfPoseKind.Celebrating:
                    armAngle = -0.88 + Math.Sin(elf.WalkPhase * 1.4) * 0.16;
                    break;
                default:
                    armAngle = 0.65;
                    break;
            }

            if (showMotionArc)
            {
                var arc = new StreamGeometry();
                using (var ctx = arc.Open())
                {
                    var p0 = new Point(Math.Cos(-1.35) * 16.0, Math.Sin(-1.35) * 16.0);
                    var p1 = new Point(Math.Cos(0.85) * 16.0, Math.Sin(0.85) * 16.0);
                    ctx.BeginFigure(p0, false, false);
                    ctx.ArcTo(p1, new Size(16.0, 16.0), 0, false, SweepDirection.Clockwise, true, false);
                }
                arc.Freeze();
                dc.DrawGeometry(null, MotionArcPen, arc);
            }

            dc.PushTransform(new RotateTransform(armAngle * (180.0 / Math.PI)));

            // Emerald sleeve + hand
            dc.DrawLine(ElfFrontSleevePen, new Point(0, 0), new Point(7.5, 1.2));
            dc.DrawEllipse(ElfFaceBrush, null, new Point(8.0, 1.2), 1.8, 1.8);

            // Candy-cane striped mini wrench
            if (elf.Pose.Kind != ElfPoseKind.Sitting)
            {
                dc.PushTransform(new TranslateTransform(8.2, 1.0));
                double wrenchTilt = elf.Pose.Kind == ElfPoseKind.Bonking ? 0.20 : -0.35;
                dc.PushTransform(new RotateTransform(wrenchTilt * (180.0 / Math.PI)));

                dc.PushClip(WrenchClipGeo);
                dc.DrawRectangle(WrenchShaftBrush, null, new Rect(-1.5, -1.6, 12.5, 3.2));
                for (double sx = -1.0; sx <= 11.0; sx += 3.6)
                {
                    dc.DrawLine(WrenchStripePen, new Point(sx, -2.5), new Point(sx + 2.2, 2.5));
                }
                dc.Pop(); // clip

                dc.DrawGeometry(WrenchJawBrush, WrenchJawStroke, WrenchJawGeo);

                dc.Pop();
                dc.Pop();
            }

            dc.Pop();
            dc.Pop();
        }

        private void DrawSparks(DrawingContext dc)
        {
            var sparks = _engine.Sparks;
            for (int i = 0; i < sparks.Count; i++)
            {
                var sp = sparks[i];
                double alpha = Math.Max(0.0, Math.Min(1.0, sp.Life / Math.Max(0.01, sp.MaxLife)));
                switch (sp.Kind)
                {
                    case SparkKind.Electric:
                        var pen = MakePen(FromRgba(1.0, 0.82, 0.25, alpha), 1.5);
                        dc.DrawLine(pen, new Point(sp.X, sp.Y), new Point(sp.X - sp.Vx * 0.032, sp.Y - sp.Vy * 0.032));
                        var dotBrush = new SolidColorBrush(FromRgba(1.0, 0.97, 0.86, alpha));
                        dotBrush.Freeze();
                        dc.DrawEllipse(dotBrush, null, new Point(sp.X, sp.Y), 1.3, 1.3);
                        break;

                    case SparkKind.BonkStar:
                        DrawFourPointStar(dc, sp.X, sp.Y, 4.8 * (0.5 + 0.5 * alpha), FromRgba(1.0, 0.90, 0.42, alpha));
                        break;

                    case SparkKind.PassGlitter:
                        bool isEmerald = ((int)Math.Abs(sp.Vx)) % 2 == 0;
                        Color col = isEmerald
                            ? FromRgba(0.35, 0.95, 0.70, alpha * 0.9)
                            : FromRgba(1.0, 0.91, 0.55, alpha * 0.9);
                        DrawFourPointStar(dc, sp.X, sp.Y, 3.4 * (0.4 + 0.6 * alpha), col);
                        break;
                }
            }
        }

        private static void DrawFourPointStar(DrawingContext dc, double cx, double cy, double radius, Color color)
        {
            double inner = radius * 0.32;
            var star = new StreamGeometry();
            using (var ctx = star.Open())
            {
                ctx.BeginFigure(new Point(cx, cy - radius), true, true);
                ctx.LineTo(new Point(cx + inner, cy - inner), false, false);
                ctx.LineTo(new Point(cx + radius, cy), false, false);
                ctx.LineTo(new Point(cx + inner, cy + inner), false, false);
                ctx.LineTo(new Point(cx, cy + radius), false, false);
                ctx.LineTo(new Point(cx - inner, cy + inner), false, false);
                ctx.LineTo(new Point(cx - radius, cy), false, false);
                ctx.LineTo(new Point(cx - inner, cy - inner), false, false);
            }
            star.Freeze();
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            dc.DrawGeometry(brush, null, star);
        }

        // MARK: - Static Geometry & Brush Builders

        private static Color FromRgba(double r, double g, double b, double a)
        {
            return Color.FromArgb(
                (byte)Math.Max(0, Math.Min(255, Math.Round(a * 255.0))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(r * 255.0))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(g * 255.0))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(b * 255.0))));
        }

        private static SolidColorBrush MakeBrush(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private static Pen MakePen(Color color, double thickness)
        {
            var br = new SolidColorBrush(color);
            br.Freeze();
            var p = new Pen(br, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            p.Freeze();
            return p;
        }

        private static Pen MakeDashedPen(Color color, double thickness, double[] dashes)
        {
            var br = new SolidColorBrush(color);
            br.Freeze();
            var p = new Pen(br, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                DashStyle = new DashStyle(dashes, 0)
            };
            p.Freeze();
            return p;
        }

        private static Geometry BuildRoundedRectGeo(Rect rect, double radius)
        {
            var g = new RectangleGeometry(rect, radius, radius);
            g.Freeze();
            return g;
        }

        private static Geometry BuildGlassShellGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-2.6, 6.8), true, true);
                ctx.BezierTo(new Point(-3.2, 10.0), new Point(-6.4, 12.4), new Point(-6.0, 16.0), true, true);
                ctx.BezierTo(new Point(-5.6, 20.6), new Point(-2.8, 23.2), new Point(0.0, 23.2), true, true);
                ctx.BezierTo(new Point(2.8, 23.2), new Point(5.6, 20.6), new Point(6.0, 16.0), true, true);
                ctx.BezierTo(new Point(6.4, 12.4), new Point(3.2, 10.0), new Point(2.6, 6.8), true, true);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildFilamentGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-1.4, 7.4), false, false);
                ctx.LineTo(new Point(-1.9, 15.6), true, false);
                ctx.QuadraticBezierTo(new Point(0.0, 18.6), new Point(1.9, 15.6), true, false);
                ctx.LineTo(new Point(1.4, 7.4), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildSpecularGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-3.5, 11.4), false, false);
                ctx.QuadraticBezierTo(new Point(-4.7, 15.0), new Point(-3.2, 18.2), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildTunicGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-5.5, -11.5), true, true);
                ctx.LineTo(new Point(5.5, -11.5), true, false);
                ctx.LineTo(new Point(8.2, 1.5), true, false);
                ctx.LineTo(new Point(4.0, -0.5), true, false);
                ctx.LineTo(new Point(0.0, 2.2), true, false);
                ctx.LineTo(new Point(-4.0, -0.5), true, false);
                ctx.LineTo(new Point(-8.2, 1.5), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildCollarGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(-6.2, -11.5), true, true);
                ctx.LineTo(new Point(-3.2, -7.8), true, false);
                ctx.LineTo(new Point(0.0, -10.0), true, false);
                ctx.LineTo(new Point(3.4, -7.8), true, false);
                ctx.LineTo(new Point(6.2, -11.5), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildLeftEarGeometry()
        {
            const double hx = 0.3, hy = -17.0;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(hx - 5.2, hy - 1.0), true, true);
                ctx.LineTo(new Point(hx - 10.2, hy - 3.6), true, false);
                ctx.LineTo(new Point(hx - 5.0, hy + 2.2), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildRightEarGeometry()
        {
            const double hx = 0.3, hy = -17.0;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(hx + 5.2, hy - 1.0), true, true);
                ctx.LineTo(new Point(hx + 9.4, hy - 3.4), true, false);
                ctx.LineTo(new Point(hx + 4.8, hy + 2.0), true, false);
            }
            g.Freeze();
            return g;
        }

        private static Geometry BuildWrenchJawGeometry()
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(9.8, -3.2), true, true);
                ctx.LineTo(new Point(14.6, -3.6), true, false);
                ctx.LineTo(new Point(15.2, -1.5), true, false);
                ctx.LineTo(new Point(12.2, -1.2), true, false);
                ctx.LineTo(new Point(12.2, 1.2), true, false);
                ctx.LineTo(new Point(15.2, 1.5), true, false);
                ctx.LineTo(new Point(14.6, 3.6), true, false);
                ctx.LineTo(new Point(9.8, 3.2), true, false);
            }
            g.Freeze();
            return g;
        }
    }
}
