namespace SkinwalkersCompat
{
    using System;
    using UnityEngine;

    /// <summary>
    /// Lightweight sample-level voice preprocessing for recorded teammate clips:
    /// 1st-order 85 Hz high-pass (DC/rumble/plosive removal), silence trimming,
    /// active-speech RMS loudness normalization, smooth tanh soft-clipping,
    /// and short edge fades to prevent PlayOneShot clicks.
    /// </summary>
    internal static class VoiceAudioProcessor
    {
        public const float HIGHPASS_CUTOFF_HZ = 85f;
        public const float TRIM_THRESHOLD = 0.010f;
        public const float ACTIVE_SAMPLE_THRESHOLD = 0.015f;
        public const float MIN_AUDIBLE_PEAK = 0.015f;
        public const float MIN_ACTIVE_RMS = 0.004f;
        public const float MIN_ACTIVE_SECONDS = 0.08f;
        public const float TRIM_PADDING_SECONDS = 0.10f;
        public const float DEFAULT_MIN_DURATION_SECONDS = 0.65f;
        public const float DEFAULT_MAX_DURATION_SECONDS = 6f;
        public const float TARGET_ACTIVE_RMS = 0.16f;
        public const float MIN_GAIN = 0.35f;
        public const float MAX_GAIN = 4.5f;
        public const float SOFT_CLIP_THRESHOLD = 0.85f;
        public const float SOFT_CLIP_CEILING = 0.96f;
        public const float FADE_IN_SECONDS = 0.010f;
        public const float FADE_OUT_SECONDS = 0.015f;

        /// <summary>
        /// Pure-C# mono PCM processor (zero Unity runtime calls; safe for offline tests).
        /// </summary>
        public static bool TryProcessRecordedMono(
            float[] input,
            int sampleRate,
            bool normalize,
            out float[] output,
            float minDurationSeconds = DEFAULT_MIN_DURATION_SECONDS,
            float maxDurationSeconds = DEFAULT_MAX_DURATION_SECONDS)
        {
            output = null;

            if (input == null || input.Length == 0 || sampleRate < 4000 || sampleRate > 192000)
            {
                return false;
            }

            int inputLen = input.Length;
            float[] filtered = new float[inputLen];

            // 1st-order high-pass filter (~85 Hz) removes DC offset, desk thumps, and mic rumble.
            double rc = 1.0 / (2.0 * Math.PI * HIGHPASS_CUTOFF_HZ);
            double dt = 1.0 / sampleRate;
            float alpha = (float)(rc / (rc + dt));

            float prevX = SanitizeSample(input[0]);
            float prevY = 0f;
            filtered[0] = 0f;

            int firstAudible = -1;
            int lastAudible = -1;

            for (int i = 1; i < inputLen; i++)
            {
                float x = SanitizeSample(input[i]);
                float y = alpha * (prevY + x - prevX);
                prevX = x;
                prevY = y;
                filtered[i] = y;

                if (Math.Abs(y) >= TRIM_THRESHOLD)
                {
                    if (firstAudible < 0) firstAudible = i;
                    lastAudible = i;
                }
            }

            if (firstAudible < 0 || lastAudible <= firstAudible)
            {
                return false;
            }

            int padSamples = (int)Math.Round(sampleRate * TRIM_PADDING_SECONDS);
            int trimStart = Math.Max(0, firstAudible - padSamples);
            int trimEnd = Math.Min(inputLen - 1, lastAudible + padSamples);
            int trimmedLen = trimEnd - trimStart + 1;

            int maxSamples = Math.Max(1, (int)Math.Round(sampleRate * Math.Max(0.25f, maxDurationSeconds)));
            if (trimmedLen > maxSamples)
            {
                trimmedLen = maxSamples;
            }

            int minSamples = Math.Max(1, (int)Math.Round(sampleRate * Math.Max(0.10f, minDurationSeconds)));
            if (trimmedLen < minSamples)
            {
                return false;
            }

            // Measure active-speech RMS and peak so silent pauses inside a sentence do not distort gain.
            double activeSumSq = 0.0;
            int activeCount = 0;
            float peak = 0f;

            for (int i = 0; i < trimmedLen; i++)
            {
                float a = Math.Abs(filtered[trimStart + i]);
                if (a > peak) peak = a;
                if (a >= ACTIVE_SAMPLE_THRESHOLD)
                {
                    activeSumSq += (double)a * a;
                    activeCount++;
                }
            }

            float requiredActiveSeconds = Math.Max(MIN_ACTIVE_SECONDS, Math.Min(0.22f, minDurationSeconds * 0.35f));
            int minActiveCount = Math.Max(1, (int)Math.Round(sampleRate * requiredActiveSeconds));
            if (peak < MIN_AUDIBLE_PEAK || activeCount < minActiveCount)
            {
                return false;
            }

            float activeRms = (float)Math.Sqrt(activeSumSq / activeCount);
            if (activeRms < MIN_ACTIVE_RMS)
            {
                return false;
            }

            float[] result = new float[trimmedLen];

            if (normalize)
            {
                float gain = TARGET_ACTIVE_RMS / activeRms;
                if (gain < MIN_GAIN) gain = MIN_GAIN;
                else if (gain > MAX_GAIN) gain = MAX_GAIN;

                const float softRange = SOFT_CLIP_CEILING - SOFT_CLIP_THRESHOLD;
                for (int i = 0; i < trimmedLen; i++)
                {
                    float s = filtered[trimStart + i] * gain;
                    float ax = Math.Abs(s);
                    if (ax > SOFT_CLIP_THRESHOLD)
                    {
                        float over = (ax - SOFT_CLIP_THRESHOLD) / softRange;
                        float limited = SOFT_CLIP_THRESHOLD + softRange * (float)Math.Tanh(over);
                        s = s < 0f ? -limited : limited;
                    }
                    result[i] = s;
                }
            }
            else
            {
                for (int i = 0; i < trimmedLen; i++)
                {
                    float s = filtered[trimStart + i];
                    if (s > 1f) s = 1f;
                    else if (s < -1f) s = -1f;
                    result[i] = s;
                }
            }

            // Short linear edge fades eliminate click/pop artifacts on PlayOneShot.
            int fadeIn = Math.Min(trimmedLen / 2, Math.Max(1, (int)Math.Round(sampleRate * FADE_IN_SECONDS)));
            for (int i = 0; i < fadeIn; i++)
            {
                result[i] *= (float)i / fadeIn;
            }

            int fadeOut = Math.Min(trimmedLen / 2, Math.Max(1, (int)Math.Round(sampleRate * FADE_OUT_SECONDS)));
            int fadeOutStart = trimmedLen - fadeOut;
            for (int i = 0; i < fadeOut; i++)
            {
                result[fadeOutStart + i] *= 1f - (float)(i + 1) / fadeOut;
            }

            output = result;
            return true;
        }

