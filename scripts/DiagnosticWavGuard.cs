namespace SkinwalkersCompat
{
    using HarmonyLib;
    using System;
    using System.IO;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Threading;

    /// <summary>
    /// Caps Dissonance's diagnostic WAV writer per speech session so a teammate with a stuck/open mic
    /// cannot grow a single WAV to 100+ MB or spam Win32 IO errors (e.g. error 1450) on the audio thread.
    /// Closing the diagnostic AudioFileWriter does not interrupt Dissonance voice playback.
    /// </summary>
    internal static class DiagnosticWavGuard
    {
        // ~12.5 seconds of 48 kHz mono float32 PCM; safely below SkinwalkerModPersistent.MAX_VALID_WAV_BYTES (2.6 MB)
        // so capped sessions still produce a valid, immediately cacheable voice clip.
        private const long MAX_DIAGNOSTIC_WAV_BYTES = 2_400_000L;
        private const long ERROR_LOG_COOLDOWN_TICKS = TimeSpan.TicksPerSecond * 30;

        private sealed class WriterState
        {
            public long BytesWritten;
            public int Closed;
        }

        private static readonly ConditionalWeakTable<object, WriterState> States = new();
        private static Harmony harmony;
        private static long lastErrorLogTicks;

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }

            try
            {
                Type writerType = typeof(Dissonance.DissonanceComms).Assembly.GetType("Dissonance.Audio.AudioFileWriter", throwOnError: false)
                    ?? AccessTools.TypeByName("Dissonance.Audio.AudioFileWriter");
                if (writerType == null)
                {
                    SkinwalkerLogger.LogWarning("DiagnosticWavGuard skipped: Dissonance.Audio.AudioFileWriter not found.");
                    return;
                }

                MethodInfo writeSamples = AccessTools.Method(writerType, "WriteSamples", new[] { typeof(ArraySegment<float>) });
                if (writeSamples == null)
                {
                    SkinwalkerLogger.LogWarning("DiagnosticWavGuard skipped: AudioFileWriter.WriteSamples not found.");
                    return;
                }

                harmony = new Harmony($"{PluginInfo.PLUGIN_GUID}.DiagnosticWavGuard");
                harmony.Patch(
                    writeSamples,
                    prefix: new HarmonyMethod(typeof(DiagnosticWavGuard), nameof(WriteSamplesPrefix)),
                    finalizer: new HarmonyMethod(typeof(DiagnosticWavGuard), nameof(WriteSamplesFinalizer)));

                SkinwalkerLogger.Log($"Installed DiagnosticWavGuard (cap={MAX_DIAGNOSTIC_WAV_BYTES / 1000} KB per session).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to install DiagnosticWavGuard: {ex.Message}");
            }
        }

        public static void Uninstall()
        {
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

        private static bool WriteSamplesPrefix(object __instance, ArraySegment<float> samples)
        {
            if (__instance == null)
            {
                return true;
            }

            WriterState state = States.GetOrCreateValue(__instance);
            if (Volatile.Read(ref state.Closed) != 0)
            {
                return false;
            }

            long addedBytes = (long)Math.Max(0, samples.Count) * sizeof(float);
            long newTotal = Interlocked.Add(ref state.BytesWritten, addedBytes);
            if (newTotal > MAX_DIAGNOSTIC_WAV_BYTES)
            {
                CloseWriterSafely(__instance, state);
                return false;
            }

            return true;
        }

        private static Exception WriteSamplesFinalizer(object __instance, Exception __exception)
        {
            if (__exception is IOException ioEx)
            {
                if (__instance != null)
                {
                    CloseWriterSafely(__instance, States.GetOrCreateValue(__instance));
                }

                long now = DateTime.UtcNow.Ticks;
                long prev = Volatile.Read(ref lastErrorLogTicks);
                if (now - prev >= ERROR_LOG_COOLDOWN_TICKS &&
                    Interlocked.CompareExchange(ref lastErrorLogTicks, now, prev) == prev)
                {
                    SkinwalkerLogger.LogWarning($"Dissonance diagnostic WAV write I/O error suppressed ({ioEx.Message}); closed active recording handle safely.");
                }

                return null;
            }

            return __exception;
        }

        private static void CloseWriterSafely(object writer, WriterState state)
        {
            if (Interlocked.Exchange(ref state.Closed, 1) != 0)
            {
                return;
            }

            try
            {
                (writer as IDisposable)?.Dispose();
            }
            catch
            {
                // Ignore close failures under OS I/O resource exhaustion
            }
        }
    }
}
