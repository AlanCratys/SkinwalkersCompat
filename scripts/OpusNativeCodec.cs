namespace SkinwalkersCompat
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Thin P/Invoke wrapper over Lethal Company's bundled native libopus (opus.dll),
    /// matching DissonanceVoip's native exports. Falls back gracefully if opus.dll
    /// is unavailable in the host environment.
    /// </summary>
    internal static class OpusNativeCodec
    {
        public const int DEFAULT_SAMPLE_RATE = 48000;
        public const int DEFAULT_BITRATE = 48000;
        public const int MIN_BITRATE = 16000;
        public const int MAX_BITRATE = 96000;
        public const int MAX_PACKET_BYTES = 1276;

        private const int OPUS_APPLICATION_VOIP = 2048;
        private const int CTL_SET_BITRATE = 4002;
        private const int FRAME_HEADER_BYTES = 4; // ushort frameSize + ushort frameCount

        private static readonly object AvailabilityLock = new();
        private static bool availabilityChecked;
        private static bool isAvailable;
        private static bool unavailableLogged;

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr opus_get_version_string();

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr opus_encoder_create(int samplingRate, int channels, int application, out int error);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern void opus_encoder_destroy(IntPtr encoder);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern int opus_encode_float(IntPtr encoder, IntPtr floatPcm, int frameSize, IntPtr byteEncoded, int maxEncodedLength);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern int dissonance_opus_encoder_ctl_in(IntPtr st, int request, int value);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr opus_decoder_create(int samplingRate, int channels, out int error);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern void opus_decoder_destroy(IntPtr decoder);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern int opus_decode_float(IntPtr decoder, IntPtr byteData, int dataLength, IntPtr floatPcm, int frameSize, bool decodeFec);

        public static bool IsAvailable
        {
            get
            {
                if (availabilityChecked)
                {
                    return isAvailable;
                }

                lock (AvailabilityLock)
                {
                    if (availabilityChecked)
                    {
                        return isAvailable;
                    }

                    try
                    {
                        IntPtr verPtr = opus_get_version_string();
                        isAvailable = verPtr != IntPtr.Zero;
                    }
                    catch (Exception ex) when (
                        ex is DllNotFoundException ||
                        ex is EntryPointNotFoundException ||
                        ex is BadImageFormatException ||
                        ex is TypeLoadException)
                    {
                        isAvailable = false;
                        LogUnavailableOnce(ex.Message);
                    }
                    catch (Exception ex)
                    {
                        isAvailable = false;
                        LogUnavailableOnce(ex.Message);
                    }
                    finally
                    {
                        availabilityChecked = true;
                    }

                    return isAvailable;
                }
            }
        }

        public static bool IsValidSampleRate(int sampleRate)
        {
            return sampleRate == 8000 ||
                   sampleRate == 12000 ||
                   sampleRate == 16000 ||
                   sampleRate == 24000 ||
                   sampleRate == 48000;
        }

        public static bool IsValidFrameSize(int sampleRate, int frameSize)
        {
            if (!IsValidSampleRate(sampleRate) || frameSize <= 0)
            {
                return false;
            }

            // Permitted libopus frame durations: 2.5, 5, 10, 20, 40, 60 ms.
            return frameSize == sampleRate / 400 ||
                   frameSize == sampleRate / 200 ||
                   frameSize == sampleRate / 100 ||
                   frameSize == sampleRate / 50 ||
                   frameSize == (sampleRate * 40) / 1000 ||
                   frameSize == (sampleRate * 60) / 1000;
        }

        public static bool TryEncode(float[] monoSamples, int sampleRate, int bitrateBps, out byte[] payload)
        {
            payload = null;

            if (!IsAvailable || monoSamples == null || monoSamples.Length == 0 || !IsValidSampleRate(sampleRate))
            {
                return false;
            }

            int frameSize = sampleRate / 50; // 20 ms (960 samples @ 48 kHz)
            int frameCount = (monoSamples.Length + frameSize - 1) / frameSize;
            if (frameCount <= 0 || frameCount > ushort.MaxValue)
            {
                return false;
            }

            int clampedBitrate = bitrateBps;
            if (clampedBitrate < MIN_BITRATE) clampedBitrate = MIN_BITRATE;
            else if (clampedBitrate > MAX_BITRATE) clampedBitrate = MAX_BITRATE;

            IntPtr encoder = IntPtr.Zero;
            float[] frameBuf = new float[frameSize];
            byte[] packetBuf = new byte[MAX_PACKET_BYTES];
            GCHandle framePin = default;
            GCHandle packetPin = default;

            try
            {
                encoder = opus_encoder_create(sampleRate, 1, OPUS_APPLICATION_VOIP, out int err);
                if (encoder == IntPtr.Zero || err != 0)
                {
                    return false;
                }

                int ctlErr = dissonance_opus_encoder_ctl_in(encoder, CTL_SET_BITRATE, clampedBitrate);
                if (ctlErr != 0)
                {
                    return false;
                }

                framePin = GCHandle.Alloc(frameBuf, GCHandleType.Pinned);
                packetPin = GCHandle.Alloc(packetBuf, GCHandleType.Pinned);
                IntPtr framePtr = framePin.AddrOfPinnedObject();
                IntPtr packetPtr = packetPin.AddrOfPinnedObject();

                using MemoryStream ms = new(FRAME_HEADER_BYTES + frameCount * 128);
                WriteUInt16LE(ms, (ushort)frameSize);
                WriteUInt16LE(ms, (ushort)frameCount);

                for (int f = 0; f < frameCount; f++)
                {
                    int srcOffset = f * frameSize;
                    int copyLen = Math.Min(frameSize, monoSamples.Length - srcOffset);
                    Array.Copy(monoSamples, srcOffset, frameBuf, 0, copyLen);
                    if (copyLen < frameSize)
                    {
                        Array.Clear(frameBuf, copyLen, frameSize - copyLen);
                    }

                    int encodedBytes = opus_encode_float(encoder, framePtr, frameSize, packetPtr, MAX_PACKET_BYTES);
                    if (encodedBytes <= 0 || encodedBytes > MAX_PACKET_BYTES)
                    {
                        return false;
                    }

                    WriteUInt16LE(ms, (ushort)encodedBytes);
                    ms.Write(packetBuf, 0, encodedBytes);
                }

                payload = ms.ToArray();
                return payload.Length > FRAME_HEADER_BYTES;
            }
            catch (Exception ex) when (
                ex is DllNotFoundException ||
                ex is EntryPointNotFoundException ||
                ex is BadImageFormatException)
            {
                MarkUnavailable(ex.Message);
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (framePin.IsAllocated) framePin.Free();
                if (packetPin.IsAllocated) packetPin.Free();
                if (encoder != IntPtr.Zero) opus_encoder_destroy(encoder);
            }
        }

        public static bool TryDecode(byte[] payload, int sampleRate, int expectedSampleCount, out float[] monoSamples)
        {
            monoSamples = null;

            if (!IsAvailable ||
                payload == null ||
                payload.Length <= FRAME_HEADER_BYTES ||
                !IsValidSampleRate(sampleRate) ||
                expectedSampleCount < 1 ||
                expectedSampleCount > VoiceAudioCodec.MAX_V3_SAMPLES)
            {
                return false;
            }

            int frameSize = ReadUInt16LE(payload, 0);
            int frameCount = ReadUInt16LE(payload, 2);

            if (!IsValidFrameSize(sampleRate, frameSize) || frameCount < 1)
            {
                return false;
            }

            long totalDecodedCapacity = (long)frameCount * frameSize;
            if (totalDecodedCapacity < expectedSampleCount ||
                totalDecodedCapacity > (long)expectedSampleCount + frameSize)
            {
                return false;
            }

            // Pre-validate packet framing before allocating decoder or output buffer.
            int scanOffset = FRAME_HEADER_BYTES;
            for (int f = 0; f < frameCount; f++)
            {
                if (scanOffset + 2 > payload.Length)
                {
                    return false;
                }

                int pktLen = ReadUInt16LE(payload, scanOffset);
                scanOffset += 2;
                if (pktLen < 1 || pktLen > MAX_PACKET_BYTES || scanOffset + pktLen > payload.Length)
                {
                    return false;
                }

                scanOffset += pktLen;
            }

            if (scanOffset != payload.Length)
            {
                return false;
            }

            IntPtr decoder = IntPtr.Zero;
            float[] decodedFrame = new float[frameSize];
            float[] output = new float[expectedSampleCount];
            GCHandle payloadPin = default;
            GCHandle framePin = default;

            try
            {
                decoder = opus_decoder_create(sampleRate, 1, out int err);
                if (decoder == IntPtr.Zero || err != 0)
                {
                    return false;
                }

                payloadPin = GCHandle.Alloc(payload, GCHandleType.Pinned);
                framePin = GCHandle.Alloc(decodedFrame, GCHandleType.Pinned);
                IntPtr payloadBase = payloadPin.AddrOfPinnedObject();
                IntPtr framePtr = framePin.AddrOfPinnedObject();

                int offset = FRAME_HEADER_BYTES;
                int outPos = 0;

                for (int f = 0; f < frameCount; f++)
                {
                    int pktLen = ReadUInt16LE(payload, offset);
                    offset += 2;

                    IntPtr pktPtr = IntPtr.Add(payloadBase, offset);
                    int decoded = opus_decode_float(decoder, pktPtr, pktLen, framePtr, frameSize, false);
                    if (decoded != frameSize)
                    {
                        return false;
                    }

                    int copyLen = Math.Min(decoded, expectedSampleCount - outPos);
                    if (copyLen > 0)
                    {
                        Array.Copy(decodedFrame, 0, output, outPos, copyLen);
                        outPos += copyLen;
                    }

                    offset += pktLen;
                }

                if (outPos != expectedSampleCount)
                {
                    return false;
                }

                monoSamples = output;
                return true;
            }
            catch (Exception ex) when (
                ex is DllNotFoundException ||
                ex is EntryPointNotFoundException ||
                ex is BadImageFormatException)
            {
                MarkUnavailable(ex.Message);
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (payloadPin.IsAllocated) payloadPin.Free();
                if (framePin.IsAllocated) framePin.Free();
                if (decoder != IntPtr.Zero) opus_decoder_destroy(decoder);
            }
        }

        private static void MarkUnavailable(string reason)
        {
            lock (AvailabilityLock)
            {
                availabilityChecked = true;
                isAvailable = false;
                LogUnavailableOnce(reason);
            }
        }

        private static void LogUnavailableOnce(string reason)
        {
            if (unavailableLogged)
            {
                return;
            }

            unavailableLogged = true;
            SkinwalkerLogger.LogWarning($"Native Opus codec unavailable ({reason}); falling back to lossless Delta-PCM.");
        }

        private static void WriteUInt16LE(Stream stream, ushort value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
        }

        private static int ReadUInt16LE(byte[] data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8);
        }
    }
}
