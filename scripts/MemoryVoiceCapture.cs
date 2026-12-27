namespace SkinwalkersCompat
{
    using Dissonance.Audio.Playback;
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Reflection;
    using System.Threading;

    internal readonly struct CapturedVoicePcm
    {
        public readonly float[] Samples;
        public readonly int SampleRate;
        public readonly int Generation;
        public readonly string SpeakerName;

        public CapturedVoicePcm(float[] samples, int sampleRate, int generation, string speakerName)
        {
            Samples = samples;
            SampleRate = sampleRate;
            Generation = generation;
            SpeakerName = speakerName;
        }
    }

    /// <summary>
    /// Audio-thread-safe in-memory voice capture hooking Dissonance's SamplePlaybackComponent.Filter.
    /// Captures decoded mono teammate speech directly into bounded memory buffers without writing
    /// temporary WAV files to Dissonance_Diagnostics.
    /// </summary>
    internal static class MemoryVoiceCapture
    {
        private const int DEFAULT_SAMPLE_RATE = 48000;
        private const int MAX_ACTIVE_SESSIONS = 16;
        private const int MAX_QUEUED_CLIPS = 24;
        private const float MAX_SEGMENT_SECONDS = 6.5f;
        private const float MIN_SEGMENT_SECONDS = 0.50f;
        private const float MIN_PEAK_THRESHOLD = 0.015f;

        private readonly struct SessionKey : IEquatable<SessionKey>
        {
            public readonly string PlayerName;
            public readonly uint SessionId;

            public SessionKey(string playerName, uint sessionId)
            {
                PlayerName = playerName ?? string.Empty;
                SessionId = sessionId;
            }

            public bool Equals(SessionKey other)
            {
                return SessionId == other.SessionId &&
                       string.Equals(PlayerName, other.PlayerName, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is SessionKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((PlayerName != null ? StringComparer.Ordinal.GetHashCode(PlayerName) : 0) * 397) ^ (int)SessionId;
                }
            }
        }

        private sealed class CaptureBuffer
        {
            public float[] Samples;
            public int Count;
            public int SampleRate;
            public int MaxSamples;
            public float PeakAbs;
            public long LastTouchTicks;

            public CaptureBuffer(int sampleRate)
            {
                SampleRate = sampleRate;
                MaxSamples = Math.Max(sampleRate, (int)(sampleRate * MAX_SEGMENT_SECONDS));
                int initialCapacity = Math.Min(MaxSamples, Math.Max(sampleRate * 2, 16384));
                Samples = new float[initialCapacity];
                Count = 0;
                PeakAbs = 0f;
                LastTouchTicks = Stopwatch.GetTimestamp();
            }

            public void EnsureCapacity(int required)
            {
                int cappedRequired = Math.Min(required, MaxSamples);
                if (cappedRequired <= Samples.Length)
                {
                    return;
                }

                int next = Math.Max(1, Samples.Length);
                while (next < cappedRequired)
                {
                    int doubled = next > MaxSamples / 2 ? MaxSamples : next * 2;
                    if (doubled <= next)
                    {
                        next = MaxSamples;
                        break;
                    }
                    next = doubled;
                }

                float[] grown = new float[next];
                if (Count > 0)
                {
                    Array.Copy(Samples, 0, grown, 0, Math.Min(Count, grown.Length));
                }
                Samples = grown;
            }

            public void ResetForNextSegment(long nowTicks)
            {
                Count = 0;
                PeakAbs = 0f;
                LastTouchTicks = nowTicks;
            }
        }

        private static readonly object CaptureLock = new();
        private static readonly Dictionary<SessionKey, CaptureBuffer> ActiveSessions = new();
        private static readonly Queue<CapturedVoicePcm> CompletedClips = new();
        private static readonly List<SessionKey> StaleKeysScratch = new();

        private static Harmony harmony;
        private static volatile bool isCapturing;
        private static int currentGeneration;

        public static bool IsInstalled => harmony != null;
        public static bool IsCapturing => isCapturing;

        public static bool Install()
        {
            if (harmony != null)
            {
                return true;
            }

            try
            {
                Type audioFileWriterType = typeof(Dissonance.DissonanceComms).Assembly.GetType("Dissonance.Audio.AudioFileWriter", throwOnError: false)
                    ?? AccessTools.TypeByName("Dissonance.Audio.AudioFileWriter");
                if (audioFileWriterType == null)
                {
                    SkinwalkerLogger.LogWarning("MemoryVoiceCapture skipped: Dissonance.Audio.AudioFileWriter type not found.");
                    return false;
                }

                MethodInfo filterMethod = AccessTools.Method(
                    typeof(SamplePlaybackComponent),
                    "Filter",
                    new[]
                    {
                        typeof(SpeechSession),
                        typeof(float[]),
                        typeof(int),
                        typeof(float[]),
                        audioFileWriterType,
                        typeof(float).MakeByRefType()
                    });

                if (filterMethod == null)
                {
                    SkinwalkerLogger.LogWarning("MemoryVoiceCapture skipped: SamplePlaybackComponent.Filter signature not found.");
                    return false;
                }

                Harmony instance = new($"{PluginInfo.PLUGIN_GUID}.MemoryVoiceCapture");
                instance.Patch(
                    filterMethod,
                    postfix: new HarmonyMethod(typeof(MemoryVoiceCapture), nameof(FilterPostfix)));

                harmony = instance;
                SkinwalkerLogger.Log("Installed MemoryVoiceCapture on Dissonance SamplePlaybackComponent.Filter.");
                return true;
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to install MemoryVoiceCapture (falling back to WAV capture): {ex.Message}");
                return false;
            }
        }

        public static void Uninstall()
        {
            isCapturing = false;
            ClearPending(Interlocked.Increment(ref currentGeneration));

            if (harmony == null)
            {
                return;
            }

            try
            {
                harmony.UnpatchSelf();
            }
            catch
            {
                // Ignore shutdown unpatch errors
            }
            finally
            {
                harmony = null;
            }
        }

        public static void SetCapturing(bool enabled)
        {
            isCapturing = enabled;
            if (!enabled)
            {
                lock (CaptureLock)
                {
                    ActiveSessions.Clear();
                }
            }
        }

        public static void ClearPending(int newGeneration)
        {
            Volatile.Write(ref currentGeneration, newGeneration);
            lock (CaptureLock)
            {
                ActiveSessions.Clear();
                CompletedClips.Clear();
            }
        }

        public static bool TryDequeue(out CapturedVoicePcm captured)
        {
            lock (CaptureLock)
            {
                if (CompletedClips.Count > 0)
                {
                    captured = CompletedClips.Dequeue();
                    return true;
                }
            }

            captured = default;
            return false;
        }

        /// <summary>
        /// Flushes any active speech buffers that have gone idle (e.g. speaker disconnected mid-utterance).
        /// Called periodically from the main thread.
        /// </summary>
        public static void DrainStaleSessions(double idleSeconds = 3.0)
        {
            if (idleSeconds <= 0.0)
            {
                return;
            }

            long nowTicks = Stopwatch.GetTimestamp();
            long idleThresholdTicks = (long)(idleSeconds * Stopwatch.Frequency);

            lock (CaptureLock)
            {
                if (ActiveSessions.Count == 0)
                {
                    return;
                }

                StaleKeysScratch.Clear();
                foreach (KeyValuePair<SessionKey, CaptureBuffer> kvp in ActiveSessions)
                {
                    if (nowTicks - kvp.Value.LastTouchTicks >= idleThresholdTicks)
                    {
                        StaleKeysScratch.Add(kvp.Key);
                    }
                }

                int gen = Volatile.Read(ref currentGeneration);
                for (int i = 0; i < StaleKeysScratch.Count; i++)
                {
                    SessionKey key = StaleKeysScratch[i];
                    if (ActiveSessions.TryGetValue(key, out CaptureBuffer buf))
                    {
                        TryEnqueueBufferLocked(key, buf, gen);
                        ActiveSessions.Remove(key);
                    }
                }
            }
        }

        // Runs on Unity's audio thread: ZERO Unity Engine API calls and ZERO logging allowed here.
        private static void FilterPostfix(SpeechSession session, float[] output, int channels, float[] temp, bool __result)
        {
            if (!isCapturing || output == null || temp == null || channels <= 0)
            {
                return;
            }

            int sampleCount = output.Length / channels;
            if (sampleCount <= 0 || sampleCount > temp.Length)
            {
                return;
            }

            int sampleRate = DEFAULT_SAMPLE_RATE;
            var wf = session.OutputWaveFormat;
            if (wf != null && wf.SampleRate >= 8000 && wf.SampleRate <= 192000)
            {
                sampleRate = wf.SampleRate;
            }

            SessionContext ctx = session.Context;
            IngestMonoFrame(ctx.PlayerName, ctx.Id, sampleRate, temp, sampleCount, __result);
        }

        /// <summary>
        /// Direct entry point for offline unit tests (identical path to audio-thread FilterPostfix).
        /// </summary>
        internal static void FeedAudioSamplesForTesting(
            string playerName,
            uint sessionId,
            int sampleRate,
            float[] monoFrame,
            int count,
            bool sessionComplete)
        {
            if (!isCapturing || monoFrame == null || count <= 0 || count > monoFrame.Length)
            {
                return;
            }

            int clampedRate = sampleRate >= 8000 && sampleRate <= 192000 ? sampleRate : DEFAULT_SAMPLE_RATE;
            IngestMonoFrame(playerName, sessionId, clampedRate, monoFrame, count, sessionComplete);
        }

        internal static int ActiveSessionCountForTesting
        {
            get
            {
                lock (CaptureLock)
                {
                    return ActiveSessions.Count;
                }
            }
        }

        private static void IngestMonoFrame(
            string playerName,
            uint sessionId,
            int sampleRate,
            float[] monoFrame,
            int count,
            bool sessionComplete)
        {
            SessionKey key = new(playerName, sessionId);
            long nowTicks = Stopwatch.GetTimestamp();
            int gen = Volatile.Read(ref currentGeneration);

            lock (CaptureLock)
            {
                if (!isCapturing)
                {
                    return;
                }

                if (!ActiveSessions.TryGetValue(key, out CaptureBuffer buffer))
                {
                    if (ActiveSessions.Count >= MAX_ACTIVE_SESSIONS)
                    {
                        EvictOldestSessionLocked(gen);
                    }

                    buffer = new CaptureBuffer(sampleRate);
                    ActiveSessions[key] = buffer;
                }
                else if (buffer.SampleRate != sampleRate)
                {
                    TryEnqueueBufferLocked(key, buffer, gen);
                    buffer = new CaptureBuffer(sampleRate);
                    ActiveSessions[key] = buffer;
                }

                buffer.LastTouchTicks = nowTicks;

                int srcIndex = 0;
                while (srcIndex < count)
                {
                    int room = buffer.MaxSamples - buffer.Count;
                    int take = Math.Min(room, count - srcIndex);
                    if (take > 0)
                    {
                        buffer.EnsureCapacity(buffer.Count + take);
                        float peak = buffer.PeakAbs;
                        for (int i = 0; i < take; i++)
                        {
                            float s = monoFrame[srcIndex + i];
                            buffer.Samples[buffer.Count + i] = s;
                            float a = s < 0f ? -s : s;
                            if (a > peak) peak = a;
                        }

                        buffer.Count += take;
                        buffer.PeakAbs = peak;
                        srcIndex += take;
                    }

                    // Flush a completed segment whenever an open-mic speaker hits MAX_SEGMENT_SECONDS.
                    if (buffer.Count >= buffer.MaxSamples)
                    {
                        TryEnqueueBufferLocked(key, buffer, gen);
                        buffer.ResetForNextSegment(nowTicks);
                    }
                }

                if (sessionComplete)
                {
                    TryEnqueueBufferLocked(key, buffer, gen);
                    ActiveSessions.Remove(key);
                }
            }
        }

        private static void EvictOldestSessionLocked(int gen)
        {
            bool found = false;
            SessionKey oldestKey = default;
            CaptureBuffer oldestBuf = null;
            long oldestTicks = long.MaxValue;

            foreach (KeyValuePair<SessionKey, CaptureBuffer> kvp in ActiveSessions)
            {
                if (kvp.Value.LastTouchTicks < oldestTicks)
                {
                    oldestTicks = kvp.Value.LastTouchTicks;
                    oldestKey = kvp.Key;
                    oldestBuf = kvp.Value;
                    found = true;
                }
            }

            if (found)
            {
                TryEnqueueBufferLocked(oldestKey, oldestBuf, gen);
                ActiveSessions.Remove(oldestKey);
            }
        }

        private static void TryEnqueueBufferLocked(SessionKey key, CaptureBuffer buffer, int generation)
        {
            int minSamples = Math.Max(1, (int)(buffer.SampleRate * MIN_SEGMENT_SECONDS));
            if (buffer.Count < minSamples || buffer.PeakAbs < MIN_PEAK_THRESHOLD)
            {
                return;
            }

            float[] copy = new float[buffer.Count];
            Array.Copy(buffer.Samples, 0, copy, 0, buffer.Count);

            while (CompletedClips.Count >= MAX_QUEUED_CLIPS)
            {
                CompletedClips.Dequeue();
            }

            CompletedClips.Enqueue(new CapturedVoicePcm(copy, buffer.SampleRate, generation, key.PlayerName));
        }
    }
}
