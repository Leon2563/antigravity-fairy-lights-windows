using System;
using System.Collections.Generic;
using System.Linq;

namespace AntigravityFairyLights
{
    public enum StrandMode
    {
        Idle,
        Thinking,
        Repair,
        Fault,
        Pass,
        Demo
    }

    public enum ElfPoseKind
    {
        Sitting,
        Walking,
        Sprinting,
        Bonking,
        Celebrating,
        Tinkering
    }

    public readonly struct ElfPose : IEquatable<ElfPose>
    {
        public ElfPoseKind Kind { get; }
        public int StrikeIndex { get; }
        public double Progress { get; }

        public ElfPose(ElfPoseKind kind, int strikeIndex = 0, double progress = 0)
        {
            Kind = kind;
            StrikeIndex = strikeIndex;
            Progress = progress;
        }

        public static ElfPose Sitting => new ElfPose(ElfPoseKind.Sitting);
        public static ElfPose Walking => new ElfPose(ElfPoseKind.Walking);
        public static ElfPose Sprinting => new ElfPose(ElfPoseKind.Sprinting);
        public static ElfPose Bonking(int strikeIndex, double progress) => new ElfPose(ElfPoseKind.Bonking, strikeIndex, progress);
        public static ElfPose Celebrating => new ElfPose(ElfPoseKind.Celebrating);
        public static ElfPose Tinkering => new ElfPose(ElfPoseKind.Tinkering);

        public bool Equals(ElfPose other) =>
            Kind == other.Kind && StrikeIndex == other.StrikeIndex && Progress.Equals(other.Progress);
        public override bool Equals(object? obj) => obj is ElfPose other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, StrikeIndex, Progress);
        public static bool operator ==(ElfPose a, ElfPose b) => a.Equals(b);
        public static bool operator !=(ElfPose a, ElfPose b) => !a.Equals(b);
    }

    public enum SoundCueKind
    {
        BulbChime,
        FaultSputter,
        WrenchBonk,
        PassChord
    }

    public readonly struct SoundCue : IEquatable<SoundCue>
    {
        public SoundCueKind Kind { get; }
        public int Index { get; }
        public int Total { get; }
        public double Intensity { get; }
        public int Strike { get; }

        private SoundCue(SoundCueKind kind, int index = 0, int total = 0, double intensity = 0, int strike = 0)
        {
            Kind = kind;
            Index = index;
            Total = total;
            Intensity = intensity;
            Strike = strike;
        }

        public static SoundCue BulbChime(int index, int total, double intensity) =>
            new SoundCue(SoundCueKind.BulbChime, index: index, total: total, intensity: intensity);
        public static SoundCue FaultSputter => new SoundCue(SoundCueKind.FaultSputter);
        public static SoundCue WrenchBonk(int strike) => new SoundCue(SoundCueKind.WrenchBonk, strike: strike);
        public static SoundCue PassChord => new SoundCue(SoundCueKind.PassChord);

        public bool Equals(SoundCue other) =>
            Kind == other.Kind && Index == other.Index && Total == other.Total &&
            Intensity.Equals(other.Intensity) && Strike == other.Strike;
        public override bool Equals(object? obj) => obj is SoundCue other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Index, Total, Intensity, Strike);
        public static bool operator ==(SoundCue a, SoundCue b) => a.Equals(b);
        public static bool operator !=(SoundCue a, SoundCue b) => !a.Equals(b);
    }

    public enum SparkKind
    {
        Electric,
        BonkStar,
        PassGlitter
    }

    public struct SparkParticle
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Life;
        public double MaxLife;
        public SparkKind Kind;

        public SparkParticle(double x, double y, double vx, double vy, double life, double maxLife, SparkKind kind)
        {
            X = x;
            Y = y;
            Vx = vx;
            Vy = vy;
            Life = life;
            MaxLife = maxLife;
            Kind = kind;
        }
    }

    public struct BulbState
    {
        public int Index;
        public double AnchorX;
        public double AnchorY;
        public double Angle;
        public double AngularVelocity;
        public int ColorIndex;
        public bool IsLit;
        public double LitProgress;
        public double Brightness;
        public bool IsFaulty;
        public double PassGlow;
        public double ChimeCooldown;

        public BulbState(int index, double anchorX, double anchorY, int colorIndex = 0)
        {
            Index = index;
            AnchorX = anchorX;
            AnchorY = anchorY;
            Angle = 0;
            AngularVelocity = 0;
            ColorIndex = colorIndex;
            IsLit = false;
            LitProgress = 0.0;
            Brightness = 0.0;
            IsFaulty = false;
            PassGlow = 0.0;
            ChimeCooldown = 0.0;
        }
    }

    public struct ElfState
    {
        public double X;
        public double Y;
        public bool FacingRight;
        public ElfPose Pose;
        public double WalkPhase;
        public double HopOffsetY;
        public double BlinkTimer;
        public bool IsBlinking;

        public ElfState(double x, double y)
        {
            X = x;
            Y = y;
            FacingRight = true;
            Pose = ElfPose.Sitting;
            WalkPhase = 0;
            HopOffsetY = 0;
            BlinkTimer = 2.4;
            IsBlinking = false;
        }
    }

    public sealed class PhysicsEngine
    {
        public double Width { get; private set; }
        public double CordBaseY { get; private set; }
        public StrandMode Mode { get; private set; } = StrandMode.Idle;
        public BulbState[] Bulbs { get; private set; } = Array.Empty<BulbState>();
        public ElfState Elf;
        public List<SparkParticle> Sparks { get; } = new List<SparkParticle>(64);
        public double Time { get; private set; }

        private double _modeElapsed;
        private int? _faultBulbIndex;
        private readonly List<int> _repairQueue = new List<int>();
        private RepairSubPhase _repairPhase = RepairSubPhase.None;
        private double _repairPhaseElapsed;
        private readonly List<SoundCue> _pendingCues = new List<SoundCue>();
        private double _sparkAccumulator;
        private double _patrolDirection = 1.0;
        private int _demoStage;
        private ulong _rngState = 0x5A17_C0DE_2026_1205UL;
        private bool _bonk1HitEmitted;
        private bool _bonk2HitEmitted;
        private double _tinkerTapTimer;
        private int _passOriginIndex;
        private double _demoPassStartTime;
        private double _repairStandOffset = -18.0;

        private enum RepairSubPhase
        {
            None,
            Panic,
            Sprint,
            Bonk1,
            PauseBetweenBonks,
            Bonk2
        }

        public const double CordAnchorMarginX = 3.0;
        public const double RightCaptionSafeZone = 140.0;
        private const double MarginX = CordAnchorMarginX;
        private const double BulbLength = 14.0;
        private const double MaxAngle = 1.25;
        private const double MaxAngularVelocity = 14.0;
        private const double ChimeCooldownDuration = 0.16;

        public double SafeRightX => Width > 420.0 ? Math.Max(MarginX + 180.0, Width - RightCaptionSafeZone) : Width - MarginX;

        public PhysicsEngine(double width = 1100.0, double cordBaseY = 46.0)
        {
            Width = Math.Max(240.0, width);
            CordBaseY = cordBaseY;
            Elf = new ElfState(Math.Min(SafeRightX - 36.0, Width * 0.24), cordBaseY);
            RebuildBulbs(preserveDynamics: false);
            Elf.Y = CordY(Elf.X);
        }

        /// <summary>
        /// Returns true when high-FPS (60fps) animation is beneficial (active swinging, sparks, elf moving, or non-idle mode).
        /// When false, the host loop can throttle rendering to 15fps to minimize idle CPU/GPU usage.
        /// </summary>
        public bool NeedsHighFrameRate()
        {
            if (Mode != StrandMode.Idle) return true;
            if (Sparks.Count > 0) return true;
            for (int i = 0; i < Bulbs.Length; i++)
            {
                var b = Bulbs[i];
                if (Math.Abs(b.Angle) > 0.035 || Math.Abs(b.AngularVelocity) > 0.08) return true;
                double targetLit = b.IsLit ? 1.0 : 0.0;
                if (Math.Abs(b.LitProgress - targetLit) > 0.01) return true;
                if (b.PassGlow > 0.01 || b.IsFaulty) return true;
            }
            return false;
        }

        public void Configure(double newWidth, double newCordBaseY)
        {
            double clampedW = Math.Max(240.0, newWidth);
            bool widthChanged = Math.Abs(clampedW - Width) > 1.0;
            bool yChanged = Math.Abs(newCordBaseY - CordBaseY) > 0.5;
            if (!widthChanged && !yChanged) return;

            double oldFraction = Width > 0 ? Elf.X / Width : 0.24;
            Width = clampedW;
            CordBaseY = newCordBaseY;
            Elf.X = Math.Min(Math.Max(MarginX + 24.0, oldFraction * Width), Math.Max(MarginX + 24.0, SafeRightX - 24.0));
            RebuildBulbs(preserveDynamics: true);
            if (_faultBulbIndex.HasValue && _faultBulbIndex.Value >= Bulbs.Length)
            {
                int mid = Bulbs.Length / 2;
                _faultBulbIndex = mid;
                Bulbs[mid].IsFaulty = true;
            }
            Elf.Y = CordY(Elf.X);
        }

        public int SwoopCount => Width >= 1320.0 ? 4 : 3;

        public double CordY(double x)
        {
            double span = Math.Max(1.0, Width - MarginX * 2.0);
            double clampedX = Math.Min(Math.Max(x, MarginX), Width - MarginX);
            double u = (clampedX - MarginX) / span;
            double swoops = SwoopCount;
            double scaled = u * swoops;
            double localT = scaled - Math.Floor(scaled);
            // Tighter festive catenary sag (10 DIP) so lights stay compact while giving the Elf full hat headroom;
            // gently taper sag over the right caption buttons so the wire anchors cleanly at the right edge.
            double sagAmplitude = 10.0;
            if (Width > 420.0 && clampedX > SafeRightX)
            {
                double rightT = Math.Min(1.0, (clampedX - SafeRightX) / Math.Max(1.0, (Width - MarginX) - SafeRightX));
                sagAmplitude *= (1.0 - 0.65 * rightT);
            }
            double baseSag = sagAmplitude * Math.Sin(Math.PI * localT);

            double dxElf = clampedX - Elf.X;
            const double sigma = 46.0;
            double elfWeightFactor = Elf.HopOffsetY > 1.0 ? Math.Max(0.0, 1.0 - Elf.HopOffsetY / 14.0) : 1.0;
            double elfDip = 4.5 * elfWeightFactor * Math.Exp(-(dxElf * dxElf) / (2.0 * sigma * sigma));

            return CordBaseY + baseSag + elfDip;
        }

        public void SetMode(StrandMode newMode)
        {
            Mode = newMode;
            _modeElapsed = 0;
            _sparkAccumulator = 0;
            _demoStage = 0;
            _repairPhase = RepairSubPhase.None;
            _repairPhaseElapsed = 0;
            _bonk1HitEmitted = false;
            _bonk2HitEmitted = false;
            _tinkerTapTimer = 0;
            Elf.HopOffsetY = 0;

            ClearAllFaults();

            switch (newMode)
            {
                case StrandMode.Idle:
                    Elf.Pose = ElfPose.Sitting;
                    for (int i = 0; i < Bulbs.Length; i++) Bulbs[i].PassGlow = 0;
                    break;
                case StrandMode.Thinking:
                    Elf.Pose = ElfPose.Walking;
                    _patrolDirection = Elf.X > Width * 0.5 ? -1.0 : 1.0;
                    Elf.FacingRight = _patrolDirection > 0;
                    break;
                case StrandMode.Repair:
                    StartFaultOnCentralBulb(latched: false);
                    break;
                case StrandMode.Fault:
                    StartFaultOnCentralBulb(latched: true);
                    break;
                case StrandMode.Pass:
                    EnterPassCelebration(_faultBulbIndex ?? (Bulbs.Length / 2));
                    break;
                case StrandMode.Demo:
                    Elf.Pose = ElfPose.Sitting;
                    Elf.X = MarginX + (Width - MarginX * 2.0) * 0.22;
                    Elf.FacingRight = true;
                    for (int i = 0; i < Bulbs.Length; i++) Bulbs[i].PassGlow = 0;
                    break;
            }
        }

        public List<SoundCue> FuseBulb(int index, bool autoDispatch = true)
        {
            if (Bulbs.Length == 0) return new List<SoundCue>();
            int idx = Math.Max(0, Math.Min(Bulbs.Length - 1, index));
            Bulbs[idx].IsFaulty = true;
            Bulbs[idx].IsLit = true;
            Bulbs[idx].PassGlow = 0;
            Bulbs[idx].AngularVelocity = ClampVelocity(Bulbs[idx].AngularVelocity + 3.6);
            SpawnElectricSparks(idx, 8);

            if (!_repairQueue.Contains(idx))
                _repairQueue.Add(idx);

            if (autoDispatch && Mode != StrandMode.Repair)
            {
                Mode = StrandMode.Repair;
                _modeElapsed = 0;
                SelectNextQueuedFault(usePanicPause: true);
            }
            else if (!_faultBulbIndex.HasValue)
            {
                SelectNextQueuedFault(usePanicPause: true);
            }
            return new List<SoundCue> { SoundCue.FaultSputter };
        }

        public void TurnAllLightsOff()
        {
            ClearAllFaults();
            Mode = StrandMode.Idle;
            _modeElapsed = 0;
            Elf.Pose = ElfPose.Sitting;
            Elf.HopOffsetY = 0;
            for (int i = 0; i < Bulbs.Length; i++)
            {
                Bulbs[i].IsLit = false;
                Bulbs[i].PassGlow = 0;
            }
        }

        public void TurnAllLightsOn()
        {
            for (int i = 0; i < Bulbs.Length; i++)
                Bulbs[i].IsLit = true;
        }

        public bool ApplyExternalCommand(string raw)
        {
            string token = raw.Trim().ToLowerInvariant();
            switch (token)
            {
                case "idle": SetMode(StrandMode.Idle); return true;
                case "off": TurnAllLightsOff(); return true;
                case "on": TurnAllLightsOn(); return true;
                case "thinking": SetMode(StrandMode.Thinking); return true;
                case "repair": SetMode(StrandMode.Repair); return true;
                case "fault": SetMode(StrandMode.Fault); return true;
                case "pass": SetMode(StrandMode.Pass); return true;
                case "demo": SetMode(StrandMode.Demo); return true;
                case "strum":
                    _pendingCues.AddRange(StrumAll());
                    return true;
                default:
                    return false;
            }
        }

        public List<SoundCue> ApplyCursorMove(double localX, double localY, double velocityX)
        {
            var cues = new List<SoundCue>();
            double clampedVelX = Math.Max(-1600.0, Math.Min(1600.0, velocityX));
            double effectiveSpeed = Math.Abs(clampedVelX) < 60.0 ? (clampedVelX >= 0 ? 180.0 : -180.0) : clampedVelX;
            bool hadUnlitBefore = false;
            for (int i = 0; i < Bulbs.Length; i++)
            {
                if (!Bulbs[i].IsLit) { hadUnlitBefore = true; break; }
            }
            int? lastNewlyLitIndex = null;

            for (int i = 0; i < Bulbs.Length; i++)
            {
                var b = Bulbs[i];
                double tipX = b.AnchorX + Math.Sin(b.Angle) * BulbLength;
                double tipY = b.AnchorY + Math.Cos(b.Angle) * BulbLength;
                double dx = localX - tipX;
                double dy = localY - tipY;
                double distSq = dx * dx + dy * dy;
                if (distSq <= 32.0 * 32.0)
                {
                    bool turnedOnNow = !Bulbs[i].IsLit;
                    if (turnedOnNow)
                    {
                        Bulbs[i].IsLit = true;
                        lastNewlyLitIndex = i;
                        SpawnPassGlitter(i, 4);
                    }

                    double impulse = Math.Max(-7.5, Math.Min(7.5, effectiveSpeed * 0.011));
                    Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + impulse);
                    if (turnedOnNow || Bulbs[i].ChimeCooldown <= 0)
                    {
                        Bulbs[i].ChimeCooldown = ChimeCooldownDuration;
                        double intensity = Math.Min(1.0, Math.Max(0.32, Math.Abs(effectiveSpeed) / 900.0));
                        cues.Add(SoundCue.BulbChime(i, Bulbs.Length, intensity));
                    }
                }
            }

            if (hadUnlitBefore && lastNewlyLitIndex.HasValue && Bulbs.Length > 0 && Mode != StrandMode.Repair)
            {
                bool anyFaulty = false;
                bool allLit = true;
                for (int i = 0; i < Bulbs.Length; i++)
                {
                    if (Bulbs[i].IsFaulty) anyFaulty = true;
                    if (!Bulbs[i].IsLit) allLit = false;
                }
                if (!anyFaulty && allLit)
                {
                    EnterPassCelebration(lastNewlyLitIndex.Value);
                    cues.Add(SoundCue.PassChord);
                    _pendingCues.RemoveAll(c => c == SoundCue.PassChord);
                }
            }

            return cues;
        }

        public void ApplyWindowDeltaX(double dx)
        {
            if (Math.Abs(dx) <= 0.25) return;
            double clampedDx = Math.Max(-90.0, Math.Min(90.0, dx));
            double impulse = -clampedDx * 0.14;
            for (int i = 0; i < Bulbs.Length; i++)
            {
                Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + impulse);
            }
        }

        public List<SoundCue> StrumAll()
        {
            var cues = new List<SoundCue>();
            for (int i = 0; i < Bulbs.Length; i++)
            {
                double phaseFactor = 0.6 + 0.4 * Math.Sin(i * 0.7);
                Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + 4.8 * phaseFactor);
                if (i % 3 == 0 && Bulbs[i].ChimeCooldown <= 0)
                {
                    Bulbs[i].ChimeCooldown = ChimeCooldownDuration;
                    cues.Add(SoundCue.BulbChime(i, Bulbs.Length, 0.65));
                }
            }
            return cues;
        }

        public List<SoundCue> Step(double rawDt)
        {
            double dt = Math.Min(Math.Max(rawDt, 0.0), 1.0 / 30.0);
            Time += dt;
            _modeElapsed += dt;

            var cues = new List<SoundCue>(_pendingCues);
            _pendingCues.Clear();

            UpdateBlink(dt);
            UpdateModeAndElf(dt, cues);
            UpdateBulbAnchorsAndSprings(dt);
            UpdateBulbBrightness(dt);
            UpdateSparks(dt);

            Elf.Y = CordY(Elf.X);
            return cues;
        }

        private void RebuildBulbs(bool preserveDynamics)
        {
            double leftStart = MarginX + 18.0;
            double rightEnd = Math.Max(leftStart + 100.0, SafeRightX - 10.0);
            double span = Math.Max(100.0, rightEnd - leftStart);
            int targetCount = Math.Min(24, Math.Max(8, (int)Math.Round(span / 68.0, MidpointRounding.AwayFromZero)));
            var oldBulbs = Bulbs;
            var next = new BulbState[targetCount];

            for (int i = 0; i < targetCount; i++)
            {
                double t = targetCount == 1 ? 0.5 : (double)i / (targetCount - 1);
                double ax = leftStart + span * t;
                double ay = CordY(ax);
                var b = new BulbState(i, ax, ay, i % 5);
                if (preserveDynamics && i < oldBulbs.Length)
                {
                    b.Angle = oldBulbs[i].Angle;
                    b.AngularVelocity = oldBulbs[i].AngularVelocity;
                    b.IsLit = oldBulbs[i].IsLit;
                    b.LitProgress = oldBulbs[i].LitProgress;
                    b.Brightness = oldBulbs[i].Brightness;
                    b.IsFaulty = oldBulbs[i].IsFaulty;
                    b.PassGlow = oldBulbs[i].PassGlow;
                    b.ChimeCooldown = oldBulbs[i].ChimeCooldown;
                }
                next[i] = b;
            }
            Bulbs = next;
        }

        private void ClearAllFaults()
        {
            for (int i = 0; i < Bulbs.Length; i++) Bulbs[i].IsFaulty = false;
            _faultBulbIndex = null;
            _repairQueue.Clear();
        }

        private void SelectNextQueuedFault(bool usePanicPause)
        {
            _repairQueue.RemoveAll(idx => idx < 0 || idx >= Bulbs.Length || !Bulbs[idx].IsFaulty);
            if (_repairQueue.Count == 0)
            {
                _faultBulbIndex = null;
                return;
            }
            int nextIdx = _repairQueue[0];
            double bestDist = Math.Abs(Bulbs[nextIdx].AnchorX - Elf.X);
            for (int k = 1; k < _repairQueue.Count; k++)
            {
                int cand = _repairQueue[k];
                double d = Math.Abs(Bulbs[cand].AnchorX - Elf.X);
                if (d < bestDist)
                {
                    bestDist = d;
                    nextIdx = cand;
                }
            }
            _faultBulbIndex = nextIdx;
            _passOriginIndex = nextIdx;
            _repairStandOffset = Elf.X <= Bulbs[nextIdx].AnchorX ? -18.0 : 18.0;
            _repairPhase = usePanicPause ? RepairSubPhase.Panic : RepairSubPhase.Sprint;
            _repairPhaseElapsed = 0;
            _bonk1HitEmitted = false;
            _bonk2HitEmitted = false;
            Elf.FacingRight = Bulbs[nextIdx].AnchorX >= Elf.X;
        }

        private void StartFaultOnCentralBulb(bool latched)
        {
            int[] candidates =
            {
                Math.Max(1, Math.Min(Bulbs.Length - 2, Bulbs.Length / 2)),
                Math.Max(1, Math.Min(Bulbs.Length - 2, Bulbs.Length / 3)),
                Math.Max(1, Math.Min(Bulbs.Length - 2, (Bulbs.Length * 2) / 3)),
            };
            int idx = candidates[0];
            if (!latched)
            {
                double maxDist = -1;
                foreach (int c in candidates)
                {
                    double d = Math.Abs(Bulbs[c].AnchorX - Elf.X);
                    if (d > maxDist) { maxDist = d; idx = c; }
                }
            }
            _faultBulbIndex = idx;
            _repairQueue.Clear();
            _repairQueue.Add(idx);
            _passOriginIndex = idx;
            Bulbs[idx].IsFaulty = true;
            Bulbs[idx].AngularVelocity = ClampVelocity(Bulbs[idx].AngularVelocity + 3.2);
            _repairPhase = RepairSubPhase.Panic;
            _repairPhaseElapsed = 0;
            _bonk1HitEmitted = false;
            _bonk2HitEmitted = false;
            _tinkerTapTimer = 0;
            _repairStandOffset = Elf.X <= Bulbs[idx].AnchorX ? -18.0 : 18.0;
            _pendingCues.Add(SoundCue.FaultSputter);
            SpawnElectricSparks(idx, 7);
            Elf.FacingRight = Bulbs[idx].AnchorX >= Elf.X;
        }

        private void EnterPassCelebration(int originIndex)
        {
            ClearAllFaults();
            Mode = StrandMode.Pass;
            _modeElapsed = 0;
            _passOriginIndex = Math.Max(0, Math.Min(Bulbs.Length - 1, originIndex));
            Elf.Pose = ElfPose.Celebrating;
            Elf.HopOffsetY = 0;
            _pendingCues.Add(SoundCue.PassChord);
            for (int i = 0; i < Bulbs.Length; i++)
            {
                Bulbs[i].IsLit = true;
                Bulbs[i].PassGlow = 1.0;
                double sign = i % 2 == 0 ? 1.0 : -1.0;
                Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + sign * 2.2);
            }
            SpawnPassGlitter(_passOriginIndex, 16);
        }

        private void UpdateBlink(double dt)
        {
            Elf.BlinkTimer -= dt;
            if (Elf.IsBlinking)
            {
                if (Elf.BlinkTimer <= 0)
                {
                    Elf.IsBlinking = false;
                    Elf.BlinkTimer = 2.2 + NextRand() * 2.6;
                }
            }
            else if (Elf.BlinkTimer <= 0)
            {
                Elf.IsBlinking = true;
                Elf.BlinkTimer = 0.14;
            }
        }

        private void UpdateModeAndElf(double dt, List<SoundCue> cues)
        {
            switch (Mode)
            {
                case StrandMode.Idle:
                    Elf.Pose = ElfPose.Sitting;
                    Elf.WalkPhase += dt * 2.8;
                    Elf.HopOffsetY = 0;
                    for (int i = 0; i < Bulbs.Length; i++)
                    {
                        double breeze = Math.Sin(Time * 1.15 + i * 0.55) * 0.42;
                        Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + breeze * dt);
                    }
                    break;

                case StrandMode.Thinking:
                    Elf.Pose = ElfPose.Walking;
                    Elf.HopOffsetY = 0;
                    Elf.X += _patrolDirection * 110.0 * dt;
                    Elf.WalkPhase += dt * 7.5;
                    double minX = MarginX + 44.0;
                    double maxX = Math.Max(minX + 20.0, SafeRightX - 32.0);
                    if (Elf.X <= minX) { Elf.X = minX; _patrolDirection = 1.0; }
                    else if (Elf.X >= maxX) { Elf.X = maxX; _patrolDirection = -1.0; }
                    Elf.FacingRight = _patrolDirection > 0;
                    for (int i = 0; i < Bulbs.Length; i++)
                    {
                        if (!Bulbs[i].IsLit && Math.Abs(Bulbs[i].AnchorX - Elf.X) < 28.0)
                        {
                            Bulbs[i].IsLit = true;
                            SpawnPassGlitter(i, 3);
                        }
                    }
                    break;

                case StrandMode.Repair:
                    StepRepairSequence(dt, latched: false, cues);
                    break;

                case StrandMode.Fault:
                    StepRepairSequence(dt, latched: true, cues);
                    break;

                case StrandMode.Pass:
                    StepPassCelebration(dt);
                    if (_modeElapsed >= 2.8)
                    {
                        Mode = StrandMode.Idle;
                        _modeElapsed = 0;
                        Elf.Pose = ElfPose.Sitting;
                        Elf.HopOffsetY = 0;
                    }
                    break;

                case StrandMode.Demo:
                    StepDemoChoreography(dt, cues);
                    break;
            }
        }

        private void StepRepairSequence(double dt, bool latched, List<SoundCue> cues)
        {
            if (!_faultBulbIndex.HasValue || _faultBulbIndex.Value >= Bulbs.Length)
            {
                Mode = StrandMode.Idle;
                Elf.Pose = ElfPose.Sitting;
                return;
            }
            int fIdx = _faultBulbIndex.Value;
            double targetBulbX = Bulbs[fIdx].AnchorX;
            double standX = Math.Min(Math.Max(MarginX + 36.0, SafeRightX - 24.0), Math.Max(MarginX + 36.0, targetBulbX + _repairStandOffset));

            _sparkAccumulator += dt;
            if (_sparkAccumulator >= 0.22)
            {
                _sparkAccumulator = 0;
                for (int idx = 0; idx < Bulbs.Length; idx++)
                {
                    if (Bulbs[idx].IsFaulty)
                    {
                        SpawnElectricSparks(idx, 3);
                        Bulbs[idx].AngularVelocity = ClampVelocity(Bulbs[idx].AngularVelocity + (NextRand() - 0.5) * 2.6);
                    }
                }
            }

            _repairPhaseElapsed += dt;

            switch (_repairPhase)
            {
                case RepairSubPhase.None:
                case RepairSubPhase.Panic:
                    Elf.Pose = ElfPose.Sitting;
                    Elf.FacingRight = targetBulbX >= Elf.X;
                    if (_repairPhaseElapsed >= 0.30)
                    {
                        _repairPhase = RepairSubPhase.Sprint;
                        _repairPhaseElapsed = 0;
                    }
                    break;

                case RepairSubPhase.Sprint:
                    Elf.Pose = ElfPose.Sprinting;
                    double dx = standX - Elf.X;
                    Elf.FacingRight = dx >= 0;
                    double stepDist = 370.0 * dt;
                    Elf.WalkPhase += dt * 16.5;
                    if (Math.Abs(dx) <= Math.Max(stepDist, 8.0))
                    {
                        Elf.X = standX;
                        Elf.FacingRight = targetBulbX >= Elf.X;
                        _repairPhase = RepairSubPhase.Bonk1;
                        _repairPhaseElapsed = 0;
                        _bonk1HitEmitted = false;
                        _bonk2HitEmitted = false;
                    }
                    else
                    {
                        Elf.X += (dx > 0 ? 1.0 : -1.0) * stepDist;
                    }
                    break;

                case RepairSubPhase.Bonk1:
                    if (latched)
                    {
                        Elf.Pose = ElfPose.Tinkering;
                        Elf.WalkPhase += dt * 4.5;
                        _tinkerTapTimer += dt;
                        if (_tinkerTapTimer >= 1.15)
                        {
                            _tinkerTapTimer = 0;
                            Bulbs[fIdx].AngularVelocity = ClampVelocity(Bulbs[fIdx].AngularVelocity + 3.2);
                            SpawnElectricSparks(fIdx, 4);
                        }
                        return;
                    }
                    {
                        const double dur = 0.38;
                        double progress = Math.Min(1.0, _repairPhaseElapsed / dur);
                        Elf.Pose = ElfPose.Bonking(1, progress);
                        if (progress >= 0.55 && !_bonk1HitEmitted)
                        {
                            _bonk1HitEmitted = true;
                            cues.Add(SoundCue.WrenchBonk(1));
                            Bulbs[fIdx].AngularVelocity = ClampVelocity(Bulbs[fIdx].AngularVelocity + 6.8);
                            SpawnBonkStars(fIdx, 7);
                        }
                        if (_repairPhaseElapsed >= dur)
                        {
                            _repairPhase = RepairSubPhase.PauseBetweenBonks;
                            _repairPhaseElapsed = 0;
                        }
                    }
                    break;

                case RepairSubPhase.PauseBetweenBonks:
                    Elf.Pose = ElfPose.Tinkering;
                    if (_repairPhaseElapsed >= 0.18)
                    {
                        _repairPhase = RepairSubPhase.Bonk2;
                        _repairPhaseElapsed = 0;
                    }
                    break;

                case RepairSubPhase.Bonk2:
                    {
                        const double dur = 0.40;
                        double progress = Math.Min(1.0, _repairPhaseElapsed / dur);
                        Elf.Pose = ElfPose.Bonking(2, progress);
                        if (progress >= 0.55 && !_bonk2HitEmitted)
                        {
                            _bonk2HitEmitted = true;
                            cues.Add(SoundCue.WrenchBonk(2));
                            Bulbs[fIdx].AngularVelocity = ClampVelocity(Bulbs[fIdx].AngularVelocity - 7.8);
                            SpawnBonkStars(fIdx, 11);
                        }
                        if (_repairPhaseElapsed >= dur)
                        {
                            Bulbs[fIdx].IsFaulty = false;
                            Bulbs[fIdx].IsLit = true;
                            Bulbs[fIdx].PassGlow = 0.85;
                            SpawnPassGlitter(fIdx, 10);
                            _repairQueue.RemoveAll(q => q == fIdx);

                            if (_repairQueue.Any(q => q >= 0 && q < Bulbs.Length && Bulbs[q].IsFaulty))
                            {
                                SelectNextQueuedFault(usePanicPause: false);
                                return;
                            }

                            if (Mode == StrandMode.Demo)
                            {
                                ClearAllFaults();
                                _demoStage = 3;
                                _demoPassStartTime = _modeElapsed;
                                _passOriginIndex = fIdx;
                                Elf.Pose = ElfPose.Celebrating;
                                Elf.HopOffsetY = 0;
                                cues.Add(SoundCue.PassChord);
                                for (int i = 0; i < Bulbs.Length; i++)
                                {
                                    Bulbs[i].IsLit = true;
                                    Bulbs[i].PassGlow = 1.0;
                                    Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + (i % 2 == 0 ? 2.4 : -2.4));
                                }
                                SpawnPassGlitter(fIdx, 18);
                            }
                            else
                            {
                                EnterPassCelebration(fIdx);
                            }
                        }
                    }
                    break;
            }
        }

        private void StepPassCelebration(double dt)
        {
            Elf.Pose = ElfPose.Celebrating;
            Elf.WalkPhase += dt * 9.0;
            double hopCycle = (_modeElapsed % 0.72) / 0.72;
            if (_modeElapsed < 1.44)
                Elf.HopOffsetY = Math.Sin(hopCycle * Math.PI) * 10.0;
            else
                Elf.HopOffsetY = Math.Max(0.0, Elf.HopOffsetY - dt * 45.0);

            _sparkAccumulator += dt;
            if (_sparkAccumulator >= 0.14 && _modeElapsed < 2.1 && Bulbs.Length > 0)
            {
                _sparkAccumulator = 0;
                int randIdx = (int)(NextRand() * Bulbs.Length) % Bulbs.Length;
                SpawnPassGlitter(randIdx, 3);
            }
            for (int i = 0; i < Bulbs.Length; i++)
                Bulbs[i].PassGlow = Math.Max(0.0, Bulbs[i].PassGlow - dt * 0.34);
        }

        private void StepDemoChoreography(double dt, List<SoundCue> cues)
        {
            if (_modeElapsed < 3.5)
            {
                Elf.Pose = ElfPose.Sitting;
                Elf.WalkPhase += dt * 2.8;
                if (_demoStage == 0 && _modeElapsed >= 1.1)
                {
                    _demoStage = 1;
                    cues.AddRange(StrumAll());
                }
                return;
            }

            if (_modeElapsed < 6.5)
            {
                Elf.Pose = ElfPose.Walking;
                Elf.HopOffsetY = 0;
                Elf.X += _patrolDirection * 118.0 * dt;
                Elf.WalkPhase += dt * 8.0;
                double minX = MarginX + 44.0;
                double maxX = Width - MarginX - 44.0;
                if (Elf.X <= minX) { Elf.X = minX; _patrolDirection = 1.0; }
                if (Elf.X >= maxX) { Elf.X = maxX; _patrolDirection = -1.0; }
                Elf.FacingRight = _patrolDirection > 0;
                for (int i = 0; i < Bulbs.Length; i++)
                {
                    if (!Bulbs[i].IsLit && Math.Abs(Bulbs[i].AnchorX - Elf.X) < 28.0)
                    {
                        Bulbs[i].IsLit = true;
                        SpawnPassGlitter(i, 3);
                    }
                }
                return;
            }

            if (_demoStage < 2)
            {
                _demoStage = 2;
                StartFaultOnCentralBulb(latched: false);
            }
            if (_demoStage == 2)
            {
                StepRepairSequence(dt, latched: false, cues);
                return;
            }

            double passTime = Math.Max(0.0, _modeElapsed - _demoPassStartTime);
            Elf.Pose = ElfPose.Celebrating;
            Elf.WalkPhase += dt * 9.0;
            if (passTime < 1.44)
            {
                double hopCycle = (passTime % 0.72) / 0.72;
                Elf.HopOffsetY = Math.Sin(hopCycle * Math.PI) * 10.0;
            }
            else
            {
                Elf.HopOffsetY = Math.Max(0.0, Elf.HopOffsetY - dt * 45.0);
            }

            _sparkAccumulator += dt;
            if (_sparkAccumulator >= 0.16 && passTime < 2.6 && Bulbs.Length > 0)
            {
                _sparkAccumulator = 0;
                int randIdx = (int)(NextRand() * Bulbs.Length) % Bulbs.Length;
                SpawnPassGlitter(randIdx, 3);
            }
            for (int i = 0; i < Bulbs.Length; i++)
                Bulbs[i].PassGlow = Math.Max(0.0, Bulbs[i].PassGlow - dt * 0.30);

            if (passTime >= 3.2 || _modeElapsed >= 15.0)
            {
                Mode = StrandMode.Idle;
                _modeElapsed = 0;
                _demoStage = 0;
                Elf.Pose = ElfPose.Sitting;
                Elf.HopOffsetY = 0;
            }
        }

        private void UpdateBulbAnchorsAndSprings(double dt)
        {
            int count = Bulbs.Length;
            if (count == 0) return;

            Span<double> oldAngles = count <= 32 ? stackalloc double[count] : new double[count];
            for (int i = 0; i < count; i++) oldAngles[i] = Bulbs[i].Angle;

            const double stiffness = 34.0;
            const double damping = 2.6;

            for (int i = 0; i < count; i++)
            {
                Bulbs[i].AnchorY = CordY(Bulbs[i].AnchorX);
                if (Bulbs[i].ChimeCooldown > 0)
                    Bulbs[i].ChimeCooldown = Math.Max(0.0, Bulbs[i].ChimeCooldown - dt);

                double neighborPull = 0.0;
                if (i > 0) neighborPull += (oldAngles[i - 1] - oldAngles[i]) * 2.8;
                if (i + 1 < count) neighborPull += (oldAngles[i + 1] - oldAngles[i]) * 2.8;

                double accel = -stiffness * oldAngles[i] - damping * Bulbs[i].AngularVelocity + neighborPull;
                Bulbs[i].AngularVelocity = ClampVelocity(Bulbs[i].AngularVelocity + accel * dt);
                double nextAngle = oldAngles[i] + Bulbs[i].AngularVelocity * dt;
                if (nextAngle > MaxAngle)
                {
                    Bulbs[i].Angle = MaxAngle;
                    Bulbs[i].AngularVelocity *= -0.35;
                }
                else if (nextAngle < -MaxAngle)
                {
                    Bulbs[i].Angle = -MaxAngle;
                    Bulbs[i].AngularVelocity *= -0.35;
                }
                else
                {
                    Bulbs[i].Angle = nextAngle;
                }
            }
        }

        private void UpdateBulbBrightness(double dt)
        {
            bool isThinkingBeat = Mode == StrandMode.Thinking || (Mode == StrandMode.Demo && _modeElapsed >= 3.5 && _modeElapsed < 6.5);
            double wavePos = (Time * 5.2) % Math.Max(1, Bulbs.Length);

            for (int i = 0; i < Bulbs.Length; i++)
            {
                double targetLit = Bulbs[i].IsLit ? 1.0 : 0.0;
                if (Bulbs[i].LitProgress < targetLit)
                    Bulbs[i].LitProgress = Math.Min(1.0, Bulbs[i].LitProgress + dt * 8.5);
                else if (Bulbs[i].LitProgress > targetLit)
                    Bulbs[i].LitProgress = Math.Max(0.0, Bulbs[i].LitProgress - dt * 7.0);

                if (Bulbs[i].IsFaulty)
                {
                    double flicker = Math.Sin(Time * 41.0) * Math.Sin(Time * 19.0);
                    Bulbs[i].Brightness = flicker > -0.15 ? (0.45 + 0.55 * Math.Abs(flicker)) : 0.08;
                }
                else if (Bulbs[i].PassGlow > 0.01)
                {
                    double dist = Math.Abs((double)(i - _passOriginIndex));
                    double ripple = 0.85 + 0.25 * Math.Sin(Time * 9.0 - dist * 0.65);
                    Bulbs[i].Brightness = Math.Min(1.3, (ripple + Bulbs[i].PassGlow * 0.25) * Math.Max(Bulbs[i].LitProgress, Bulbs[i].PassGlow));
                }
                else if (isThinkingBeat)
                {
                    double d = Math.Abs(i - wavePos);
                    double wrappedD = Math.Min(d, Bulbs.Length - d);
                    double pulse = Math.Exp(-(wrappedD * wrappedD) / 3.2);
                    Bulbs[i].Brightness = (0.52 + 0.65 * pulse) * Bulbs[i].LitProgress;
                }
                else
                {
                    double breath = 0.86 + 0.14 * Math.Sin(Time * 1.9 + i * 0.85);
                    Bulbs[i].Brightness = breath * Bulbs[i].LitProgress;
                }
            }
        }

        private void UpdateSparks(double dt)
        {
            for (int i = Sparks.Count - 1; i >= 0; i--)
            {
                var sp = Sparks[i];
                sp.Life -= dt;
                if (sp.Life <= 0)
                {
                    Sparks.RemoveAt(i);
                    continue;
                }
                double gravity = sp.Kind == SparkKind.PassGlitter ? 26.0 : 190.0;
                sp.Vy += gravity * dt;
                sp.X += sp.Vx * dt;
                sp.Y += sp.Vy * dt;
                Sparks[i] = sp;
            }
            if (Sparks.Count > 120)
                Sparks.RemoveRange(0, Sparks.Count - 120);
        }

        private void SpawnElectricSparks(int index, int count)
        {
            if (index < 0 || index >= Bulbs.Length) return;
            var b = Bulbs[index];
            double cx = b.AnchorX + Math.Sin(b.Angle) * BulbLength;
            double cy = b.AnchorY + Math.Cos(b.Angle) * BulbLength;
            for (int k = 0; k < count; k++)
            {
                double theta = NextRand() * Math.PI * 2.0;
                double speed = 55.0 + NextRand() * 95.0;
                double life = 0.24 + NextRand() * 0.22;
                Sparks.Add(new SparkParticle(cx, cy, Math.Cos(theta) * speed, Math.Sin(theta) * speed - 35.0, life, life, SparkKind.Electric));
            }
        }

        private void SpawnBonkStars(int index, int count)
        {
            if (index < 0 || index >= Bulbs.Length) return;
            var b = Bulbs[index];
            double cx = b.AnchorX + Math.Sin(b.Angle) * (BulbLength * 0.6);
            double cy = b.AnchorY + Math.Cos(b.Angle) * (BulbLength * 0.6);
            for (int k = 0; k < count; k++)
            {
                double theta = -Math.PI * (0.15 + NextRand() * 0.7);
                double speed = 75.0 + NextRand() * 115.0;
                double life = 0.38 + NextRand() * 0.28;
                Sparks.Add(new SparkParticle(cx, cy, Math.Cos(theta) * speed, Math.Sin(theta) * speed, life, life, SparkKind.BonkStar));
            }
        }

        private void SpawnPassGlitter(int index, int count)
        {
            if (index < 0 || index >= Bulbs.Length) return;
            var b = Bulbs[index];
            double cx = b.AnchorX;
            double cy = b.AnchorY + BulbLength;
            for (int k = 0; k < count; k++)
            {
                double vx = (NextRand() - 0.5) * 60.0;
                double vy = -15.0 - NextRand() * 35.0;
                double life = 0.65 + NextRand() * 0.55;
                Sparks.Add(new SparkParticle(cx + (NextRand() - 0.5) * 18.0, cy, vx, vy, life, life, SparkKind.PassGlitter));
            }
        }

        private static double ClampVelocity(double v) => Math.Max(-MaxAngularVelocity, Math.Min(MaxAngularVelocity, v));

        private double NextRand()
        {
            _rngState ^= _rngState >> 12;
            _rngState ^= _rngState << 25;
            _rngState ^= _rngState >> 27;
            ulong outVal = unchecked(_rngState * 2685821657736338717UL);
            return (double)(outVal & 0xFFFF_FFFFUL) / uint.MaxValue;
        }
    }
}
