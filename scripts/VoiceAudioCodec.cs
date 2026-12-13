namespace SkinwalkersCompat
{
    using System;
    using Unity.Netcode;
    using UnityEngine;

    public readonly struct EncodedVoiceClip
    {
        public readonly int SampleRate;
        public readonly int SampleCount;
        public readonly short InitialPredictor;
        public readonly byte InitialStepIndex;
        public readonly byte[] Data;

        public EncodedVoiceClip(int sampleRate, int sampleCount, short initialPredictor, byte initialStepIndex, byte[] data)
        {
            SampleRate = sampleRate;
            SampleCount = sampleCount;
            InitialPredictor = initialPredictor;
            InitialStepIndex = initialStepIndex;
            Data = data;
        }
    }

    public static class VoiceAudioCodec
    {
        public const int TARGET_SAMPLE_RATE = 12000;
        public const int MAX_DURATION_SECONDS = 6;
        private const int MAX_READ_SECONDS = 8;
        public const int MAX_SAMPLES = TARGET_SAMPLE_RATE * MAX_DURATION_SECONDS;
        public const int MAX_ADPCM_BYTES = 40960;
        private const int MIN_SAMPLE_RATE = 4000;
        private const int MAX_SAMPLE_RATE = 48000;
        private const float SILENCE_TRIM_THRESHOLD = 0.01f;
        private const float MIN_TRIMMED_SECONDS = 0.25f;
        private const float TRIM_PADDING_SECONDS = 0.08f;
        private const float FADE_OUT_SECONDS = 0.01f;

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

        public static bool TryEncodeClip(AudioClip clip, out EncodedVoiceClip encoded)
        {
            encoded = default;

            if (clip == null || clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
            {
                return false;
            }

            int channels = clip.channels;
            int srcRate = clip.frequency;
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

            float[] mono;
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

            int firstAudible = -1;
            int lastAudible = -1;
            for (int i = 0; i < mono.Length; i++)
            {
                if (Mathf.Abs(mono[i]) >= SILENCE_TRIM_THRESHOLD)
                {
                    if (firstAudible < 0)
                    {
                        firstAudible = i;
                    }
                    lastAudible = i;
                }
            }

            if (firstAudible < 0 || lastAudible <= firstAudible)
            {
                return false;
            }

            int padSamples = Mathf.RoundToInt(srcRate * TRIM_PADDING_SECONDS);
            int trimStart = Math.Max(0, firstAudible - padSamples);
            int trimEnd = Math.Min(mono.Length - 1, lastAudible + padSamples);
            int trimmedLen = trimEnd - trimStart + 1;

            if (trimmedLen < Mathf.RoundToInt(srcRate * MIN_TRIMMED_SECONDS))
            {
                return false;
            }

            int dstRate = srcRate > TARGET_SAMPLE_RATE ? TARGET_SAMPLE_RATE : srcRate;
            if (dstRate < MIN_SAMPLE_RATE || dstRate > MAX_SAMPLE_RATE)
            {
                return false;
            }
            float[] resampled;
            bool wasTruncated = false;

            if (dstRate == srcRate)
            {
                int outLen = trimmedLen;
                if (outLen > MAX_SAMPLES)
                {
                    outLen = MAX_SAMPLES;
                    wasTruncated = true;
                }
                resampled = new float[outLen];
                Array.Copy(mono, trimStart, resampled, 0, outLen);
            }
            else
            {
                double ratio = (double)srcRate / dstRate;
                int fullOutLen = Math.Max(1, (int)Math.Floor(trimmedLen / ratio));
                int outLen = fullOutLen;
                if (outLen > MAX_SAMPLES)
                {
                    outLen = MAX_SAMPLES;
                    wasTruncated = true;
                }

                resampled = new float[outLen];
                int halfWin = Math.Max(1, (int)Math.Floor(ratio * 0.5));

                for (int i = 0; i < outLen; i++)
                {
                    double srcPos = i * ratio;
                    int center = (int)srcPos;
                    if (ratio >= 1.5)
                    {
                        int winStart = Math.Max(0, center - halfWin);
                        int winEnd = Math.Min(trimmedLen - 1, center + halfWin);
                        float acc = 0f;
                        int count = 0;
                        for (int k = winStart; k <= winEnd; k++)
                        {
                            acc += mono[trimStart + k];
                            count++;
                        }
                        resampled[i] = count > 0 ? acc / count : 0f;
                    }
                    else
                    {
                        int idx0 = Math.Min(trimmedLen - 1, center);
                        int idx1 = Math.Min(trimmedLen - 1, idx0 + 1);
                        float frac = (float)(srcPos - center);
                        resampled[i] = Mathf.Lerp(mono[trimStart + idx0], mono[trimStart + idx1], frac);
                    }
                }
            }

            if (wasTruncated)
            {
                int fadeSamples = Math.Min(resampled.Length, Mathf.Max(1, Mathf.RoundToInt(dstRate * FADE_OUT_SECONDS)));
                int fadeStart = resampled.Length - fadeSamples;
                for (int i = 0; i < fadeSamples; i++)
                {
                    float gain = 1f - (float)(i + 1) / fadeSamples;
                    resampled[fadeStart + i] *= gain;
                }
            }

            int sampleCount = resampled.Length;
            if (sampleCount <= 0 || sampleCount > MAX_SAMPLES)
            {
                return false;
            }

            short[] pcm = new short[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                int v = Mathf.RoundToInt(Mathf.Clamp(resampled[i], -1f, 1f) * 32767f);
                if (v > 32767) v = 32767;
                else if (v < -32768) v = -32768;
                pcm[i] = (short)v;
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

            encoded = new EncodedVoiceClip(dstRate, sampleCount, initialPredictor, initialStepIndex, adpcm);
            return true;
        }

        public static bool TryDecodeToAudioClip(in EncodedVoiceClip encoded, string clipName, out AudioClip clip)
        {
            clip = null;

            if (encoded.SampleRate < MIN_SAMPLE_RATE || encoded.SampleRate > MAX_SAMPLE_RATE ||
                encoded.SampleCount < 1 || encoded.SampleCount > MAX_SAMPLES ||
                encoded.InitialStepIndex > 88 ||
                encoded.Data == null)
            {
                return false;
            }

            int remaining = encoded.SampleCount - 1;
            int expectedBytes = (remaining + 1) / 2;
            if (encoded.Data.Length != expectedBytes || encoded.Data.Length > MAX_ADPCM_BYTES)
            {
                return false;
            }

            float[] samples = new float[encoded.SampleCount];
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

            clip = AudioClip.Create(clipName, encoded.SampleCount, 1, encoded.SampleRate, false);
            if (clip == null)
            {
                return false;
            }

            clip.SetData(samples, 0);
            return true;
        }

        public static void WriteTo(ref FastBufferWriter writer, in EncodedVoiceClip encoded)
        {
            writer.WriteValueSafe(encoded.SampleRate);
            writer.WriteValueSafe(encoded.SampleCount);
            writer.WriteValueSafe(encoded.InitialPredictor);
            writer.WriteValueSafe(encoded.InitialStepIndex);
            int dataLen = encoded.Data != null ? encoded.Data.Length : 0;
            writer.WriteValueSafe(dataLen);
            if (dataLen > 0)
            {
                writer.WriteBytesSafe(encoded.Data, dataLen, 0);
            }
        }

        public static bool TryReadFrom(ref FastBufferReader reader, out EncodedVoiceClip encoded)
        {
            encoded = default;

            const int headerBytes = sizeof(int) + sizeof(int) + sizeof(short) + sizeof(byte) + sizeof(int);
            if (!reader.TryBeginRead(headerBytes))
            {
                return false;
            }

            reader.ReadValueSafe(out int sampleRate);
            reader.ReadValueSafe(out int sampleCount);
            reader.ReadValueSafe(out short initialPredictor);
            reader.ReadValueSafe(out byte initialStepIndex);
            reader.ReadValueSafe(out int dataLen);

            if (sampleRate < MIN_SAMPLE_RATE || sampleRate > MAX_SAMPLE_RATE ||
                sampleCount < 1 || sampleCount > MAX_SAMPLES ||
                initialStepIndex > 88 ||
                dataLen < 0 || dataLen > MAX_ADPCM_BYTES)
            {
                return false;
            }

            int expectedBytes = (sampleCount - 1 + 1) / 2;
            if (dataLen != expectedBytes)
            {
                return false;
            }

            byte[] data = new byte[dataLen];
            if (dataLen > 0)
            {
                if (!reader.TryBeginRead(dataLen))
                {
                    return false;
                }
                reader.ReadBytesSafe(ref data, dataLen, 0);
            }

            encoded = new EncodedVoiceClip(sampleRate, sampleCount, initialPredictor, initialStepIndex, data);
            return true;
        }
    }
}
