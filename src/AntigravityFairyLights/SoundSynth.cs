using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace AntigravityFairyLights
{
    public static class SoundPCMGenerator
    {
        public const double SampleRate = 44100.0;

        // Cozy C-major pentatonic holiday glass-chime notes (C6..E7)
        private static readonly double[] PentatonicHz =
        {
            1046.50, // C6
            1174.66, // D6
            1318.51, // E6
            1567.98, // G6
            1760.00, // A6
            2093.00, // C7
            2349.32, // D7
            2637.02, // E7
        };

        public static float[] BulbChimeSamples(int index, int total, double intensity)
        {
            int clampedTotal = Math.Max(1, total);
            double norm = (double)Math.Max(0, Math.Min(clampedTotal - 1, index)) / Math.Max(1, clampedTotal - 1);
            int noteIdx = Math.Min(PentatonicHz.Length - 1, (int)Math.Round(norm * (PentatonicHz.Length - 1), MidpointRounding.AwayFromZero));
            double f0 = PentatonicHz[noteIdx];
            double f1 = f0 * 2.756;
            double amp = Math.Min(0.32, Math.Max(0.08, 0.24 * intensity));

            const double duration = 0.36;
            int count = (int)(SampleRate * duration);
            var output = new float[count];
            const double twoPi = 2.0 * Math.PI;

            for (int n = 0; n < count; n++)
            {
                double t = n / SampleRate;
                double attack = Math.Min(1.0, t / 0.003);
                double env1 = Math.Exp(-t * 10.5);
                double env2 = Math.Exp(-t * 22.0);
                double s = attack * amp * (0.78 * Math.Sin(twoPi * f0 * t) * env1 + 0.22 * Math.Sin(twoPi * f1 * t) * env2);
                output[n] = ClampSample(s);
            }
            return output;
        }

        public static float[] FaultSputterSamples()
        {
            const double duration = 0.28;
            int count = (int)(SampleRate * duration);
            var output = new float[count];
            ulong rng = 0xFA01_7B01_2026_0001UL;
            const double twoPi = 2.0 * Math.PI;

            for (int n = 0; n < count; n++)
            {
                double t = n / SampleRate;
                double b1 = (t - 0.045) / 0.028;
                double b2 = (t - 0.165) / 0.042;
                double burst1 = Math.Exp(-(b1 * b1));
                double burst2 = Math.Exp(-(b2 * b2));
                double env = (burst1 + 0.85 * burst2) * Math.Min(1.0, t / 0.002);

                rng ^= rng >> 12;
                rng ^= rng << 25;
                rng ^= rng >> 27;
                double noise = ((double)(rng & 0xFFFFUL) / 32768.0) - 1.0;
                double buzz = Math.Sin(twoPi * 195.0 * t) * 0.55 + Math.Sin(twoPi * 620.0 * t) * 0.25 + noise * 0.55;
                output[n] = ClampSample(0.24 * env * buzz);
            }
            return output;
        }

        public static float[] WrenchBonkSamples(int strike)
        {
            const double duration = 0.22;
            int count = (int)(SampleRate * duration);
            var output = new float[count];
            double baseFreq = strike <= 1 ? 660.0 : 880.0;
            double ringFreq = strike <= 1 ? 1980.0 : 2460.0;
            const double twoPi = 2.0 * Math.PI;

            for (int n = 0; n < count; n++)
            {
                double t = n / SampleRate;
                double attack = Math.Min(1.0, t / 0.0015);
                double thumpFreq = baseFreq * Math.Exp(-t * 9.0) + 180.0;
                double thump = Math.Sin(twoPi * thumpFreq * t) * Math.Exp(-t * 28.0);
                double tink = Math.Sin(twoPi * ringFreq * t) * Math.Exp(-t * 16.0);
                double s = attack * 0.34 * (0.58 * thump + 0.42 * tink);
                output[n] = ClampSample(s);
            }
            return output;
        }

        public static float[] PassChordSamples()
        {
            (double freq, double start)[] notes =
            {
                (523.25, 0.00),
                (659.25, 0.055),
                (783.99, 0.11),
                (987.77, 0.165),
                (1174.66, 0.22),
                (1567.98, 0.28),
            };
            const double duration = 1.15;
            int count = (int)(SampleRate * duration);
            var output = new float[count];
            const double twoPi = 2.0 * Math.PI;

            for (int n = 0; n < count; n++)
            {
                double t = n / SampleRate;
                double mix = 0.0;
                for (int k = 0; k < notes.Length; k++)
                {
                    double lt = t - notes[k].start;
                    if (lt < 0) continue;
                    double attack = Math.Min(1.0, lt / 0.004);
                    double decay = Math.Exp(-lt * 3.8);
                    double overtone = 0.20 * Math.Sin(twoPi * notes[k].freq * 2.0 * lt) * Math.Exp(-lt * 9.0);
                    mix += attack * 0.11 * (Math.Sin(twoPi * notes[k].freq * lt) * decay + overtone);
                }
                output[n] = ClampSample(mix);
            }
            return output;
        }

        private static float ClampSample(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0f;
            return (float)Math.Max(-0.48, Math.Min(0.48, value));
        }
    }

    public sealed class SoundSynth : IDisposable
    {
        public bool IsEnabled { get; set; } = true;
        public bool NeedsEngineRestart { get; private set; }

        private sealed class ActiveVoice
        {
            public readonly float[] Samples;
            public int Position;
            public ActiveVoice(float[] samples) => Samples = samples;
        }

        private readonly object _lock = new object();
        private readonly List<ActiveVoice> _voices = new List<ActiveVoice>(8);
        private Thread? _workerThread;
        private volatile bool _disposed;
        private volatile bool _stopRequested;

        // Cached static cues
        private readonly float[] _sputterCache = SoundPCMGenerator.FaultSputterSamples();
        private readonly float[] _bonk1Cache = SoundPCMGenerator.WrenchBonkSamples(1);
        private readonly float[] _bonk2Cache = SoundPCMGenerator.WrenchBonkSamples(2);
        private readonly float[] _passChordCache = SoundPCMGenerator.PassChordSamples();

        public void HandleConfigurationChange()
        {
            NeedsEngineRestart = true;
        }

        public void Play(SoundCue cue)
        {
            if (!IsEnabled || _disposed) return;

            float[] samples = cue.Kind switch
            {
                SoundCueKind.BulbChime => SoundPCMGenerator.BulbChimeSamples(cue.Index, cue.Total, cue.Intensity),
                SoundCueKind.FaultSputter => _sputterCache,
                SoundCueKind.WrenchBonk => cue.Strike <= 1 ? _bonk1Cache : _bonk2Cache,
                SoundCueKind.PassChord => _passChordCache,
                _ => Array.Empty<float>()
            };
            if (samples.Length == 0) return;

            lock (_lock)
            {
                if (_voices.Count >= 8) _voices.RemoveAt(0);
                _voices.Add(new ActiveVoice(samples));
                if (_workerThread == null || !_workerThread.IsAlive)
                {
                    _stopRequested = false;
                    _workerThread = new Thread(AudioLoop)
                    {
                        IsBackground = true,
                        Name = "FairyLightsAudioMixer",
                        Priority = ThreadPriority.AboveNormal
                    };
                    _workerThread.Start();
                }
            }
        }

        private void AudioLoop()
        {
            const int bufferSamples = 512;
            const int bufferCount = 4;
            const int bytesPerSample = 2;

            var format = new NativeMethods.WAVEFORMATEX
            {
                wFormatTag = NativeMethods.WAVE_FORMAT_PCM,
                nChannels = 1,
                nSamplesPerSec = (uint)SoundPCMGenerator.SampleRate,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = (uint)SoundPCMGenerator.SampleRate * 2,
                cbSize = 0
            };

            IntPtr hWaveOut = IntPtr.Zero;
            int openRes = NativeMethods.waveOutOpen(out hWaveOut, NativeMethods.WAVE_MAPPER, ref format, IntPtr.Zero, IntPtr.Zero, NativeMethods.CALLBACK_NULL);
            if (openRes != 0 || hWaveOut == IntPtr.Zero)
            {
                lock (_lock) _voices.Clear();
                return;
            }

            NeedsEngineRestart = false;
            var buffers = new short[bufferCount][];
            var dataHandles = new GCHandle[bufferCount];
            var hdrPtrs = new IntPtr[bufferCount];
            var inFlight = new bool[bufferCount];
            int hdrSize = Marshal.SizeOf<NativeMethods.WAVEHDR>();

            try
            {
                for (int i = 0; i < bufferCount; i++)
                {
                    buffers[i] = new short[bufferSamples];
                    dataHandles[i] = GCHandle.Alloc(buffers[i], GCHandleType.Pinned);
                    hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                    var hdr = new NativeMethods.WAVEHDR
                    {
                        lpData = dataHandles[i].AddrOfPinnedObject(),
                        dwBufferLength = (uint)(bufferSamples * bytesPerSample),
                        dwFlags = 0
                    };
                    Marshal.StructureToPtr(hdr, hdrPtrs[i], false);
                    NativeMethods.waveOutPrepareHeader(hWaveOut, hdrPtrs[i], hdrSize);
                }

                int idleTicks = 0;
                while (!_disposed && !_stopRequested && !NeedsEngineRestart)
                {
                    bool anySubmitted = false;
                    for (int i = 0; i < bufferCount; i++)
                    {
                        if (inFlight[i])
                        {
                            var hdr = Marshal.PtrToStructure<NativeMethods.WAVEHDR>(hdrPtrs[i]);
                            if ((hdr.dwFlags & NativeMethods.WHDR_DONE) == 0) continue;
                            inFlight[i] = false;
                        }

                        bool hasAudio = MixIntoBuffer(buffers[i]);
                        if (hasAudio)
                        {
                            idleTicks = 0;
                            NativeMethods.waveOutWrite(hWaveOut, hdrPtrs[i], hdrSize);
                            inFlight[i] = true;
                            anySubmitted = true;
                        }
                    }

                    if (!anySubmitted)
                    {
                        bool anyInFlight = false;
                        for (int i = 0; i < bufferCount; i++) if (inFlight[i]) anyInFlight = true;
                        if (!anyInFlight)
                        {
                            idleTicks++;
                            // Close audio device after ~2 seconds of silence to keep idle CPU/RAM near zero
                            if (idleTicks >= 200) break;
                        }
                        Thread.Sleep(10);
                    }
                    else
                    {
                        Thread.Sleep(4);
                    }
                }
            }
            catch
            {
                // Stay silent on audio device errors
            }
            finally
            {
                try { NativeMethods.waveOutReset(hWaveOut); } catch { }
                for (int i = 0; i < bufferCount; i++)
                {
                    if (hdrPtrs[i] != IntPtr.Zero)
                    {
                        try { NativeMethods.waveOutUnprepareHeader(hWaveOut, hdrPtrs[i], hdrSize); } catch { }
                        Marshal.FreeHGlobal(hdrPtrs[i]);
                    }
                    if (dataHandles[i].IsAllocated) dataHandles[i].Free();
                }
                try { NativeMethods.waveOutClose(hWaveOut); } catch { }
            }
        }

        private bool MixIntoBuffer(short[] dst)
        {
            lock (_lock)
            {
                if (_voices.Count == 0) return false;

                for (int n = 0; n < dst.Length; n++)
                {
                    float sum = 0f;
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        var voice = _voices[v];
                        if (voice.Position < voice.Samples.Length)
                        {
                            sum += voice.Samples[voice.Position++];
                        }
                        if (voice.Position >= voice.Samples.Length)
                        {
                            _voices.RemoveAt(v);
                        }
                    }
                    float scaled = Math.Max(-0.95f, Math.Min(0.95f, sum * 0.85f));
                    dst[n] = (short)(scaled * 32767f);
                }
                return true;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _stopRequested = true;
            lock (_lock) _voices.Clear();
        }
    }
}
