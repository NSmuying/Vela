using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vela
{
    /// <summary>轻量双声道混音器：用 waveOut 直接推 PCM，避免 SoundPlayer 的 stop/pop，允许按压与松开重叠。</summary>
    static class JellyAudio
    {
        const int Rate = 22050;
        const int BufFrames = 220;      // 10ms
        const int BufCount = 8;         // 80ms 缓冲
        const int WHDR_DONE = 0x00000001;
        const int WAVE_MAPPER = 0;

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX
        {
            public short wFormatTag;
            public short nChannels;
            public int nSamplesPerSec;
            public int nAvgBytesPerSec;
            public short nBlockAlign;
            public short wBitsPerSample;
            public short cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR
        {
            public IntPtr lpData;
            public int dwBufferLength;
            public int dwBytesRecorded;
            public IntPtr dwUser;
            public int dwFlags;
            public int dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        static extern int waveOutOpen(out IntPtr hwo, uint uDeviceID, ref WAVEFORMATEX pwfx,
            IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);
        [DllImport("winmm.dll")]
        static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        static extern int waveOutWrite(IntPtr hwo, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        static extern int waveOutReset(IntPtr hwo);
        [DllImport("winmm.dll")]
        static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        static extern int waveOutClose(IntPtr hwo);

        class Voice
        {
            public float[] Samples;
            public float Gain;
            public int Pos;
            public bool Stopping;
            public int StopAt;
        }

        static readonly object Sync = new object();
        static readonly List<Voice> Voices = new List<Voice>();
        static readonly float[] MixBuf = new float[BufFrames];
        static Thread _thread;
        static volatile bool _running;
        static IntPtr _hwo;
        static IntPtr _hdrMem;
        static int _hdrSize;
        static byte[][] _buffers;
        static bool[] _started;
        static GCHandle[] _pins;
        static bool _ok;
        public static bool Ok { get { return _ok; } }
        public static int LastError { get; private set; }

        public static void Init()
        {
            if (_thread != null) return;
            lock (Sync)
            {
                if (_thread != null) return;
                var fmt = new WAVEFORMATEX();
                fmt.wFormatTag = 1;
                fmt.nChannels = 1;
                fmt.nSamplesPerSec = Rate;
                fmt.nAvgBytesPerSec = Rate * 2;
                fmt.nBlockAlign = 2;
                fmt.wBitsPerSample = 16;
                int rc = waveOutOpen(out _hwo, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                LastError = rc;
                if (rc != 0) { _ok = false; return; }
                _hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                _hdrMem = Marshal.AllocHGlobal(_hdrSize * BufCount);
                _buffers = new byte[BufCount][];
                _started = new bool[BufCount];
                _pins = new GCHandle[BufCount];
                for (int i = 0; i < BufCount; i++)
                {
                    _buffers[i] = new byte[BufFrames * 2];
                    _pins[i] = GCHandle.Alloc(_buffers[i], GCHandleType.Pinned);
                    var h = new WAVEHDR();
                    h.lpData = _pins[i].AddrOfPinnedObject();
                    h.dwBufferLength = _buffers[i].Length;
                    IntPtr hp = (IntPtr)((long)_hdrMem + i * _hdrSize);
                    Marshal.StructureToPtr(h, hp, false);
                    rc = waveOutPrepareHeader(_hwo, hp, _hdrSize);
                    if (rc != 0) { LastError = rc; _ok = false; return; }
                }
                _ok = true;
                _running = true;
                _thread = new Thread(Loop);
                _thread.IsBackground = true;
                _thread.Priority = ThreadPriority.AboveNormal;
                _thread.Name = "Vela.JellyAudio";
                _thread.Start();
            }
        }

        public static void Play(float[] samples, float gain)
        {
            if (!_ok || samples == null || samples.Length == 0) return;
            lock (Sync)
            {
                if (Voices.Count >= 12)
                {
                    Voices[0].Stopping = true;
                    Voices[0].StopAt = Environment.TickCount;
                }
                var v = new Voice();
                v.Samples = samples;
                v.Gain = gain;
                Voices.Add(v);
            }
        }

        public static void StopAll()
        {
            lock (Sync)
            {
                for (int i = 0; i < Voices.Count; i++)
                {
                    if (!Voices[i].Stopping)
                    {
                        Voices[i].Stopping = true;
                        Voices[i].StopAt = Environment.TickCount;
                    }
                }
            }
        }

        static void Loop()
        {
            while (_running)
            {
                bool wrote = false;
                for (int i = 0; i < BufCount; i++)
                {
                    IntPtr hp = (IntPtr)((long)_hdrMem + i * _hdrSize);
                    var h = (WAVEHDR)Marshal.PtrToStructure(hp, typeof(WAVEHDR));
                    if (_started[i] && (h.dwFlags & WHDR_DONE) == 0) continue;
                    Mix(_buffers[i]);
                    h.dwFlags &= ~WHDR_DONE;
                    Marshal.StructureToPtr(h, hp, false);
                    if (waveOutWrite(_hwo, hp, _hdrSize) == 0)
                    {
                        _started[i] = true;
                        wrote = true;
                    }
                }
                Thread.Sleep(wrote ? 1 : 3);
            }
        }

        static void Mix(byte[] outBuf)
        {
            Array.Clear(MixBuf, 0, MixBuf.Length);
            lock (Sync)
            {
                for (int vi = Voices.Count - 1; vi >= 0; vi--)
                {
                    var v = Voices[vi];
                    float stopGain = 1f;
                    if (v.Stopping)
                    {
                        int age = Environment.TickCount - v.StopAt;
                        stopGain = 1f - age / 6f;
                        if (stopGain <= 0f) { Voices.RemoveAt(vi); continue; }
                    }
                    int n = Math.Min(BufFrames, v.Samples.Length - v.Pos);
                    for (int i = 0; i < n; i++)
                    {
                        int idx = v.Pos + i;
                        float fadeIn = idx / (Rate * 0.003f);
                        if (fadeIn > 1f) fadeIn = 1f;
                        MixBuf[i] += v.Samples[idx] * v.Gain * stopGain * fadeIn;
                    }
                    v.Pos += n;
                    if (v.Pos >= v.Samples.Length) Voices.RemoveAt(vi);
                }
            }
            for (int i = 0; i < BufFrames; i++)
            {
                float s = MixBuf[i];
                if (s > 1f) s = 1f;
                else if (s < -1f) s = -1f;
                short v = (short)(s * 32767f);
                outBuf[i * 2] = (byte)(v & 0xFF);
                outBuf[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
            }
        }

        public static void Shutdown()
        {
            if (_thread == null) return;
            _running = false;
            try { waveOutReset(_hwo); } catch { }
            try { _thread.Join(500); } catch { }
            for (int i = 0; i < BufCount; i++)
            {
                if (_pins != null && _pins[i].IsAllocated) _pins[i].Free();
            }
            if (_hdrMem != IntPtr.Zero) Marshal.FreeHGlobal(_hdrMem);
            try { waveOutClose(_hwo); } catch { }
            _thread = null;
            _ok = false;
        }
    }
}
