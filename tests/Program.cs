using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using Mono.Cecil;
using SkinwalkersCompat;

internal static class Program
{
    private static int passed;
    private static int failed;

    private static int Main()
    {
        Run("VoiceClipPool: anti-monopoly & host upload non-starvation at capacity", TestVoiceClipPoolAntiMonopoly);
        Run("VoiceClipPool: balanced sampling avoids immediate repeat & equalizes speakers", TestVoiceClipPoolBalancedSampling);
        Run("VoiceClipPool: Masked preferred speaker hit & graceful fallback", TestVoiceClipPoolMaskedMatching);
        Run("VoiceClipPool: flat uniform mode & TrimTo & Clear", TestVoiceClipPoolFlatAndTrim);
        Run("VoiceAudioProcessor: filters short coughs/clicks at 0.65s, keeps at 0.35s", TestVoiceAudioProcessorDurationFilter);
        Run("VoiceAudioProcessor: DC/85Hz highpass, RMS normalization, soft-clip ceiling & fades", TestVoiceAudioProcessorNormalization);
        Run("VoiceAudioProcessor: rejects silence and sanitizes NaN/Inf", TestVoiceAudioProcessorSilenceAndNaN);
        Run("VoiceAudioCodec: Lossless Delta-PCM16+Deflate, MuLaw8, and Legacy ADPCM roundtrips", TestVoiceAudioCodecNonOpusRoundtrips);
        Run("OpusNativeCodec: real opus.dll handle reuse (CTL_RESET_STATE) across bitrates & no state bleed", TestOpusHandleReuseRoundtrip);
        Run("OpusNativeCodec & VoiceAudioCodec: malformed payload rejection", TestMalformedPayloadRejection);
        Run("MemoryVoiceCapture: segmenting, min duration, silence filter, generation isolation & eviction", TestMemoryVoiceCapture);
        Run("Protocol v4/v3/v2/v1 compat: HQ partition keeps v3 on Opus, opt-out & upload speaker tag gating", TestProtocolBackwardCompat);
        Run("Network upload rate limit: per-client fairness without starving other peers", TestPerClientUploadRateLimit);
        Run("SkinwalkerBehaviour: dynamic broadcast range math & legacy 100m mode", TestDynamicBroadcastRange);
        Run("MaskedPresentation: 20 Hz RMS amplitude envelope precomputation", TestEnvelopePrecomputation);
        Run("SkinwalkerConfig: LethalPerformance-safe migration (never sets SaveOnConfigSet=false) & legacy key preservation", TestLethalPerformanceSafeConfigMigration);
        Run("MirageCompatGuard: Mirage.General.cfg parser yields visuals/nameplates & detects voice overlap", TestMirageCompatGuardParser);
        Run("LobbyCompatBridge: reflection registration (ClientOptional / None) against emitted API surface", TestLobbyCompatBridge);
        Run("Cross-mod reflection contracts: HostRandomSize & RealisticMasked symbols intact", TestCrossModReflectionContracts);

        Console.WriteLine();
        Console.WriteLine($"SkinwalkersCompat.Smoke summary: {passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine($"[FAIL] {name}: {ex}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    private static float[] GenerateSineSpeech(int sampleRate, float durationSec, float freqHz, float amplitude, float leadingSilenceSec = 0f, float trailingSilenceSec = 0f)
    {
        int lead = (int)Math.Round(sampleRate * leadingSilenceSec);
        int active = (int)Math.Round(sampleRate * durationSec);
        int trail = (int)Math.Round(sampleRate * trailingSilenceSec);
        float[] samples = new float[lead + active + trail];
        for (int i = 0; i < active; i++)
        {
            double t = (double)i / sampleRate;
            // Envelope-modulated multi-harmonic wave approximates voiced speech formants.
            double mod = 0.75 + 0.25 * Math.Sin(2.0 * Math.PI * 5.0 * t);
            double wave = 0.65 * Math.Sin(2.0 * Math.PI * freqHz * t) +
                          0.25 * Math.Sin(2.0 * Math.PI * (freqHz * 2.0) * t) +
                          0.10 * Math.Sin(2.0 * Math.PI * (freqHz * 3.0) * t);
            samples[lead + i] = (float)(amplitude * mod * wave);
        }
        return samples;
    }

    private static void TestVoiceClipPoolAntiMonopoly()
    {
        var pool = new VoiceClipPool<string>(200);
        int evictedCount = 0;

        // Simulate 2026-12-25 real playtest: Speaker A talks 645 times, Speaker B talks 22 times,
        // and Host ("p:0") uploads 15 times AFTER the pool has already reached capacity 200.
        for (int i = 0; i < 200; i++)
        {
            Assert(pool.Add($"A_{i}", "p:1", out string evicted), "Add A failed");
            Assert(evicted == null, "Unexpected eviction before capacity");
        }
        Assert(pool.TotalCount == 200, $"Expected 200, got {pool.TotalCount}");

        for (int i = 0; i < 22; i++)
        {
            pool.Add($"B_{i}", "p:2", out string evicted);
            Assert(evicted != null && evicted.StartsWith("A_"), $"Expected eviction from talkative A, got {evicted}");
            evictedCount++;
        }

        // Now Host uploads 15 clips while pool is full at 200: EVERY Host clip must enter, evicting A!
        for (int i = 0; i < 15; i++)
        {
            pool.Add($"HOST_{i}", "p:0", out string evicted);
            Assert(evicted != null && evicted.StartsWith("A_"), $"Expected Host upload to evict A, got {evicted}");
            evictedCount++;
        }

        // Speaker A continues talking 445 more times: A must evict itself, NEVER B or Host!
        for (int i = 200; i < 645; i++)
        {
            pool.Add($"A_{i}", "p:1", out string evicted);
            Assert(evicted != null && evicted.StartsWith("A_"), $"Talkative A must only evict A, got {evicted}");
        }

        Assert(pool.TotalCount == 200, $"TotalCount should stay capped at 200, got {pool.TotalCount}");
        Assert(pool.GetSpeakerClipCount("p:0") == 15, $"Host clips starved! Expected 15, got {pool.GetSpeakerClipCount("p:0")}");
        Assert(pool.GetSpeakerClipCount("p:2") == 22, $"Quiet B clips evicted! Expected 22, got {pool.GetSpeakerClipCount("p:2")}");
        Assert(pool.GetSpeakerClipCount("p:1") == 163, $"Expected A=163, got {pool.GetSpeakerClipCount("p:1")}");
        Assert(evictedCount == 37, $"Unexpected evictedCount={evictedCount}");
    }

    private static void TestVoiceClipPoolBalancedSampling()
    {
        var pool = new VoiceClipPool<string>(200);
        for (int i = 0; i < 120; i++) pool.Add($"A_{i}", "p:1", out _);
        for (int i = 0; i < 40; i++) pool.Add($"B_{i}", "p:2", out _);
        for (int i = 0; i < 40; i++) pool.Add($"C_{i}", "p:3", out _);

        var rng = new Random(12345);
        var counts = new Dictionary<string, int>();
        string prevSpeaker = null;
        for (int draw = 0; draw < 90; draw++)
        {
            Assert(pool.TryTake(null, balancedBySpeaker: true, max => rng.Next(max), out string clip, out string spk), "Draw failed");
            Assert(clip != null && spk != null, "Null draw result");
            if (prevSpeaker != null && pool.SpeakerBucketCount >= 2)
            {
                Assert(spk != prevSpeaker, $"Consecutive repeat of speaker {spk} at draw {draw}");
            }
            prevSpeaker = spk;
            counts[spk] = counts.TryGetValue(spk, out int c) ? c + 1 : 1;
        }

        // Despite A having 3x more clips than B or C, balanced sampling must equalize all 3 buckets (~30 each).
        Assert(counts["p:1"] >= 20 && counts["p:1"] <= 40, $"A count skewed: {counts["p:1"]}");
        Assert(counts["p:2"] >= 20 && counts["p:2"] <= 40, $"B count skewed: {counts["p:2"]}");
        Assert(counts["p:3"] >= 20 && counts["p:3"] <= 40, $"C count skewed: {counts["p:3"]}");
    }

    private static void TestVoiceClipPoolMaskedMatching()
    {
        var pool = new VoiceClipPool<string>(200);
        for (int i = 0; i < 50; i++) pool.Add($"A_{i}", "p:1", out _);
        pool.Add("HOST_0", "p:0", out _);
        pool.Add("HOST_1", "p:0", out _);

        var rng = new Random(7);
        Assert(pool.TryTake("p:0", true, max => rng.Next(max), out string c1, out string s1), "Masked match #1 failed");
        Assert(s1 == "p:0" && c1.StartsWith("HOST_"), $"Expected HOST clip, got {c1} ({s1})");

        Assert(pool.TryTake("p:0", true, max => rng.Next(max), out string c2, out string s2), "Masked match #2 failed");
        Assert(s2 == "p:0" && c2.StartsWith("HOST_"), $"Expected HOST clip #2, got {c2} ({s2})");

        // Now p:0 is empty -> must gracefully fall back to p:1!
        Assert(pool.TryTake("p:0", true, max => rng.Next(max), out string c3, out string s3), "Masked fallback failed");
        Assert(s3 == "p:1" && c3.StartsWith("A_"), $"Expected fallback to p:1, got {c3} ({s3})");
    }

    private static void TestVoiceClipPoolFlatAndTrim()
    {
        var pool = new VoiceClipPool<string>(100);
        for (int i = 0; i < 30; i++) pool.Add($"A_{i}", "p:1", out _);
        for (int i = 0; i < 10; i++) pool.Add($"B_{i}", "p:2", out _);

        var trimmed = new List<string>();
        pool.TrimTo(20, trimmed.Add);
        Assert(pool.TotalCount == 20 && trimmed.Count == 20, "TrimTo count mismatch");
        Assert(pool.GetSpeakerClipCount("p:1") == 10 && pool.GetSpeakerClipCount("p:2") == 10, "TrimTo should equalize largest bucket first");

        var rng = new Random(99);
        Assert(pool.TryTake(null, balancedBySpeaker: false, max => rng.Next(max), out string flatClip, out _), "Flat draw failed");
        Assert(flatClip != null && pool.TotalCount == 19, "Flat draw did not decrement");

        int cleared = 0;
        pool.Clear(_ => cleared++);
        Assert(cleared == 19 && pool.TotalCount == 0 && pool.SpeakerBucketCount == 0, "Clear failed");
    }

    private static void TestVoiceAudioProcessorDurationFilter()
    {
        // 0.46s cough/click: rejected at new default 0.65s, accepted if user lowers setting to 0.35s.
        float[] shortClick = GenerateSineSpeech(48000, 0.36f, 300f, 0.3f, leadingSilenceSec: 0.05f, trailingSilenceSec: 0.05f);
        bool acceptedAtDefault = VoiceAudioProcessor.TryProcessRecordedMono(shortClick, 48000, true, out _);
        Assert(!acceptedAtDefault, "0.46s short clip should be rejected at default 0.65s threshold");

        bool acceptedAtLegacy = VoiceAudioProcessor.TryProcessRecordedMono(shortClick, 48000, true, out float[] legacyOut, minDurationSeconds: 0.35f);
        Assert(acceptedAtLegacy && legacyOut != null && legacyOut.Length >= (int)(48000 * 0.35f), "Short clip should pass when configured to 0.35s");

        float[] realSentence = GenerateSineSpeech(48000, 1.2f, 220f, 0.18f, leadingSilenceSec: 0.3f, trailingSilenceSec: 0.3f);
        bool acceptedSentence = VoiceAudioProcessor.TryProcessRecordedMono(realSentence, 48000, true, out float[] sentOut);
        Assert(acceptedSentence && sentOut != null && sentOut.Length >= 48000 && sentOut.Length <= 48000 * 2, "1.2s sentence should pass cleanly");
    }

    private static void TestVoiceAudioProcessorNormalization()
    {
        // Quiet signal + DC offset + occasional loud spike
        float[] raw = GenerateSineSpeech(48000, 1.5f, 240f, 0.04f);
        float rawAcRms = ComputeRms(raw);
        for (int i = 0; i < raw.Length; i++) raw[i] += 0.25f; // DC bias
        raw[10000] = 0.99f;

        Assert(VoiceAudioProcessor.TryProcessRecordedMono(raw, 48000, true, out float[] norm), "Normalization failed");
        Assert(norm != null && norm.Length > 48000, "Unexpected normalized length");

        float maxAbs = 0f;
        double sum = 0.0;
        double sumSq = 0.0;
        for (int i = 0; i < norm.Length; i++)
        {
            float s = norm[i];
            Assert(!float.IsNaN(s) && !float.IsInfinity(s), "NaN/Inf in output");
            float a = Math.Abs(s);
            if (a > maxAbs) maxAbs = a;
            sum += s;
            sumSq += (double)s * s;
        }

        double meanDc = Math.Abs(sum / norm.Length);
        double rms = Math.Sqrt(sumSq / norm.Length);
        Assert(meanDc < 0.015, $"85 Hz high-pass failed to remove DC offset (mean={meanDc:F4})");
        Assert(maxAbs <= VoiceAudioProcessor.SOFT_CLIP_CEILING + 0.001f, $"Soft clip exceeded ceiling: {maxAbs}");
        Assert(rms >= rawAcRms * 3.0 && rms <= 0.25, $"Unexpected normalized RMS: {rms:F4} (rawAcRms={rawAcRms:F4})");
        Assert(Math.Abs(norm[0]) < 1e-6f && Math.Abs(norm[norm.Length - 1]) < 1e-6f, "Edge fades must reach zero");
    }

    private static void TestVoiceAudioProcessorSilenceAndNaN()
    {
        float[] silence = new float[48000 * 2];
        Assert(!VoiceAudioProcessor.TryProcessRecordedMono(silence, 48000, true, out _), "Pure silence must be rejected");

        float[] bad = GenerateSineSpeech(48000, 1.0f, 220f, 0.2f);
        bad[500] = float.NaN;
        bad[501] = float.PositiveInfinity;
        bad[502] = float.NegativeInfinity;
        Assert(VoiceAudioProcessor.TryProcessRecordedMono(bad, 48000, true, out float[] clean), "NaN/Inf sanitization failed");
        for (int i = 0; i < clean.Length; i++)
        {
            Assert(!float.IsNaN(clean[i]) && !float.IsInfinity(clean[i]), "Unsanitized sample leaked");
        }
    }

    private static void TestVoiceAudioCodecNonOpusRoundtrips()
    {
        float[] src = GenerateSineSpeech(48000, 1.1f, 260f, 0.35f);

        // Lossless Delta-PCM16 + Deflate @ 24 kHz
        Assert(VoiceAudioCodec.TryEncodeSamplesHighQuality(src, 48000, 24000, out EncodedVoiceClip hq), "HQ encode failed");
        Assert(hq.Codec == VoiceCodecFormat.LosslessDeltaPcm16Deflate && hq.SampleRate == 24000, $"Unexpected HQ format: {hq.Codec} @ {hq.SampleRate}");
        Assert(VoiceAudioCodec.TryDecodeToSamples(in hq, out float[] hqDecoded), "HQ decode failed");
        Assert(hqDecoded.Length == hq.SampleCount && ComputeRms(hqDecoded) > 0.1f, "HQ decoded signal invalid");

        // Legacy v2 IMA ADPCM @ 12 kHz
        Assert(VoiceAudioCodec.TryEncodeSamplesLegacy(src, 48000, out EncodedVoiceClip legacy), "Legacy encode failed");
        Assert(legacy.Codec == VoiceCodecFormat.LegacyImaAdpcm && legacy.SampleRate == 12000, "Unexpected legacy format");
        Assert(VoiceAudioCodec.TryDecodeToSamples(in legacy, out float[] legacyDecoded), "Legacy decode failed");
        Assert(legacyDecoded.Length == legacy.SampleCount && ComputeRms(legacyDecoded) > 0.1f, "Legacy decoded signal invalid");
    }

    private static void TestOpusHandleReuseRoundtrip()
    {
        Assert(OpusNativeCodec.IsAvailable, "Real native opus.dll must be loadable in Smoke test output directory");

        int[] bitrates = { 24000, 48000, 64000, 48000, 32000 };
        float[] durations = { 0.8f, 1.5f, 2.5f, 0.9f, 5.8f };
        for (int round = 0; round < bitrates.Length; round++)
        {
            float amp = round == 3 ? 0.08f : 0.40f; // Loud clip followed by quiet clip checks CTL_RESET_STATE (no bleed!)
            float[] src = GenerateSineSpeech(48000, durations[round], 220f + round * 40f, amp);
            Assert(VoiceAudioCodec.TryEncodeSamplesOpus(src, 48000, bitrates[round], out EncodedVoiceClip enc), $"Opus encode failed round {round}");
            Assert(enc.Codec == VoiceCodecFormat.Opus48kFrames && enc.SampleRate == 48000, "Unexpected Opus codec metadata");
            Assert(enc.Data.Length < src.Length * 2 / 4, $"Opus compression ratio too low on round {round}: {enc.Data.Length} bytes");

            Assert(VoiceAudioCodec.TryDecodeToSamples(in enc, out float[] dec), $"Opus decode failed round {round}");
            Assert(dec.Length == enc.SampleCount, "Opus decoded length mismatch");

            float srcRms = ComputeRms(src);
            float decRms = ComputeRms(dec);
            Assert(Math.Abs(decRms - srcRms) < Math.Max(0.06f, srcRms * 0.35f),
                $"Opus round {round} energy mismatch (srcRms={srcRms:F3}, decRms={decRms:F3})");
        }

        // Release and re-encode once more to verify clean re-initialization after ReleaseCachedHandles().
        OpusNativeCodec.ReleaseCachedHandles();
        float[] afterRelease = GenerateSineSpeech(48000, 1.0f, 300f, 0.25f);
        Assert(VoiceAudioCodec.TryEncodeSamplesOpus(afterRelease, 48000, 48000, out EncodedVoiceClip enc2), "Re-encode after ReleaseCachedHandles failed");
        Assert(VoiceAudioCodec.TryDecodeToSamples(in enc2, out float[] dec2) && ComputeRms(dec2) > 0.05f, "Re-decode after ReleaseCachedHandles failed");
        OpusNativeCodec.ReleaseCachedHandles();
    }

    private static void TestMalformedPayloadRejection()
    {
        // Truncated header
        var bad1 = new EncodedVoiceClip(VoiceCodecFormat.Opus48kFrames, 48000, 48000, 0, 0, new byte[] { 1, 2 });
        Assert(!VoiceAudioCodec.TryDecodeToSamples(in bad1, out _), "Truncated Opus header should fail");

        // Bogus frameCount/pktLen exceeding buffer
        var bad2 = new EncodedVoiceClip(VoiceCodecFormat.Opus48kFrames, 48000, 960, 0, 0, new byte[] { 0xC0, 0x03, 0x01, 0x00, 0xFF, 0x04, 0x00 });
        Assert(!VoiceAudioCodec.TryDecodeToSamples(in bad2, out _), "Oversized Opus packet length should fail");

        // Oversized sampleCount (> 6s)
        var bad3 = new EncodedVoiceClip(VoiceCodecFormat.LosslessDeltaPcm16Deflate, 48000, 48000 * 7, 0, 0, new byte[] { 1, 2, 3, 4 });
        Assert(!VoiceAudioCodec.TryDecodeToSamples(in bad3, out _), "SampleCount > 6s should fail");

        // Invalid ADPCM stepIndex (> 88)
        var bad4 = new EncodedVoiceClip(VoiceCodecFormat.LegacyImaAdpcm, 12000, 100, 0, 99, new byte[50]);
        Assert(!VoiceAudioCodec.TryDecodeToSamples(in bad4, out _), "Invalid ADPCM stepIndex should fail");
    }

    private static void TestMemoryVoiceCapture()
    {
        MemoryVoiceCapture.ClearPending(10);
        MemoryVoiceCapture.SetCapturing(true);
        try
        {
            // Short <0.5s utterance should be dropped
            float[] shortChunk = GenerateSineSpeech(48000, 0.25f, 250f, 0.3f);
            MemoryVoiceCapture.FeedAudioSamplesForTesting("spk-short", 1, 48000, shortChunk, shortChunk.Length, sessionComplete: true);
            Assert(!MemoryVoiceCapture.TryDequeue(out _), "Short <0.5s capture should be ignored");

            // Normal 1.0s utterance should enqueue with speaker name & generation
            float[] normal = GenerateSineSpeech(48000, 1.0f, 260f, 0.3f);
            MemoryVoiceCapture.FeedAudioSamplesForTesting("spk-alice", 2, 48000, normal, normal.Length, sessionComplete: true);
            Assert(MemoryVoiceCapture.TryDequeue(out CapturedVoicePcm cap), "Expected normal capture");
            Assert(cap.SpeakerName == "spk-alice" && cap.Generation == 10 && cap.Samples.Length == 48000, "Captured metadata mismatch");

            // Open mic > 6.5s auto-segments without sessionComplete
            float[] openMic = GenerateSineSpeech(48000, 7.0f, 220f, 0.25f);
            MemoryVoiceCapture.FeedAudioSamplesForTesting("spk-openmic", 3, 48000, openMic, openMic.Length, sessionComplete: false);
            Assert(MemoryVoiceCapture.TryDequeue(out CapturedVoicePcm seg1), "Open mic >6.5s should auto-segment");
            Assert(seg1.SpeakerName == "spk-openmic" && seg1.Samples.Length == (int)(48000 * 6.5f), "Auto-segment length mismatch");
            Assert(MemoryVoiceCapture.ActiveSessionCountForTesting == 1, "Remainder should stay active");

            // ClearPending increments generation and empties active sessions
            MemoryVoiceCapture.ClearPending(11);
            Assert(MemoryVoiceCapture.ActiveSessionCountForTesting == 0 && !MemoryVoiceCapture.TryDequeue(out _), "ClearPending failed");
        }
        finally
        {
            MemoryVoiceCapture.SetCapturing(false);
        }
    }

    private static void TestProtocolBackwardCompat()
    {
        var protocols = new Dictionary<ulong, byte>();
        Assert(SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 1, 0, 4, out bool opt1) && !opt1, "v4 reg failed");
        Assert(SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 2, 0, 3, out bool opt2) && !opt2, "v3 reg failed");
        Assert(SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 3, 0, 2, out bool opt3) && !opt3, "v2 reg failed");
        Assert(!SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 4, 0, 1, out bool opt4) && !opt4, "v1 should not register for audio sync");
        Assert(!SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 2, 0, 0, out bool optOut) && optOut, "opt-out failed");
        Assert(!protocols.ContainsKey(2), "Opted-out client should be removed");

        // Re-add v3 client and verify HQ partitioning keeps BOTH v3 AND v4 on Opus HQ, while v2 gets Legacy!
        SkinwalkerNetworkManager.HandleClientProtocolRegistration(protocols, 2, 0, 3, out _);
        var targets = new List<ulong> { 1, 2, 3 };
        var hq = new List<ulong>();
        var legacy = new List<ulong>();
        SkinwalkerNetworkManager.PartitionTargetsByProtocol(targets, protocols, hq, legacy);
        Assert(hq.Count == 2 && hq.Contains(1) && hq.Contains(2), "Both v4 and v3 clients MUST stay on HQ Opus!");
        Assert(legacy.Count == 1 && legacy.Contains(3), "v2 client must route to Legacy ADPCM");

        // Upload speaker tag gating: ONLY sent to v4+ hosts with known speakerClientId!
        Assert(SkinwalkerNetworkManager.ShouldAttachUploadSpeakerTag(4, 0UL), "v4 host with Host speaker should attach tag");
        Assert(!SkinwalkerNetworkManager.ShouldAttachUploadSpeakerTag(3, 0UL), "v3 host must NOT receive trailing v4 tag bytes");
        Assert(!SkinwalkerNetworkManager.ShouldAttachUploadSpeakerTag(2, 0UL), "v2 host must NOT receive trailing v4 tag bytes");
        Assert(!SkinwalkerNetworkManager.ShouldAttachUploadSpeakerTag(4, ulong.MaxValue), "Unknown speaker should omit tag");
    }

    private static void TestPerClientUploadRateLimit()
    {
        var map = new Dictionary<ulong, float>();
        float globalNext = 0f;

        // Client 7 uploads at t=10s -> accepted
        Assert(SkinwalkerNetworkManager.CanAcceptClientUpload(map, 7, 10f, globalNext, 7f, 1.5f, out globalNext), "Client 7 initial upload should pass");
        // Client 7 spams at t=12s -> blocked by per-client 7s cooldown
        Assert(!SkinwalkerNetworkManager.CanAcceptClientUpload(map, 7, 12f, globalNext, 7f, 1.5f, out _), "Client 7 spam at t=12 should be blocked");
        // Client 11 uploads at t=11s -> blocked briefly by 1.5s burst guard
        Assert(!SkinwalkerNetworkManager.CanAcceptClientUpload(map, 11, 11f, globalNext, 7f, 1.5f, out _), "Burst guard at +1.0s should hold");
        // Client 11 uploads at t=12s (+2s) -> ACCEPTED even though Client 7 is still on cooldown!
        Assert(SkinwalkerNetworkManager.CanAcceptClientUpload(map, 11, 12f, globalNext, 7f, 1.5f, out globalNext), "Client 11 must not be starved by Client 7");
        // Client 7 retries at t=17.5s -> ACCEPTED
        Assert(SkinwalkerNetworkManager.CanAcceptClientUpload(map, 7, 17.5f, globalNext, 7f, 1.5f, out globalNext), "Client 7 should succeed after 7s cooldown");
    }

    private static void TestDynamicBroadcastRange()
    {
        Assert(Math.Abs(SkinwalkerBehaviour.ComputeEffectiveMaxDistance(20f, dynamicEnabled: false) - 100f) < 0.01f, "Legacy mode must stay 100m");
        Assert(Math.Abs(SkinwalkerBehaviour.ComputeEffectiveMaxDistance(20f, dynamicEnabled: true) - 35f) < 0.01f, "20m + 15m should be 35m");
        Assert(Math.Abs(SkinwalkerBehaviour.ComputeEffectiveMaxDistance(5f, dynamicEnabled: true) - 25f) < 0.01f, "Floor should clamp to 25m");
        Assert(Math.Abs(SkinwalkerBehaviour.ComputeEffectiveMaxDistance(120f, dynamicEnabled: true) - 100f) < 0.01f, "Ceiling should clamp to 100m");
        Assert(Math.Abs(SkinwalkerBehaviour.ComputeEffectiveMaxDistance(0f, dynamicEnabled: true) - 60f) < 0.01f, "Zero maxDistance should fallback to 45+15=60m");
    }

    private static void TestEnvelopePrecomputation()
    {
        // 2.0s @ 48 kHz: first 1.0s silent, second 1.0s loud
        float[] pcm = new float[48000 * 2];
        for (int i = 48000; i < pcm.Length; i++)
        {
            pcm[i] = 0.6f * (float)Math.Sin(2.0 * Math.PI * 300.0 * i / 48000.0);
        }

        float[] env = MaskedPresentation.BuildAmplitudeEnvelope(pcm, 1, 48000);
        Assert(env != null && env.Length == 40, $"Expected 40 bins @ 20 Hz, got {env?.Length}");
        for (int i = 0; i < 20; i++) Assert(env[i] < 0.001f, $"First half bin {i} should be silent");
        for (int i = 20; i < 40; i++) Assert(env[i] > 0.35f, $"Second half bin {i} should be loud (got {env[i]:F3})");
    }

    private static void TestLethalPerformanceSafeConfigMigration()
    {
        // 1) IL-level proof across the entire compiled assembly: NO method calls ConfigFile::set_SaveOnConfigSet,
        // guaranteeing LethalPerformance's AddIgnoreIfSetToFalse never blacklists our ConfigFile.
        string dllPath = typeof(SkinwalkerConfig).Assembly.Location;
        using (AssemblyDefinition asmDef = AssemblyDefinition.ReadAssembly(dllPath))
        {
            foreach (TypeDefinition t in asmDef.MainModule.Types)
            {
                foreach (MethodDefinition m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    foreach (var ins in m.Body.Instructions)
                    {
                        if (ins.Operand is MethodReference mr &&
                            mr.Name == "set_SaveOnConfigSet" &&
                            mr.DeclaringType.Name == "ConfigFile")
                        {
                            throw new Exception($"REGRESSION: {t.FullName}::{m.Name} calls ConfigFile::set_SaveOnConfigSet, which causes LethalPerformance to blacklist this ConfigFile!");
                        }
                    }
                }
            }
        }

        // 2) Real BepInEx ConfigFile migration test with SaveOnConfigSet = false (exact LethalPerformance startup state).
        string tempCfg = Path.Combine(Path.GetTempPath(), $"sw_smoke_{Guid.NewGuid():N}.cfg");
        try
        {
            File.WriteAllText(tempCfg,
                "[Masked Mimicry]\n" +
                "Enable Realistic Masked = true\n" +
                "Masked Mimic Player Cosmetics = false\n" +
                "Masked Match Player Suit = true\n" +
                "Show Player Name Above Masked = false\n" +
                "[Monster Voices]\n" +
                "Manticoil = true\n" +
                "[Voice Settings]\n" +
                "Voice Line Frequency = 1.5\n");

            var cfg = new ConfigFile(tempCfg, saveOnInit: false);
            cfg.SaveOnConfigSet = false;

            SkinwalkerConfig.InitConfig(cfg);

            Assert(SkinwalkerConfig.EnableRealisticMasked.Value == true, "Failed to preserve Enable Realistic Masked");
            Assert(SkinwalkerConfig.ShowMaskedPlayerNames.Value == false, "Failed to migrate legacy Show Player Name Above Masked = false");
            Assert(SkinwalkerConfig.MaskedMimicPlayerCosmetics.Value == false, "Failed to migrate legacy Masked Mimic Player Cosmetics = false");
            Assert(SkinwalkerConfig.VoiceLineFrequency.Value == 1.5f, "Failed to preserve Voice Line Frequency");
            Assert(SkinwalkerConfig.EnemyEntries[typeof(DoublewingAI)].configEntry.Value == true, "Failed to preserve user Manticoil = true");
            Assert(SkinwalkerConfig.EnemyEntries.Count == 32, $"Expected 32 vanilla enemies, got {SkinwalkerConfig.EnemyEntries.Count}");
            Assert(SkinwalkerConfig.BalancedSpeakerSampling.Value == true, "BalancedSpeakerSampling default should be true");
            Assert(Math.Abs(SkinwalkerConfig.MinVoiceClipDuration.Value - 0.65f) < 0.001f, "MinVoiceClipDuration default should be 0.65");
            Assert(SkinwalkerConfig.DynamicVoiceBroadcastRange.Value == true, "DynamicVoiceBroadcastRange default should be true");
            Assert(SkinwalkerConfig.MatchMimickedPlayerVoice.Value == true, "MatchMimickedPlayerVoice default should be true");

            string savedText = File.ReadAllText(tempCfg);
            Assert(!savedText.Contains("Show Player Name Above Masked"), "Legacy key Show Player Name Above Masked still on disk");
            Assert(!savedText.Contains("Masked Mimic Player Cosmetics"), "Legacy key Masked Mimic Player Cosmetics still on disk");
            Assert(!savedText.Contains("Masked Match Player Suit"), "Legacy key Masked Match Player Suit still on disk");
            Assert(savedText.Contains("Name Simulation - 名字模拟 = false"), "Migrated Name Simulation key missing or wrong value on disk");
            Assert(savedText.Contains("Appearance Simulation - 外观模拟 = false"), "Migrated Appearance Simulation key missing or wrong value on disk");
            Assert(savedText.Contains("Verbose Voice Logging = false"), "Verbose Voice Logging missing on disk");
            Assert(savedText.Contains("Balanced Speaker Sampling = true"), "Balanced Speaker Sampling missing on disk");
            Assert(savedText.Contains("Match Mimicked Player Voice = true"), "Match Mimicked Player Voice missing on disk");
        }
        finally
        {
            try { if (File.Exists(tempCfg)) File.Delete(tempCfg); } catch { }
        }
    }

    private static void TestMirageCompatGuardParser()
    {
        string activeCfg =
            "[Imitate voice]\n" +
            "Mimic chance (masked enemies) = 100\n" +
            "Mimic chance (non-masked enemies) = 80\n" +
            "[Masked enemy]\n" +
            "Copy masked visuals = true\n" +
            "[Player]\n" +
            "Enable player name tags = true\n";
        MirageCompatGuard.ParseMirageGeneralConfig(activeCfg, out bool vis1, out bool name1, out bool voice1);
        Assert(vis1 && name1 && voice1, "Active Mirage config should report visuals=true, name=true, voice=true");

        string voiceOffCfg =
            "[Imitate voice]\n" +
            "Mimic chance (masked enemies) = 0\n" +
            "Mimic chance (non-masked enemies) = 0\n" +
            "[Masked enemy]\n" +
            "Copy masked visuals = false\n" +
            "[Player]\n" +
            "Enable player name tags = false\n";
        MirageCompatGuard.ParseMirageGeneralConfig(voiceOffCfg, out bool vis2, out bool name2, out bool voice2);
        Assert(!vis2 && !name2 && !voice2, "Disabled Mirage config should report visuals=false, name=false, voice=false");
    }

    private static void TestLobbyCompatBridge()
    {
        // Build an in-memory assembly matching BMX.LobbyCompatibility 1.5.1's exact type & method signature.
        var asmName = new AssemblyName("MockLobbyCompatibility");
        var ab = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            asmName, System.Reflection.Emit.AssemblyBuilderAccess.Run);
        var mb = ab.DefineDynamicModule("MockLobbyCompatibility");

        var levelEnum = mb.DefineEnum("LobbyCompatibility.Enums.CompatibilityLevel", System.Reflection.TypeAttributes.Public, typeof(int));
        levelEnum.DefineLiteral("ClientOnly", 0);
        levelEnum.DefineLiteral("ServerOnly", 1);
        levelEnum.DefineLiteral("Everyone", 2);
        levelEnum.DefineLiteral("ClientOptional", 3);
        levelEnum.DefineLiteral("Variable", 4);
        Type levelType = levelEnum.CreateType();

        var strictEnum = mb.DefineEnum("LobbyCompatibility.Enums.VersionStrictness", System.Reflection.TypeAttributes.Public, typeof(int));
        strictEnum.DefineLiteral("None", 0);
        strictEnum.DefineLiteral("Major", 1);
        strictEnum.DefineLiteral("Minor", 2);
        strictEnum.DefineLiteral("Patch", 3);
        Type strictType = strictEnum.CreateType();

        var helper = mb.DefineType("LobbyCompatibility.Features.PluginHelper", System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Abstract | System.Reflection.TypeAttributes.Sealed);
        var fGuid = helper.DefineField("LastGuid", typeof(string), System.Reflection.FieldAttributes.Public | System.Reflection.FieldAttributes.Static);
        var fVer = helper.DefineField("LastVersion", typeof(Version), System.Reflection.FieldAttributes.Public | System.Reflection.FieldAttributes.Static);
        var fLevel = helper.DefineField("LastLevel", typeof(int), System.Reflection.FieldAttributes.Public | System.Reflection.FieldAttributes.Static);
        var fStrict = helper.DefineField("LastStrict", typeof(int), System.Reflection.FieldAttributes.Public | System.Reflection.FieldAttributes.Static);

        var reg = helper.DefineMethod(
            "RegisterPlugin",
            System.Reflection.MethodAttributes.Public | System.Reflection.MethodAttributes.Static,
            typeof(void),
            new[] { typeof(string), typeof(Version), levelType, strictType });
        var il = reg.GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
        il.Emit(System.Reflection.Emit.OpCodes.Stsfld, fGuid);
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_1);
        il.Emit(System.Reflection.Emit.OpCodes.Stsfld, fVer);
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_2);
        il.Emit(System.Reflection.Emit.OpCodes.Stsfld, fLevel);
        il.Emit(System.Reflection.Emit.OpCodes.Ldarg_3);
        il.Emit(System.Reflection.Emit.OpCodes.Stsfld, fStrict);
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        Type helperType = helper.CreateType();

        bool ok = LobbyCompatBridge.TryRegisterWithAssembly(ab, PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_VERSION, out string err);
        Assert(ok && string.IsNullOrEmpty(err), $"LobbyCompatBridge registration failed: {err}");
        Assert((string)helperType.GetField("LastGuid").GetValue(null) == PluginInfo.PLUGIN_GUID, "Registered GUID mismatch");
        Assert(((Version)helperType.GetField("LastVersion").GetValue(null))?.ToString() == PluginInfo.PLUGIN_VERSION, "Registered Version mismatch");
        Assert((int)helperType.GetField("LastLevel").GetValue(null) == 3, "Expected CompatibilityLevel.ClientOptional (3)");
        Assert((int)helperType.GetField("LastStrict").GetValue(null) == 0, "Expected VersionStrictness.None (0)");
    }

    private static void TestCrossModReflectionContracts()
    {
        Assembly swAsm = typeof(SkinwalkerNetworkManager).Assembly;

        // 1) HostRandomSize Compat/SoftModCompat.cs reflection hooks
        Type netMgr = swAsm.GetType("SkinwalkersCompat.SkinwalkerNetworkManager");
        Assert(netMgr != null, "Missing SkinwalkerNetworkManager");
        MethodInfo broadcast = netMgr!.GetMethod(
            "BroadcastEnemyVoiceClip",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(EnemyAI), typeof(UnityEngine.AudioClip), typeof(float), typeof(ulong?) },
            null);
        Assert(broadcast != null, "HostRandomSize contract broken: BroadcastEnemyVoiceClip(EnemyAI, AudioClip, float, ulong?) missing");
        MethodInfo onPlay = netMgr.GetMethod("OnPlayAudioReceived", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert(onPlay != null, "HostRandomSize contract broken: OnPlayAudioReceived missing");

        // 2) RealisticMasked Plugin/SkinwalkersBridge.cs reflection hooks
        Type cfg = swAsm.GetType("SkinwalkersCompat.SkinwalkerConfig");
        Assert(cfg?.GetField("EnableRealisticMasked", BindingFlags.Public | BindingFlags.Static) != null, "Missing EnableRealisticMasked");
        Assert(cfg?.GetField("MaskedMimicPlayerCosmetics", BindingFlags.Public | BindingFlags.Static) != null, "Missing MaskedMimicPlayerCosmetics");
        Assert(cfg?.GetField("ShowMaskedPlayerNames", BindingFlags.Public | BindingFlags.Static) != null, "Missing ShowMaskedPlayerNames");

        Type behav = swAsm.GetType("SkinwalkersCompat.SkinwalkerBehaviour");
        MethodInfo attempt = behav?.GetMethod("AttemptPlaySound", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
        Assert(attempt != null, "RealisticMasked contract broken: SkinwalkerBehaviour.AttemptPlaySound() missing");

        Type cosCtrl = swAsm.GetType("SkinwalkersCompat.MaskedCosmeticMimicry+MaskedCosmeticMimicController");
        Assert(cosCtrl != null, "RealisticMasked contract broken: MaskedCosmeticMimicController nested type missing");
    }

    private static float ComputeRms(float[] samples)
    {
        double sumSq = 0.0;
        for (int i = 0; i < samples.Length; i++) sumSq += (double)samples[i] * samples[i];
        return (float)Math.Sqrt(sumSq / Math.Max(1, samples.Length));
    }
}
