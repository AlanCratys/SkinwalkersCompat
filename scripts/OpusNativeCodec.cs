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
        private const int CTL_RESET_STATE = 4028;
        internal const int FRAME_HEADER_BYTES = 4; // ushort frameSize + ushort frameCount
        internal const int MAX_DECODE_FRAMES = 600; // >= 10 ms frames for full 6 s; blocks 2.5/5 ms P/Invoke CPU amplification

        private static readonly object AvailabilityLock = new();
        private static readonly object EncoderLock = new();
        private static readonly object DecoderLock = new();
        private static bool availabilityChecked;
        private static bool isAvailable;
        private static bool unavailableLogged;
        private static volatile bool useStandardOpusCtl;
        private static bool standardCtlLogged;

        private static IntPtr cachedEncoder = IntPtr.Zero;
        private static int cachedEncoderRate;
        private static int cachedEncoderBitrate;
        private static float[] cachedEncoderFrameBuf;
        private static byte[] cachedEncoderPacketBuf;

        private static IntPtr cachedDecoder = IntPtr.Zero;
        private static int cachedDecoderRate;
        private static float[] cachedDecoderFrameBuf;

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

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl, EntryPoint = "opus_encoder_ctl")]
        private static extern int opus_encoder_ctl_in(IntPtr st, int request, int value);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl, EntryPoint = "opus_encoder_ctl")]
        private static extern int opus_encoder_ctl_void(IntPtr st, int request);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr opus_decoder_create(int samplingRate, int channels, out int error);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern void opus_decoder_destroy(IntPtr decoder);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern int opus_decode_float(IntPtr decoder, IntPtr byteData, int dataLength, IntPtr floatPcm, int frameSize, bool decodeFec);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl)]
        private static extern int dissonance_opus_decoder_ctl_in(IntPtr st, int request, int value);

        [DllImport("opus", CallingConvention = CallingConvention.Cdecl, EntryPoint = "opus_decoder_ctl")]
        private static extern int opus_decoder_ctl_void(IntPtr st, int request);

        private static int EncoderCtlSetInt(IntPtr encoder, int request, int value)
        {
            if (!useStandardOpusCtl)
            {
                try
                {
                    return dissonance_opus_encoder_ctl_in(encoder, request, value);
                }
                catch (EntryPointNotFoundException)
                {
                    SwitchToStandardOpusCtl();
                }
            }

            return opus_encoder_ctl_in(encoder, request, value);
        }

        private static int EncoderCtlReset(IntPtr encoder)
        {
            if (!useStandardOpusCtl)
            {
                try
                {
                    return dissonance_opus_encoder_ctl_in(encoder, CTL_RESET_STATE, 0);
                }
                catch (EntryPointNotFoundException)
                {
                    SwitchToStandardOpusCtl();
                }
            }

            return opus_encoder_ctl_void(encoder, CTL_RESET_STATE);
        }

        private static int DecoderCtlReset(IntPtr decoder)
        {
            if (!useStandardOpusCtl)
            {
                try
                {
                    return dissonance_opus_decoder_ctl_in(decoder, CTL_RESET_STATE, 0);
                }
                catch (EntryPointNotFoundException)
                {
                    SwitchToStandardOpusCtl();
                }
            }

            return opus_decoder_ctl_void(decoder, CTL_RESET_STATE);
        }

        private static void SwitchToStandardOpusCtl()
        {
            useStandardOpusCtl = true;
            if (!standardCtlLogged)
            {
                standardCtlLogged = true;
                SkinwalkerLogger.Log("[Opus] Third-party standard opus.dll detected (e.g. OpusDotNet); switched to standard opus_encoder_ctl / opus_decoder_ctl.");
            }
        }

        public static void ReleaseCachedHandles()
        {
            lock (EncoderLock)
            {
                DestroyCachedEncoderLocked();
            }

            lock (DecoderLock)
            {
                DestroyCachedDecoderLocked();
            }
        }

        private static void DestroyCachedEncoderLocked()
        {
            if (cachedEncoder != IntPtr.Zero)
            {
                try { opus_encoder_destroy(cachedEncoder); } catch { }
                cachedEncoder = IntPtr.Zero;
            }
            cachedEncoderRate = 0;
            cachedEncoderBitrate = 0;
        }

        private static void DestroyCachedDecoderLocked()
        {
            if (cachedDecoder != IntPtr.Zero)
            {
                try { opus_decoder_destroy(cachedDecoder); } catch { }
                cachedDecoder = IntPtr.Zero;
            }
            cachedDecoderRate = 0;
        }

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

            lock (EncoderLock)
            {
                GCHandle framePin = default;
                GCHandle packetPin = default;

                try
                {
                    if (cachedEncoder == IntPtr.Zero || cachedEncoderRate != sampleRate)
                    {
                        DestroyCachedEncoderLocked();
                        cachedEncoder = opus_encoder_create(sampleRate, 1, OPUS_APPLICATION_VOIP, out int err);
                        if (cachedEncoder == IntPtr.Zero || err != 0)
                        {
                            cachedEncoder = IntPtr.Zero;
                            return false;
                        }
                        cachedEncoderRate = sampleRate;
                        cachedEncoderBitrate = -1;
                    }
                    else if (EncoderCtlReset(cachedEncoder) != 0)
                    {
                        DestroyCachedEncoderLocked();
                        cachedEncoder = opus_encoder_create(sampleRate, 1, OPUS_APPLICATION_VOIP, out int err);
                        if (cachedEncoder == IntPtr.Zero || err != 0)
                        {
                            cachedEncoder = IntPtr.Zero;
                            return false;
                        }
                        cachedEncoderRate = sampleRate;
                        cachedEncoderBitrate = -1;
                    }

                    if (cachedEncoderBitrate != clampedBitrate)
                    {
                        int ctlErr = EncoderCtlSetInt(cachedEncoder, CTL_SET_BITRATE, clampedBitrate);
                        if (ctlErr != 0)
                        {
                            return false;
                        }
                        cachedEncoderBitrate = clampedBitrate;
                    }

                    if (cachedEncoderFrameBuf == null || cachedEncoderFrameBuf.Length != frameSize)
                    {
                        cachedEncoderFrameBuf = new float[frameSize];
                    }
                    if (cachedEncoderPacketBuf == null || cachedEncoderPacketBuf.Length != MAX_PACKET_BYTES)
                    {
                        cachedEncoderPacketBuf = new byte[MAX_PACKET_BYTES];
                    }

                    framePin = GCHandle.Alloc(cachedEncoderFrameBuf, GCHandleType.Pinned);
                    packetPin = GCHandle.Alloc(cachedEncoderPacketBuf, GCHandleType.Pinned);
                    IntPtr framePtr = framePin.AddrOfPinnedObject();
                    IntPtr packetPtr = packetPin.AddrOfPinnedObject();

                    using MemoryStream ms = new(FRAME_HEADER_BYTES + frameCount * 128);
                    WriteUInt16LE(ms, (ushort)frameSize);
                    WriteUInt16LE(ms, (ushort)frameCount);

                    for (int f = 0; f < frameCount; f++)
                    {
                        int srcOffset = f * frameSize;
                        int copyLen = Math.Min(frameSize, monoSamples.Length - srcOffset);
                        Array.Copy(monoSamples, srcOffset, cachedEncoderFrameBuf, 0, copyLen);
                        if (copyLen < frameSize)
                        {
                            Array.Clear(cachedEncoderFrameBuf, copyLen, frameSize - copyLen);
                        }

                        int encodedBytes = opus_encode_float(cachedEncoder, framePtr, frameSize, packetPtr, MAX_PACKET_BYTES);
                        if (encodedBytes <= 0 || encodedBytes > MAX_PACKET_BYTES)
                        {
                            DestroyCachedEncoderLocked();
                            return false;
                        }

                        WriteUInt16LE(ms, (ushort)encodedBytes);
                        ms.Write(cachedEncoderPacketBuf, 0, encodedBytes);
                    }

                    payload = ms.ToArray();
                    return payload.Length > FRAME_HEADER_BYTES;
                }
                catch (Exception ex) when (
                    ex is DllNotFoundException ||
                    ex is EntryPointNotFoundException ||
                    ex is BadImageFormatException)
                {
                    DestroyCachedEncoderLocked();
                    MarkUnavailable(ex.Message);
                    return false;
                }
                catch
                {
                    DestroyCachedEncoderLocked();
                    return false;
                }
                finally
                {
                    if (framePin.IsAllocated) framePin.Free();
                    if (packetPin.IsAllocated) packetPin.Free();
                }
            }
        }

        public static bool TryDecode(byte[] payload, int sampleRate, int expectedSampleCount, out float[] monoSamples)
        {
            monoSamples = null;

            if (!IsAvailable ||
                payload == null ||
                payload.Length <= FRAME_HEADER_BYTES ||
                payload.Length > VoiceAudioCodec.MAX_OPUS_PAYLOAD_BYTES ||
                !IsValidSampleRate(sampleRate) ||
                expectedSampleCount < 1 ||
                expectedSampleCount > VoiceAudioCodec.MAX_V3_SAMPLES)
            {
                return false;
            }

            int frameSize = ReadUInt16LE(payload, 0);
            int frameCount = ReadUInt16LE(payload, 2);

            if (!IsValidFrameSize(sampleRate, frameSize) || frameCount < 1 || frameCount > MAX_DECODE_FRAMES)
            {
                return false;
            }

            long totalDecodedCapacity = (long)frameCount * frameSize;
            if (totalDecodedCapacity < expectedSampleCount ||
                totalDecodedCapacity >= (long)expectedSampleCount + frameSize)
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

            lock (DecoderLock)
            {
                float[] output = new float[expectedSampleCount];
                GCHandle payloadPin = default;
                GCHandle framePin = default;

                try
                {
                    if (cachedDecoder == IntPtr.Zero || cachedDecoderRate != sampleRate)
                    {
                        DestroyCachedDecoderLocked();
                        cachedDecoder = opus_decoder_create(sampleRate, 1, out int err);
                        if (cachedDecoder == IntPtr.Zero || err != 0)
                        {
                            cachedDecoder = IntPtr.Zero;
                            return false;
                        }
                        cachedDecoderRate = sampleRate;
                    }
                    else if (DecoderCtlReset(cachedDecoder) != 0)
                    {
                        DestroyCachedDecoderLocked();
                        cachedDecoder = opus_decoder_create(sampleRate, 1, out int err);
                        if (cachedDecoder == IntPtr.Zero || err != 0)
                        {
                            cachedDecoder = IntPtr.Zero;
                            return false;
                        }
                        cachedDecoderRate = sampleRate;
                    }

                    if (cachedDecoderFrameBuf == null || cachedDecoderFrameBuf.Length != frameSize)
                    {
                        cachedDecoderFrameBuf = new float[frameSize];
                    }

                    payloadPin = GCHandle.Alloc(payload, GCHandleType.Pinned);
                    framePin = GCHandle.Alloc(cachedDecoderFrameBuf, GCHandleType.Pinned);
                    IntPtr payloadBase = payloadPin.AddrOfPinnedObject();
                    IntPtr framePtr = framePin.AddrOfPinnedObject();

                    int offset = FRAME_HEADER_BYTES;
                    int outPos = 0;

                    for (int f = 0; f < frameCount; f++)
                    {
                        int pktLen = ReadUInt16LE(payload, offset);
                        offset += 2;

                        IntPtr pktPtr = IntPtr.Add(payloadBase, offset);
                        int decoded = opus_decode_float(cachedDecoder, pktPtr, pktLen, framePtr, frameSize, false);
                        if (decoded != frameSize)
                        {
                            DestroyCachedDecoderLocked();
                            return false;
                        }

                        int copyLen = Math.Min(decoded, expectedSampleCount - outPos);
                        if (copyLen > 0)
                        {
                            for (int i = 0; i < copyLen; i++)
                            {
                                float s = cachedDecoderFrameBuf[i];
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
                                output[outPos + i] = s;
                            }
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
                    DestroyCachedDecoderLocked();
                    MarkUnavailable(ex.Message);
                    return false;
                }
                catch
                {
                    DestroyCachedDecoderLocked();
                    return false;
                }
                finally
                {
                    if (payloadPin.IsAllocated) payloadPin.Free();
                    if (framePin.IsAllocated) framePin.Free();
                }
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