        /// <summary>
        /// Unity AudioClip wrapper used by the legacy disk-WAV path when normalization is enabled.
        /// </summary>
        public static bool TryProcessRecordedClip(
            AudioClip clip,
            bool normalize,
            out AudioClip processedClip,
            float minDurationSeconds = DEFAULT_MIN_DURATION_SECONDS)
        {
            processedClip = null;
            if (clip == null || clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
            {
                return false;
            }

            int channels = clip.channels;
            int sampleRate = clip.frequency;
            int readFrames = Math.Min(clip.samples, sampleRate * 8);
            if (readFrames <= 0)
            {
                return false;
            }

            float[] raw = new float[readFrames * channels];
            if (!clip.GetData(raw, 0))
            {
                return false;
            }

            float[] mono;
            if (channels == 1)
            {
                mono = raw;
            }
            else
            {
                mono = new float[readFrames];
                float inv = 1f / channels;
                for (int i = 0; i < readFrames; i++)
                {
                    float sum = 0f;
                    int baseIdx = i * channels;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += raw[baseIdx + c];
                    }
                    mono[i] = sum * inv;
                }
            }

            if (!TryProcessRecordedMono(mono, sampleRate, normalize, out float[] processed, minDurationSeconds))
            {
                return false;
            }

            AudioClip created = AudioClip.Create(
                string.IsNullOrEmpty(clip.name) ? "SkinwalkerRecordedVoice" : clip.name,
                processed.Length,
                1,
                sampleRate,
                false);

            if (created == null)
            {
                return false;
            }

            if (!created.SetData(processed, 0))
            {
                UnityEngine.Object.Destroy(created);
                return false;
            }

            processedClip = created;
            return true;
        }

        private static float SanitizeSample(float s)
        {
            if (float.IsNaN(s) || float.IsInfinity(s))
            {
                return 0f;
            }
            if (s > 1f) return 1f;
            if (s < -1f) return -1f;
            return s;
        }
    }
}
