namespace SkinwalkersCompat
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using Unity.Netcode;
    using UnityEngine;

    public enum VoiceCodecFormat : byte
    {
        LegacyImaAdpcm = 0,
        LosslessDeltaPcm16Deflate = 1,
        MuLaw8Deflate = 2,
        Opus48kFrames = 3
    }

    public readonly struct EncodedVoiceClip
    {
        public readonly VoiceCodecFormat Codec;
        public readonly int SampleRate;
        public readonly int SampleCount;
        public readonly short InitialPredictor;
        public readonly byte InitialStepIndex;
        public readonly byte[] Data;

        public EncodedVoiceClip(
            VoiceCodecFormat codec,
            int sampleRate,
            int sampleCount,
            short initialPredictor,
            byte initialStepIndex,
            byte[] data)
        {
            Codec = codec;
            SampleRate = sampleRate;
            SampleCount = sampleCount;
            InitialPredictor = initialPredictor;
            InitialStepIndex = initialStepIndex;
            Data = data;
        }
    }

    public static class VoiceAudioCodec
    {
        public const int LEGACY_SAMPLE_RATE = 12000;
        public const int DEFAULT_HQ_SAMPLE_RATE = 24000;
        public const int DEFAULT_OPUS_SAMPLE_RATE = OpusNativeCodec.DEFAULT_SAMPLE_RATE;
        public const int DEFAULT_OPUS_BITRATE = OpusNativeCodec.DEFAULT_BITRATE;
        public const int MAX_DURATION_SECONDS = 6;
        private const int MAX_READ_SECONDS = 8;
        private const int MIN_SAMPLE_RATE = 4000;
        private const int MAX_SAMPLE_RATE = 48000;
        public const int MAX_LEGACY_SAMPLES = LEGACY_SAMPLE_RATE * MAX_DURATION_SECONDS;
        public const int MAX_V3_SAMPLES = MAX_SAMPLE_RATE * MAX_DURATION_SECONDS;
        public const int MAX_ADPCM_BYTES = 40960;
        public const int MAX_V3_PAYLOAD_BYTES = 262144;
        public const int MAX_OPUS_PAYLOAD_BYTES = 131072;
        internal const int MAX_DEFLATE_OVERHEAD_BYTES = 4096;
        private const int V3_MAGIC = -0x53573300; // Negative sentinel distinguishes v3 frames from positive v2 SampleRate

        private const float SILENCE_TRIM_THRESHOLD = 0.008f;
        private const float MIN_TRIMMED_SECONDS = 0.25f;
        private const float UPLOAD_MIN_AUDIBLE_PEAK = 0.015f;
        private const float UPLOAD_MAX_SAFE_RMS = 0.22f;
        private const float UPLOAD_SOFT_CLIP_THRESHOLD = 0.85f;
        private const float UPLOAD_SOFT_CLIP_CEILING = 0.96f;
        private const float TRIM_PADDING_SECONDS = 0.10f;
        private const float FADE_OUT_SECONDS = 0.015f;

        private static readonly int[] IndexTable =
        {
            -1, -1, -1, -1, 2, 4, 6, 8,
            -1, -1, -1, -1, 2, 4, 6, 8
        };

        private static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17,
            19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066,
            2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
            5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899,
            15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };

        /// <summary>
        /// Primary v3 encoder: native libopus (48 kHz mono, default 48 kbps VOIP).
        /// Achieves ~5-11x smaller payloads than lossless Delta-PCM with crisp wideband voice quality.
        /// Falls back cleanly (returns false) to v3 lossless Delta-PCM if native opus.dll is unavailable.
        /// </summary>
        public static bool TryEncodeClipOpus(AudioClip clip, int bitrateBps, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!OpusNativeCodec.IsAvailable)
            {
                return false;
            }

            if (!TryExtractTrimmedMono(clip, out float[] mono, out int srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoOpus(mono, srcRate, trimStart, trimmedLen, bitrateBps, out encoded);
        }

        internal static bool TryEncodeSamplesOpus(float[] mono, int srcRate, int bitrateBps, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!OpusNativeCodec.IsAvailable || !TryTrimMonoSamples(mono, srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoOpus(mono, srcRate, trimStart, trimmedLen, bitrateBps, out encoded);
        }

        private static bool TryEncodeTrimmedMonoOpus(
            float[] mono,
            int srcRate,
            int trimStart,
            int trimmedLen,
            int bitrateBps,
            out EncodedVoiceClip encoded)
        {
            encoded = default;
            float[] resampled = ResampleLanczos(mono, trimStart, trimmedLen, srcRate, DEFAULT_OPUS_SAMPLE_RATE, out _);
            if (resampled.Length == 0 || resampled.Length > MAX_V3_SAMPLES)
            {
                return false;
            }

            if (!OpusNativeCodec.TryEncode(resampled, DEFAULT_OPUS_SAMPLE_RATE, bitrateBps, out byte[] opusPayload) ||
                opusPayload == null ||
                opusPayload.Length <= OpusNativeCodec.FRAME_HEADER_BYTES ||
                opusPayload.Length > MAX_OPUS_PAYLOAD_BYTES)
            {
                return false;
            }

            encoded = new EncodedVoiceClip(
                VoiceCodecFormat.Opus48kFrames,
                DEFAULT_OPUS_SAMPLE_RATE,
                resampled.Length,
                0,
                0,
                opusPayload);
            return true;
        }

        /// <summary>
        /// High-quality v3 encoder: Lanczos-3 anti-aliasing resample to 24 kHz (configurable up to 48 kHz)
        /// + bit-exact lossless 16-bit Delta-PCM with byte-plane split and Deflate compression.
        /// Eliminates the 12 kHz muffled cutoff, ADPCM hiss, and double-hop generation loss.
        /// </summary>
        public static bool TryEncodeClipHighQuality(AudioClip clip, int targetSampleRate, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!TryExtractTrimmedMono(clip, out float[] mono, out int srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoHighQuality(mono, srcRate, trimStart, trimmedLen, targetSampleRate, out encoded);
        }

        internal static bool TryEncodeSamplesHighQuality(float[] mono, int srcRate, int targetSampleRate, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!TryTrimMonoSamples(mono, srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoHighQuality(mono, srcRate, trimStart, trimmedLen, targetSampleRate, out encoded);
        }

        private static bool TryEncodeTrimmedMonoHighQuality(
            float[] mono,
            int srcRate,
            int trimStart,
            int trimmedLen,
            int targetSampleRate,
            out EncodedVoiceClip encoded)
        {
            encoded = default;
            int clampedTarget = Mathf.Clamp(targetSampleRate, 16000, MAX_SAMPLE_RATE);

            int dstRate = srcRate > clampedTarget ? clampedTarget : srcRate;
            if (dstRate < MIN_SAMPLE_RATE || dstRate > MAX_SAMPLE_RATE)
            {
                return false;
            }

            // Pass 1: Lossless 16-bit Delta-PCM + Deflate at target wideband sample rate (e.g. 24 kHz)
            if (TryEncodeLosslessAtRate(mono, srcRate, trimStart, trimmedLen, dstRate, out encoded))
            {
                return true;
            }

            // Pass 2: If a very long/noisy clip exceeded 256 KB, retry lossless at 16 kHz wideband
            if (dstRate > 16000 && TryEncodeLosslessAtRate(mono, srcRate, trimStart, trimmedLen, 16000, out encoded))
            {
                return true;
            }

            // Pass 3: Clean 8-bit ITU-T G.711 mu-law + Deflate (zero slope overload, guaranteed to fit)
            int fallbackRate = Math.Min(dstRate, 24000);
            float[] resampled = ResampleLanczos(mono, trimStart, trimmedLen, srcRate, fallbackRate, out _);
            if (resampled.Length == 0)
            {
                return false;
            }

            byte[] mulaw = new byte[resampled.Length];
            for (int i = 0; i < resampled.Length; i++)
            {
                short s = FloatToPcm16(resampled[i]);
                mulaw[i] = LinearToMuLaw(s);
            }

            byte[] compressed = DeflateCompress(mulaw);
            if (compressed.Length <= MAX_V3_PAYLOAD_BYTES)
            {
                encoded = new EncodedVoiceClip(VoiceCodecFormat.MuLaw8Deflate, fallbackRate, resampled.Length, 0, 0, compressed);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Legacy v2 encoder (12 kHz 4-bit IMA ADPCM) kept solely for backward compatibility with v2 clients.
        /// </summary>
        public static bool TryEncodeClipLegacy(AudioClip clip, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!TryExtractTrimmedMono(clip, out float[] mono, out int srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoLegacy(mono, srcRate, trimStart, trimmedLen, out encoded);
        }

        internal static bool TryEncodeSamplesLegacy(float[] mono, int srcRate, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!TryTrimMonoSamples(mono, srcRate, out int trimStart, out int trimmedLen))
            {
                return false;
            }

            return TryEncodeTrimmedMonoLegacy(mono, srcRate, trimStart, trimmedLen, out encoded);
        }

        private static bool TryEncodeTrimmedMonoLegacy(
            float[] mono,
            int srcRate,
            int trimStart,
            int trimmedLen,
            out EncodedVoiceClip encoded)
        {
            encoded = default;
            int dstRate = srcRate > LEGACY_SAMPLE_RATE ? LEGACY_SAMPLE_RATE : srcRate;
            if (dstRate < MIN_SAMPLE_RATE || dstRate > MAX_SAMPLE_RATE)
            {
                return false;
            }

            float[] resampled = ResampleLanczos(mono, trimStart, trimmedLen, srcRate, dstRate, out _);
            int sampleCount = Math.Min(resampled.Length, MAX_LEGACY_SAMPLES);
            if (sampleCount <= 0)
            {
                return false;
            }

            short[] pcm = new short[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                pcm[i] = FloatToPcm16(resampled[i]);
            }

            short initialPredictor = pcm[0];
            byte initialStepIndex = 0;
            int remaining = sampleCount - 1;
            int adpcmLen = (remaining + 1) / 2;
            if (adpcmLen > MAX_ADPCM_BYTES)
            {
                return false;
            }

            byte[] adpcm = new byte[adpcmLen];
            int predictor = initialPredictor;
            int stepIndex = initialStepIndex;

            for (int i = 0; i < remaining; i++)
            {
                int sample = pcm[i + 1];
                int step = StepTable[stepIndex];
                int diff = sample - predictor;
                int nibble = 0;
                if (diff < 0)
                {
                    nibble = 8;
                    diff = -diff;
                }

                int vpdiff = step >> 3;
                if (diff >= step)
                {
                    nibble |= 4;
                    diff -= step;
                    vpdiff += step;
                }
                if (diff >= (step >> 1))
                {
                    nibble |= 2;
                    diff -= (step >> 1);
                    vpdiff += (step >> 1);
                }
                if (diff >= (step >> 2))
                {
                    nibble |= 1;
                    vpdiff += (step >> 2);
                }

                predictor += (nibble & 8) != 0 ? -vpdiff : vpdiff;
                if (predictor > 32767) predictor = 32767;
                else if (predictor < -32768) predictor = -32768;

                stepIndex += IndexTable[nibble];
                if (stepIndex < 0) stepIndex = 0;
                else if (stepIndex > 88) stepIndex = 88;

                int byteIdx = i >> 1;
                if ((i & 1) == 0)
                {
                    adpcm[byteIdx] = (byte)(nibble & 0x0F);
                }
                else
                {
                    adpcm[byteIdx] |= (byte)((nibble & 0x0F) << 4);
                }
            }

            encoded = new EncodedVoiceClip(VoiceCodecFormat.LegacyImaAdpcm, dstRate, sampleCount, initialPredictor, initialStepIndex, adpcm);
            return true;
        }

        private static bool TryEncodeLosslessAtRate(
            float[] mono,
            int srcRate,
            int trimStart,
            int trimmedLen,
            int dstRate,
            out EncodedVoiceClip encoded)
        {
            encoded = default;
            float[] resampled = ResampleLanczos(mono, trimStart, trimmedLen, srcRate, dstRate, out _);
            int sampleCount = resampled.Length;
            if (sampleCount <= 0 || sampleCount > MAX_V3_SAMPLES)
            {
                return false;
            }

            // Byte-plane split of 1st-order delta-encoded 16-bit PCM:
            // High bytes of speech deltas are mostly 0x00/0xFF so Deflate compresses cleanly & losslessly.
            byte[] planes = new byte[sampleCount * 2];
            int prev = 0;
            for (int i = 0; i < sampleCount; i++)
            {
                int cur = FloatToPcm16(resampled[i]);
                short delta = unchecked((short)(cur - prev));
                prev = cur;
                planes[i] = (byte)(delta & 0xFF);
                planes[sampleCount + i] = (byte)((delta >> 8) & 0xFF);
            }

            byte[] compressed = DeflateCompress(planes);
            if (compressed.Length > MAX_V3_PAYLOAD_BYTES)
            {
                return false;
            }

            encoded = new EncodedVoiceClip(
                VoiceCodecFormat.LosslessDeltaPcm16Deflate,
                dstRate,
                sampleCount,
                0,
                0,
                compressed);
            return true;
        }

        private static bool TryExtractTrimmedMono(
            AudioClip clip,
            out float[] mono,
            out int srcRate,
            out int trimStart,
            out int trimmedLen)
        {
            mono = null;
            srcRate = 0;
            trimStart = 0;
            trimmedLen = 0;

            if (clip == null || clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
            {
                return false;
            }

            int channels = clip.channels;
            srcRate = clip.frequency;
            int readFrames = Math.Min(clip.samples, srcRate * MAX_READ_SECONDS);
            if (readFrames <= 0)
            {
                return false;
            }

            float[] raw = new float[readFrames * channels];
            if (!clip.GetData(raw, 0))
            {
                return false;
            }

            if (channels == 1)
            {
                mono = raw;
            }
            else
            {
                mono = new float[readFrames];
                float invChannels = 1f / channels;
                for (int i = 0; i < readFrames; i++)
                {
                    float sum = 0f;
                    int baseIdx = i * channels;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += raw[baseIdx + c];
                    }
                    mono[i] = sum * invChannels;
                }
            }

            return TryTrimMonoSamples(mono, srcRate, out trimStart, out trimmedLen);
        }

        private static bool TryTrimMonoSamples(float[] mono, int srcRate, out int trimStart, out int trimmedLen)
        {
            trimStart = 0;
            trimmedLen = 0;
            if (mono == null || mono.Length == 0 || srcRate < MIN_SAMPLE_RATE || srcRate > 192000)
            {
                return false;
            }

            int firstAudible = -1;
            int lastAudible = -1;
            for (int i = 0; i < mono.Length; i++)
            {
                if (Math.Abs(mono[i]) >= SILENCE_TRIM_THRESHOLD)
                {
                    if (firstAudible < 0) firstAudible = i;
                    lastAudible = i;
                }
            }

            if (firstAudible < 0 || lastAudible <= firstAudible)
            {
                return false;
            }

            int padSamples = (int)Math.Round(srcRate * TRIM_PADDING_SECONDS);
            trimStart = Math.Max(0, firstAudible - padSamples);
            int trimEnd = Math.Min(mono.Length - 1, lastAudible + padSamples);
            trimmedLen = trimEnd - trimStart + 1;

            return trimmedLen >= (int)Math.Round(srcRate * MIN_TRIMMED_SECONDS);
        }

        /// <summary>
        /// Anti-aliased Lanczos-3 windowed-sinc resampler.
        /// Preserves crisp vocal harmonics without boxcar muddiness or high-frequency aliasing.
        /// </summary>
        private static float[] ResampleLanczos(
            float[] mono,
            int trimStart,
            int trimmedLen,
            int srcRate,
            int dstRate,
            out bool wasTruncated)
        {
            int maxOut = dstRate * MAX_DURATION_SECONDS;
            wasTruncated = false;

            float[] resampled;
            if (dstRate == srcRate)
            {
                int outLen = trimmedLen;
                if (outLen > maxOut)
                {
                    outLen = maxOut;
                    wasTruncated = true;
                }

                // Zero-copy fast path when input is already trimmed mono at target sample rate
                // (e.g. 48 kHz in-memory captures already trimmed by VoiceAudioProcessor).
                if (!wasTruncated && trimStart == 0 && outLen == mono.Length)
                {
                    return mono;
                }

                resampled = new float[outLen];
                Array.Copy(mono, trimStart, resampled, 0, outLen);
            }
            else
            {
                double ratio = (double)srcRate / dstRate;
                int fullOutLen = Math.Max(1, (int)Math.Floor(trimmedLen / ratio));
                int outLen = fullOutLen;
                if (outLen > maxOut)
                {
                    outLen = maxOut;
                    wasTruncated = true;
                }

                resampled = new float[outLen];
                const double a = 3.0;
                double scale = ratio > 1.0 ? 1.0 / ratio : 1.0;
                double support = a / scale;
                int lastSrc = trimmedLen - 1;
                // 48 kHz -> 24/16/12 kHz uses the same filter phase for every output sample.
                double[] weights = null;
                int radius = (int)Math.Ceiling(support);
                if (srcRate % dstRate == 0)
                {
                    weights = new double[2 * radius + 1];
                    for (int offset = -radius; offset <= radius; offset++)
                        weights[offset + radius] = LanczosKernel(offset * scale, a);
                }

                for (int i = 0; i < outLen; i++)
                {
                    double center = i * ratio;
                    int left = Math.Max(0, (int)Math.Ceiling(center - support));
                    int right = Math.Min(lastSrc, (int)Math.Floor(center + support));

                    double acc = 0.0;
                    double weightSum = 0.0;
                    for (int k = left; k <= right; k++)
                    {
                        double w = weights == null ? LanczosKernel((k - center) * scale, a)
                                                   : weights[k - (int)center + radius];
                        acc += mono[trimStart + k] * w;
                        weightSum += w;
                    }

                    resampled[i] = weightSum > 1e-9 ? (float)(acc / weightSum) : 0f;
                }
            }

            if (wasTruncated)
            {
                int fadeSamples = Math.Min(resampled.Length, Math.Max(1, Mathf.RoundToInt(dstRate * FADE_OUT_SECONDS)));
                int fadeStart = resampled.Length - fadeSamples;
                for (int i = 0; i < fadeSamples; i++)
                {
                    float gain = 1f - (float)(i + 1) / fadeSamples;
                    resampled[fadeStart + i] *= gain;
                }
            }

            return resampled;
        }

        private static double LanczosKernel(double x, double a)
        {
            double ax = Math.Abs(x);
            if (ax < 1e-8) return 1.0;
            if (ax >= a) return 0.0;
            double pix = Math.PI * x;
            double pixa = pix / a;
            return (Math.Sin(pix) / pix) * (Math.Sin(pixa) / pixa);
        }

        private static short FloatToPcm16(float sample)
        {
            int v = Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * 32767f);
            if (v > 32767) return 32767;
            if (v < -32768) return -32768;
            return (short)v;
        }

        private static byte LinearToMuLaw(short pcm)
        {
            const int bias = 0x84;
            const int clip = 32635;
            int sign = (pcm >> 8) & 0x80;
            int sample = sign != 0 ? -pcm : pcm;
            if (sample > clip) sample = clip;
            sample += bias;

            int exponent = 7;
            for (int expMask = 0x4000; (sample & expMask) == 0 && exponent > 0; exponent--, expMask >>= 1) { }
            int mantissa = (sample >> (exponent + 3)) & 0x0F;
            return (byte)~(sign | (exponent << 4) | mantissa);
        }

        private static short MuLawToLinear(byte uval)
        {
            uval = (byte)~uval;
            int t = ((uval & 0x0F) << 3) + 0x84;
            t <<= ((uval & 0x70) >> 4);
            return (short)((uval & 0x80) != 0 ? (0x84 - t) : (t - 0x84));
        }

        private static byte[] DeflateCompress(byte[] raw)
        {
            using MemoryStream ms = new(raw.Length / 2 + 64);
            using (DeflateStream ds = new(ms, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            {
                ds.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }

        internal static bool IsValidEncodedPayloadBounds(VoiceCodecFormat codec, int sampleRate, int sampleCount, int dataLen)
        {
            if (sampleRate < MIN_SAMPLE_RATE || sampleRate > MAX_SAMPLE_RATE ||
                sampleCount < 1 || sampleCount > MAX_V3_SAMPLES ||
                sampleCount > sampleRate * MAX_DURATION_SECONDS)
            {
                return false;
            }

            switch (codec)
            {
                case VoiceCodecFormat.Opus48kFrames:
                    return OpusNativeCodec.IsValidSampleRate(sampleRate) &&
                           dataLen > OpusNativeCodec.FRAME_HEADER_BYTES &&
                           dataLen <= MAX_OPUS_PAYLOAD_BYTES;

                case VoiceCodecFormat.LosslessDeltaPcm16Deflate:
                {
                    int maxBytes = Math.Min(MAX_V3_PAYLOAD_BYTES, sampleCount * 2 + MAX_DEFLATE_OVERHEAD_BYTES);
                    return dataLen > 0 && dataLen <= maxBytes;
                }

                case VoiceCodecFormat.MuLaw8Deflate:
                {
                    int maxBytes = Math.Min(MAX_V3_PAYLOAD_BYTES, sampleCount + MAX_DEFLATE_OVERHEAD_BYTES);
                    return dataLen > 0 && dataLen <= maxBytes;
                }

                case VoiceCodecFormat.LegacyImaAdpcm:
                {
                    if (sampleCount > MAX_LEGACY_SAMPLES)
                    {
                        return false;
                    }
                    int expectedBytes = (sampleCount - 1 + 1) / 2;
                    return dataLen == expectedBytes && dataLen >= 0 && dataLen <= MAX_ADPCM_BYTES;
                }

                default:
                    return false;
            }
        }

        private static bool TryDeflateDecompress(byte[] compressed, int expectedLength, out byte[] raw)
        {
            raw = null;
            if (compressed == null ||
                compressed.Length == 0 ||
                expectedLength <= 0 ||
                expectedLength > MAX_V3_SAMPLES * 2 ||
                compressed.Length > Math.Min(MAX_V3_PAYLOAD_BYTES, expectedLength + MAX_DEFLATE_OVERHEAD_BYTES))
            {
                return false;
            }

            raw = new byte[expectedLength];
            try
            {
                using MemoryStream input = new(compressed, writable: false);
                using DeflateStream ds = new(input, CompressionMode.Decompress);
                int total = 0;
                while (total < expectedLength)
                {
                    int read = ds.Read(raw, total, expectedLength - total);
                    if (read <= 0) break;
                    total += read;
                }
                return total == expectedLength && ds.ReadByte() == -1;
            }
            catch
            {
                raw = null;
                return false;
            }
        }

        internal static bool TrySanitizeUploadedSamples(float[] samples, int sampleRate, bool limitLoudness, out float[] sanitized)
        {
            sanitized = null;
            if (samples == null ||
                sampleRate < MIN_SAMPLE_RATE ||
                sampleRate > MAX_SAMPLE_RATE ||
                samples.Length > MAX_V3_SAMPLES ||
                samples.Length > sampleRate * MAX_DURATION_SECONDS)
            {
                return false;
            }

            int minSamples = Math.Max(1, (int)Math.Round(sampleRate * MIN_TRIMMED_SECONDS));
            if (samples.Length < minSamples)
            {
                return false;
            }

            float peak = 0f;
            double sumSq = 0.0;
            bool needsClamp = false;
            for (int i = 0; i < samples.Length; i++)
            {
                float s = samples[i];
                if (float.IsNaN(s) || float.IsInfinity(s))
                {
                    s = 0f;
                    needsClamp = true;
                }
                else if (s > 1f || s < -1f)
                {
                    s = s > 1f ? 1f : -1f;
                    needsClamp = true;
                }

                float a = s < 0f ? -s : s;
                if (a > peak) peak = a;
                sumSq += (double)s * s;
            }

            if (peak < UPLOAD_MIN_AUDIBLE_PEAK)
            {
                return false;
            }

            float rms = (float)Math.Sqrt(sumSq / samples.Length);
            bool needsAttenuation = limitLoudness && (rms > UPLOAD_MAX_SAFE_RMS || peak > UPLOAD_SOFT_CLIP_CEILING);
            if (!needsClamp && !needsAttenuation)
            {
                sanitized = samples;
                return true;
            }

            float gain = 1f;
            if (limitLoudness && rms > UPLOAD_MAX_SAFE_RMS && rms > 1e-6f)
            {
                gain = UPLOAD_MAX_SAFE_RMS / rms;
            }

            const float softRange = UPLOAD_SOFT_CLIP_CEILING - UPLOAD_SOFT_CLIP_THRESHOLD;
            float[] output = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                float s = samples[i];
                if (float.IsNaN(s) || float.IsInfinity(s))
                {
                    s = 0f;
                }
                else if (s > 1f)
                {
                    s = 1f;
                }
                else if (s < -1f)
                {
                    s = -1f;
                }

                s *= gain;
                float ax = s < 0f ? -s : s;
                if (limitLoudness && ax > UPLOAD_SOFT_CLIP_THRESHOLD)
                {
                    float over = (ax - UPLOAD_SOFT_CLIP_THRESHOLD) / softRange;
                    float limited = UPLOAD_SOFT_CLIP_THRESHOLD + softRange * (float)Math.Tanh(over);
                    s = s < 0f ? -limited : limited;
                }
                else if (s > UPLOAD_SOFT_CLIP_CEILING)
                {
                    s = UPLOAD_SOFT_CLIP_CEILING;
                }
                else if (s < -UPLOAD_SOFT_CLIP_CEILING)
                {
                    s = -UPLOAD_SOFT_CLIP_CEILING;
                }

                output[i] = s;
            }

            sanitized = output;
            return true;
        }

        internal static bool TryDecodeToSamples(in EncodedVoiceClip encoded, out float[] samples)
        {
            samples = null;

            if (encoded.Data == null ||
                !IsValidEncodedPayloadBounds(encoded.Codec, encoded.SampleRate, encoded.SampleCount, encoded.Data.Length))
            {
                return false;
            }

            switch (encoded.Codec)
            {
                case VoiceCodecFormat.Opus48kFrames:
                {
                    return OpusNativeCodec.TryDecode(encoded.Data, encoded.SampleRate, encoded.SampleCount, out samples);
                }

                case VoiceCodecFormat.LosslessDeltaPcm16Deflate:
                {
                    int expectedPlaneBytes = encoded.SampleCount * 2;
                    if (!TryDeflateDecompress(encoded.Data, expectedPlaneBytes, out byte[] planes))
                    {
                        return false;
                    }

                    samples = new float[encoded.SampleCount];
                    int acc = 0;
                    int count = encoded.SampleCount;
                    for (int i = 0; i < count; i++)
                    {
                        short delta = unchecked((short)(planes[i] | (planes[count + i] << 8)));
                        // Mirror the encoder's signed 16-bit wrap across steep waveform transitions.
                        acc = unchecked((short)(acc + delta));
                        samples[i] = acc / 32768f;
                    }
                    return true;
                }

                case VoiceCodecFormat.MuLaw8Deflate:
                {
                    if (!TryDeflateDecompress(encoded.Data, encoded.SampleCount, out byte[] mulaw))
                    {
                        return false;
                    }

                    samples = new float[encoded.SampleCount];
                    for (int i = 0; i < encoded.SampleCount; i++)
                    {
                        samples[i] = MuLawToLinear(mulaw[i]) / 32768f;
                    }
                    return true;
                }

                case VoiceCodecFormat.LegacyImaAdpcm:
                {
                    if (encoded.SampleCount > MAX_LEGACY_SAMPLES || encoded.InitialStepIndex > 88)
                    {
                        return false;
                    }

                    int remaining = encoded.SampleCount - 1;
                    int expectedBytes = (remaining + 1) / 2;
                    if (encoded.Data.Length != expectedBytes || encoded.Data.Length > MAX_ADPCM_BYTES)
                    {
                        return false;
                    }

                    samples = new float[encoded.SampleCount];
                    int predictor = encoded.InitialPredictor;
                    int stepIndex = encoded.InitialStepIndex;
                    samples[0] = predictor / 32768f;

                    for (int i = 0; i < remaining; i++)
                    {
                        byte packed = encoded.Data[i >> 1];
                        int nibble = (i & 1) == 0 ? (packed & 0x0F) : ((packed >> 4) & 0x0F);
                        int step = StepTable[stepIndex];

                        int vpdiff = step >> 3;
                        if ((nibble & 4) != 0) vpdiff += step;
                        if ((nibble & 2) != 0) vpdiff += (step >> 1);
                        if ((nibble & 1) != 0) vpdiff += (step >> 2);

                        predictor += (nibble & 8) != 0 ? -vpdiff : vpdiff;
                        if (predictor > 32767) predictor = 32767;
                        else if (predictor < -32768) predictor = -32768;

                        stepIndex += IndexTable[nibble];
                        if (stepIndex < 0) stepIndex = 0;
                        else if (stepIndex > 88) stepIndex = 88;

                        samples[i + 1] = predictor / 32768f;
                    }
                    return true;
                }

                default:
                    return false;
            }
        }

        public static bool TryDecodeToAudioClip(in EncodedVoiceClip encoded, string clipName, out AudioClip clip)
        {
            clip = null;

            if (!TryDecodeToSamples(in encoded, out float[] samples) || samples == null)
            {
                return false;
            }

            return TryCreateAudioClipFromSamples(samples, encoded.SampleRate, clipName, out clip);
        }

        internal static bool TryCreateAudioClipFromSamples(float[] samples, int sampleRate, string clipName, out AudioClip clip)
        {
            clip = null;
            if (samples == null || samples.Length == 0 || sampleRate < MIN_SAMPLE_RATE || sampleRate > MAX_SAMPLE_RATE)
            {
                return false;
            }

            clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            if (clip == null)
            {
                return false;
            }

            if (clip.SetData(samples, 0)) return true;
            UnityEngine.Object.Destroy(clip);
            clip = null;
            return false;
        }

        public static void WriteTo(ref FastBufferWriter writer, in EncodedVoiceClip encoded)
        {
            int dataLen = encoded.Data != null ? encoded.Data.Length : 0;

            if (encoded.Codec == VoiceCodecFormat.LegacyImaAdpcm)
            {
                writer.WriteValueSafe(encoded.SampleRate);
                writer.WriteValueSafe(encoded.SampleCount);
                writer.WriteValueSafe(encoded.InitialPredictor);
                writer.WriteValueSafe(encoded.InitialStepIndex);
                writer.WriteValueSafe(dataLen);
                if (dataLen > 0)
                {
                    writer.WriteBytesSafe(encoded.Data, dataLen, 0);
                }
                return;
            }

            // Self-describing v3 frame: negative sentinel magic followed by codec id + header + compressed payload
            writer.WriteValueSafe(V3_MAGIC);
            writer.WriteValueSafe((byte)encoded.Codec);
            writer.WriteValueSafe(encoded.SampleRate);
            writer.WriteValueSafe(encoded.SampleCount);
            writer.WriteValueSafe(dataLen);
            if (dataLen > 0)
            {
                writer.WriteBytesSafe(encoded.Data, dataLen, 0);
            }
        }

        public static bool TryReadFrom(ref FastBufferReader reader, out EncodedVoiceClip encoded)
        {
            encoded = default;
            if (!reader.TryBeginRead(sizeof(int)))
            {
                return false;
            }

            reader.ReadValueSafe(out int firstInt);

            if (firstInt == V3_MAGIC)
            {
                const int v3RestHeader = sizeof(byte) + sizeof(int) + sizeof(int) + sizeof(int);
                if (!reader.TryBeginRead(v3RestHeader))
                {
                    return false;
                }

                reader.ReadValueSafe(out byte codecByte);
                reader.ReadValueSafe(out int sampleRate);
                reader.ReadValueSafe(out int sampleCount);
                reader.ReadValueSafe(out int dataLen);

                VoiceCodecFormat codec = (VoiceCodecFormat)codecByte;
                if ((codec != VoiceCodecFormat.LosslessDeltaPcm16Deflate &&
                     codec != VoiceCodecFormat.MuLaw8Deflate &&
                     codec != VoiceCodecFormat.Opus48kFrames) ||
                    !IsValidEncodedPayloadBounds(codec, sampleRate, sampleCount, dataLen))
                {
                    return false;
                }

                if (!reader.TryBeginRead(dataLen))
                {
                    return false;
                }

                byte[] data = new byte[dataLen];
                reader.ReadBytesSafe(ref data, dataLen, 0);
                encoded = new EncodedVoiceClip(codec, sampleRate, sampleCount, 0, 0, data);
                return true;
            }

            // Legacy v2 wire format
            const int v2RestHeader = sizeof(int) + sizeof(short) + sizeof(byte) + sizeof(int);
            if (!reader.TryBeginRead(v2RestHeader))
            {
                return false;
            }

            int legacyRate = firstInt;
            reader.ReadValueSafe(out int legacyCount);
            reader.ReadValueSafe(out short initialPredictor);
            reader.ReadValueSafe(out byte initialStepIndex);
            reader.ReadValueSafe(out int legacyLen);

            if (legacyRate < MIN_SAMPLE_RATE || legacyRate > MAX_SAMPLE_RATE ||
                legacyCount < 1 || legacyCount > MAX_LEGACY_SAMPLES || legacyCount > legacyRate * MAX_DURATION_SECONDS ||
                initialStepIndex > 88 ||
                legacyLen < 0 || legacyLen > MAX_ADPCM_BYTES)
            {
                return false;
            }

            int expectedBytes = (legacyCount - 1 + 1) / 2;
            if (legacyLen != expectedBytes)
            {
                return false;
            }

            if (legacyLen > 0 && !reader.TryBeginRead(legacyLen))
            {
                return false;
            }

            byte[] legacyData = new byte[legacyLen];
            if (legacyLen > 0)
            {
                reader.ReadBytesSafe(ref legacyData, legacyLen, 0);
            }

            encoded = new EncodedVoiceClip(
                VoiceCodecFormat.LegacyImaAdpcm,
                legacyRate,
                legacyCount,
                initialPredictor,
                initialStepIndex,
                legacyData);
            return true;
        }
    }
}
