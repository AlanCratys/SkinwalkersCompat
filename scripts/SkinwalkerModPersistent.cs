namespace SkinwalkersCompat
{
    using Dissonance.Config;
    using GameNetcodeStuff;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using Unity.Netcode;
    using UnityEngine;
    using UnityEngine.Networking;
    using static UnityEngine.Networking.UnityWebRequest;

    public class SkinwalkerModPersistent : MonoBehaviour
    {
        private const int MAX_CACHED_AUDIO = 200;
        private const int MAX_SYNCED_CLIENT_FALLBACK_CLIPS = 20;
        private const int MAX_SCHEDULED_DESTROY_CLIPS = 64;
        private const long MIN_VALID_WAV_BYTES = 44;
        private const long MAX_VALID_WAV_BYTES = 2_600_000;
        private const float MIN_AUDIBLE_PEAK = 0.015f;
        private const int SILENCE_SAMPLE_WINDOW = 4096;
        private const float DESTROY_SWEEP_INTERVAL = 0.5f;

        private struct PendingUploadEntry
        {
            public AudioClip Clip;
            public ulong SpeakerClientId;
            public bool IsHostSpeaker;
        }

        private readonly struct ScheduledClipDestroy
        {
            public readonly AudioClip Clip;
            public readonly float DestroyAtRealtime;

            public ScheduledClipDestroy(AudioClip clip, float destroyAtRealtime)
            {
                Clip = clip;
                DestroyAtRealtime = destroyAtRealtime;
            }
        }

        private readonly VoiceClipPool<AudioClip> recordedVoicePool = new(MAX_CACHED_AUDIO);
        private readonly List<AudioClip> cachedCustomAudio = new();
        private readonly List<ScheduledClipDestroy> scheduledDestroyClips = new();
        private readonly HashSet<Type> loggedModdedEnemyTypes = new();
        private readonly HashSet<string> inFlightAudioPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> failedAudioPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> loadedRecordedPaths = new(StringComparer.OrdinalIgnoreCase);
        private RoundManager roundManager;
        private int recordingGeneration;
        private DateTime discardBeforeUtc;
        private PendingUploadEntry pendingUpload;

        private bool recordingEnabled;
        private bool activeInMemoryCapture;
        private float nextStaleDrainTime;
        private float nextDestroySweepTime;
        private const float STALE_SESSION_DRAIN_INTERVAL = 2f;

        private string recordedAudioFolderPath;
        private string customAudioFolderPath;
        private bool recordedFolderCreated;
        private bool customFolderCreated;

        private int skinwalkerCheckedCount;
        private float nextTimeToCheckEnemies;
        private const float ENEMY_SCAN_INTERVAL = 0.5f;

        private float folderScanRate;
        private float nextTimeToCheckFolder;

        public static SkinwalkerModPersistent Instance { get; private set; }

        private bool IsVoiceRecordingEnabled => !(SkinwalkerConfig.AddCustomFiles.Value && SkinwalkerConfig.CustomSoundFrequency.Value >= SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MAX);
        private bool AreCustomSoundsEnabled => SkinwalkerConfig.AddCustomFiles.Value && SkinwalkerConfig.CustomSoundFrequency.Value > SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MIN;
        private bool UseInMemoryCapture => IsVoiceRecordingEnabled &&
                                           !SkinwalkerConfig.KeepFilesBetweenSessions.Value &&
                                           MemoryVoiceCapture.IsInstalled;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            SkinwalkerLogger.Log("SkinwalkerModPersistent Initialized");
            SkinwalkerLogger.Log($"IsVoiceRecordingEnabled {IsVoiceRecordingEnabled}");
            SkinwalkerLogger.Log($"AreCustomSoundsEnabled {AreCustomSoundsEnabled}");

            transform.position = Vector3.zero;

            recordedAudioFolderPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Dissonance_Diagnostics"));
            customAudioFolderPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Custom_Sounds"));
            InitializeAudioFolders();

            folderScanRate = SkinwalkerConfig.DEFAULT_FOLDER_SCAN_INTERVAL;

            if (IsVoiceRecordingEnabled)
            {
                EnableRecording();
            }
        }

        private void Update()
        {
            bool useMemory = UseInMemoryCapture;

            if ((!useMemory && IsVoiceRecordingEnabled && !recordedFolderCreated) ||
                (AreCustomSoundsEnabled && !customFolderCreated))
            {
                return;
            }

            if (IsVoiceRecordingEnabled && (!recordingEnabled || activeInMemoryCapture != useMemory))
            {
                EnableRecording();
            }

            if (IsVoiceRecordingEnabled && StartOfRound.Instance != null)
            {
                if (activeInMemoryCapture)
                {
                    DrainMemoryVoiceCaptures();
                }
                else if (Time.realtimeSinceStartup > nextTimeToCheckFolder)
                {
                    nextTimeToCheckFolder = Time.realtimeSinceStartup + folderScanRate;
                    ScanThenCacheWavFiles(recordedAudioFolderPath, null, true);
                }
            }

            if (pendingUpload.Clip != null)
            {
                if (SkinwalkerNetworkManager.Instance is { IsHostSession: false, IsHostSyncedPlaybackActive: true } netManager)
                {
                    if (netManager.TryUploadRecordedClipToHost(pendingUpload.Clip, pendingUpload.SpeakerClientId, pendingUpload.IsHostSpeaker))
                    {
                        pendingUpload = default;
                    }
                }
                else
                {
                    pendingUpload = default;
                }
            }

            SweepScheduledClipDestroys(destroyAll: false);
            HandleRoundManagerState();
            HandleSkinwalkerBehaviour();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                DisableRecording();
                ClearCache();
                Instance = null;
            }
        }

        internal void NotifyConfigChanged()
        {
            skinwalkerCheckedCount = -1;
            nextTimeToCheckEnemies = 0f;
        }

        public bool IsEnemyCurrentlyEnabled(EnemyAI enemy)
        {
            return IsEnemyEnabled(enemy);
        }

        private void OnApplicationQuit()
        {
            DisableRecording();

            if (!SkinwalkerConfig.KeepFilesBetweenSessions.Value && Directory.Exists(recordedAudioFolderPath))
            {
                try
                {
                    foreach (string file in Directory.GetFiles(recordedAudioFolderPath))
                    {
                        try
                        {
                            File.Delete(file);
                        }
                        catch (IOException)
                        {
                            // Active Dissonance handle will be released on process exit and cleaned on next startup.
                        }
                    }

                    if (Directory.GetFiles(recordedAudioFolderPath).Length == 0 &&
                        Directory.GetDirectories(recordedAudioFolderPath).Length == 0)
                    {
                        Directory.Delete(recordedAudioFolderPath, recursive: false);
                    }
                }
                catch (Exception ex)
                {
                    SkinwalkerLogger.LogWarning($"Could not clean up {recordedAudioFolderPath} on quit: {ex.Message}");
                }
            }
        }

        private void HandleRoundManagerState()
        {
            if (roundManager != RoundManager.Instance)
            {
                roundManager = RoundManager.Instance;
                skinwalkerCheckedCount = 0;
                nextTimeToCheckEnemies = 0f;
            }
        }

        private void HandleSkinwalkerBehaviour()
        {
            if (RoundManager.Instance == null || RoundManager.Instance.SpawnedEnemies == null)
            {
                return;
            }

            int enemiesCount = RoundManager.Instance.SpawnedEnemies.Count;
            if (enemiesCount == 0)
            {
                skinwalkerCheckedCount = 0;
                return;
            }

            bool countChanged = skinwalkerCheckedCount != enemiesCount;
            if (!countChanged && Time.realtimeSinceStartup < nextTimeToCheckEnemies)
            {
                return;
            }

            nextTimeToCheckEnemies = Time.realtimeSinceStartup + ENEMY_SCAN_INTERVAL;
            skinwalkerCheckedCount = enemiesCount;

            foreach (EnemyAI enemy in RoundManager.Instance.SpawnedEnemies)
            {
                if (enemy != null && IsEnemyEnabled(enemy) && !enemy.TryGetComponent<SkinwalkerBehaviour>(out _))
                {
                    enemy.gameObject.AddComponent<SkinwalkerBehaviour>().Initialize(enemy);
                }
            }
        }

        private void InitializeAudioFolders()
        {
            if (IsVoiceRecordingEnabled)
            {
                if (UseInMemoryCapture)
                {
                    // Clean up leftover legacy diagnostic WAVs on startup without creating Dissonance_Diagnostics.
                    if (!SkinwalkerConfig.KeepFilesBetweenSessions.Value && Directory.Exists(recordedAudioFolderPath))
                    {
                        try
                        {
                            Directory.Delete(recordedAudioFolderPath, true);
                        }
                        catch (Exception ex)
                        {
                            SkinwalkerLogger.LogWarning($"Failed to clear previous recordings: {ex.Message}");
                        }
                    }
                    recordedFolderCreated = true;
                }
                else if (!Directory.Exists(recordedAudioFolderPath))
                {
                    Directory.CreateDirectory(recordedAudioFolderPath);
                }
                else if (!SkinwalkerConfig.KeepFilesBetweenSessions.Value)
                {
                    try
                    {
                        Directory.Delete(recordedAudioFolderPath, true);
                    }
                    catch (Exception ex)
                    {
                        SkinwalkerLogger.LogWarning($"Failed to clear previous recordings: {ex.Message}");
                    }

                    Directory.CreateDirectory(recordedAudioFolderPath);
                }
            }

            if (AreCustomSoundsEnabled)
            {
                if (!Directory.Exists(customAudioFolderPath))
                {
                    Directory.CreateDirectory(customAudioFolderPath);
                }
            }

            StartCoroutine(CheckForFolderCreation());
        }

        private IEnumerator CheckForFolderCreation()
        {
            while (IsVoiceRecordingEnabled && !recordedFolderCreated)
            {
                recordedFolderCreated = Directory.Exists(recordedAudioFolderPath);

                if (!recordedFolderCreated)
                {
                    yield return new WaitForSecondsRealtime(1f);
                }
            }

            while (AreCustomSoundsEnabled && !customFolderCreated)
            {
                customFolderCreated = Directory.Exists(customAudioFolderPath);

                if (customFolderCreated)
                {
                    ScanThenCacheWavFiles(customAudioFolderPath, cachedCustomAudio, false);
                }
                else
                {
                    yield return new WaitForSecondsRealtime(1f);
                }
            }
        }

        private void EnableRecording()
        {
            bool useMemory = UseInMemoryCapture;

            if (useMemory)
            {
                if (DebugSettings.Instance != null)
                {
                    DebugSettings.Instance.EnablePlaybackDiagnostics = false;
                    DebugSettings.Instance.RecordFinalAudio = false;
                }

                MemoryVoiceCapture.SetCapturing(true);
                activeInMemoryCapture = true;
                recordingEnabled = true;
                SkinwalkerLogger.Log("Voice capture mode: In-Memory Dissonance playback hook (zero disk WAV writes).");
                return;
            }

            MemoryVoiceCapture.SetCapturing(false);
            activeInMemoryCapture = false;

            if (!Directory.Exists(recordedAudioFolderPath))
            {
                try
                {
                    Directory.CreateDirectory(recordedAudioFolderPath);
                    recordedFolderCreated = true;
                }
                catch (Exception ex)
                {
                    SkinwalkerLogger.LogWarning($"Failed to create {recordedAudioFolderPath}: {ex.Message}");
                    return;
                }
            }
            else
            {
                recordedFolderCreated = true;
            }

            if (DebugSettings.Instance == null)
            {
                return;
            }

            DebugSettings.Instance.EnablePlaybackDiagnostics = true;
            DebugSettings.Instance.RecordFinalAudio = true;
            recordingEnabled = true;
            SkinwalkerLogger.Log("Voice capture mode: Legacy Dissonance_Diagnostics disk WAV.");
        }

        private void DrainMemoryVoiceCaptures()
        {
            if (Time.realtimeSinceStartup >= nextStaleDrainTime)
            {
                nextStaleDrainTime = Time.realtimeSinceStartup + STALE_SESSION_DRAIN_INTERVAL;
                MemoryVoiceCapture.DrainStaleSessions();
            }

            // Process at most 1 completed utterance per frame to avoid main-thread hitches.
            if (!MemoryVoiceCapture.TryDequeue(out CapturedVoicePcm captured))
            {
                return;
            }

            if (captured.Generation != recordingGeneration || captured.Samples == null || captured.Samples.Length == 0)
            {
                return;
            }

            bool normalize = SkinwalkerConfig.NormalizeRecordedVoices == null || SkinwalkerConfig.NormalizeRecordedVoices.Value;
            float minDuration = GetConfiguredMinVoiceDuration();
            if (!VoiceAudioProcessor.TryProcessRecordedMono(captured.Samples, captured.SampleRate, normalize, out float[] processed, minDuration) ||
                processed == null ||
                processed.Length == 0)
            {
                return;
            }

            AudioClip clip = AudioClip.Create("SkinwalkerMemVoice", processed.Length, 1, captured.SampleRate, false);
            if (clip == null)
            {
                return;
            }

            if (!clip.SetData(processed, 0))
            {
                Destroy(clip);
                return;
            }

            string speakerKey = ResolveCapturedSpeakerKey(captured.SpeakerName, out ulong speakerClientId, out bool isHostSpeaker);
            RegisterRecordedClip(clip, speakerKey, speakerClientId, isHostSpeaker);
            SkinwalkerLogger.LogVerbose(
                $"Captured in-memory voice clip (speaker={captured.SpeakerName}, key={speakerKey}, host={isHostSpeaker}, rate={captured.SampleRate}, rawSamples={captured.Samples.Length}, processedSamples={processed.Length}, cacheCount={recordedVoicePool.TotalCount}, speakers={recordedVoicePool.SpeakerBucketCount})");
        }

        private static float GetConfiguredMinVoiceDuration()
        {
            return SkinwalkerConfig.MinVoiceClipDuration != null
                ? Mathf.Clamp(SkinwalkerConfig.MinVoiceClipDuration.Value, 0.35f, 2.5f)
                : VoiceAudioProcessor.DEFAULT_MIN_DURATION_SECONDS;
        }

        private static string ResolveCapturedSpeakerKey(string dissonanceSpeakerName, out ulong speakerClientId, out bool isHostSpeaker)
        {
            speakerClientId = ulong.MaxValue;
            isHostSpeaker = false;

            if (!string.IsNullOrWhiteSpace(dissonanceSpeakerName))
            {
                PlayerControllerB[] players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
                if (players != null)
                {
                    for (int i = 0; i < players.Length; i++)
                    {
                        PlayerControllerB player = players[i];
                        if (player == null || player.voicePlayerState == null)
                        {
                            continue;
                        }

                        if (string.Equals(player.voicePlayerState.Name, dissonanceSpeakerName, StringComparison.Ordinal))
                        {
                            speakerClientId = player.playerClientId;
                            isHostSpeaker = player.playerClientId == 0UL ||
                                            player.actualClientId == NetworkManager.ServerClientId;
                            return VoiceClipPool<AudioClip>.MakePlayerKey(speakerClientId);
                        }
                    }
                }

                return VoiceClipPool<AudioClip>.MakeDissonanceKey(dissonanceSpeakerName);
            }

            return VoiceClipPool<AudioClip>.UnknownSpeakerKey;
        }

        private string ResolvePreferredSpeakerKeyForEnemy(EnemyAI enemy)
        {
            if (enemy is not MaskedPlayerEnemy masked)
            {
                return null;
            }

            if (SkinwalkerConfig.MatchMimickedPlayerVoice != null && !SkinwalkerConfig.MatchMimickedPlayerVoice.Value)
            {
                return null;
            }

            PlayerControllerB target = MaskedCosmeticMimicry.GetPresentationTarget(masked);
            if (target == null)
            {
                return null;
            }

            string playerKey = VoiceClipPool<AudioClip>.MakePlayerKey(target.playerClientId);
            if (recordedVoicePool.GetSpeakerClipCount(playerKey) > 0)
            {
                return playerKey;
            }

            if (target.voicePlayerState != null && !string.IsNullOrWhiteSpace(target.voicePlayerState.Name))
            {
                string dissKey = VoiceClipPool<AudioClip>.MakeDissonanceKey(target.voicePlayerState.Name);
                if (recordedVoicePool.GetSpeakerClipCount(dissKey) > 0)
                {
                    return dissKey;
                }
            }

            return null;
        }

        private void RegisterRecordedClip(AudioClip audioClip, string speakerKey, ulong speakerClientId, bool isHostSpeaker)
        {
            if (audioClip == null)
            {
                return;
            }

            recordedVoicePool.Add(audioClip, speakerKey, out AudioClip evicted);
            DestroyEvictedClip(evicted);

            if (SkinwalkerNetworkManager.Instance is { IsHostSession: false, IsHostSyncedPlaybackActive: true } netManager)
            {
                if (!netManager.TryUploadRecordedClipToHost(audioClip, speakerClientId, isHostSpeaker))
                {
                    // Prioritize Host's own voice in the pending upload slot so non-Host captures never overwrite it.
                    if (pendingUpload.Clip == null || isHostSpeaker || !pendingUpload.IsHostSpeaker)
                    {
                        pendingUpload = new PendingUploadEntry
                        {
                            Clip = audioClip,
                            SpeakerClientId = speakerClientId,
                            IsHostSpeaker = isHostSpeaker
                        };
                    }
                }

                recordedVoicePool.TrimTo(MAX_SYNCED_CLIENT_FALLBACK_CLIPS, DestroyEvictedClip);
            }
        }

        private void DestroyEvictedClip(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (ReferenceEquals(clip, pendingUpload.Clip))
            {
                pendingUpload = default;
            }

            Destroy(clip);
        }

        private void ScanThenCacheWavFiles(string path, List<AudioClip> cacheList, bool deleteAfterCaching)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            if (deleteAfterCaching)
            {
                PruneMissingPaths(failedAudioPaths);
                PruneMissingPaths(loadedRecordedPaths);
            }

            string[] audioFilePaths = Directory.GetFiles(path, "*.wav");

            if (audioFilePaths.Length > 0)
            {
                StartCoroutine(CacheWavFile(audioFilePaths, cacheList, deleteAfterCaching));
            }
        }

        private static void PruneMissingPaths(HashSet<string> pathSet)
        {
            if (pathSet.Count == 0)
            {
                return;
            }

            pathSet.RemoveWhere(p => !File.Exists(p));
        }

        private static bool HasAudibleSignal(AudioClip clip)
        {
            try
            {
                int totalSamples = clip.samples;
                int channels = clip.channels;
                if (totalSamples <= 0 || channels <= 0)
                {
                    return false;
                }

                int stepFrames = Math.Max(1, totalSamples / SILENCE_SAMPLE_WINDOW);
                int bufferFrames = Math.Min(totalSamples, SILENCE_SAMPLE_WINDOW);
                float[] buffer = new float[bufferFrames * channels];

                if (stepFrames == 1)
                {
                    if (!clip.GetData(buffer, 0))
                    {
                        return true;
                    }

                    for (int i = 0; i < buffer.Length; i++)
                    {
                        if (Mathf.Abs(buffer[i]) >= MIN_AUDIBLE_PEAK)
                        {
                            return true;
                        }
                    }

                    return false;
                }

                // Sample 4 evenly spaced windows across longer clips to avoid large single allocations
                int windowFrames = Math.Min(1024, totalSamples);
                float[] chunk = new float[windowFrames * channels];
                int windowCount = 4;
                int stride = Math.Max(1, (totalSamples - windowFrames) / Math.Max(1, windowCount - 1));
                for (int w = 0; w < windowCount; w++)
                {
                    int offset = Math.Min(w * stride, totalSamples - windowFrames);
                    if (!clip.GetData(chunk, offset))
                    {
                        return true;
                    }

                    for (int i = 0; i < chunk.Length; i++)
                    {
                        if (Mathf.Abs(chunk[i]) >= MIN_AUDIBLE_PEAK)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
            catch
            {
                // Fail-open if Unity cannot read PCM data on a given clip format
                return true;
            }
        }

        private bool IsEnemyEnabled(EnemyAI enemy)
        {
            if (enemy == null)
            {
                SkinwalkerLogger.LogError("enemy was null");
                return false;
            }

            SkinwalkerNetworkManager netManager = SkinwalkerNetworkManager.Instance;
            Type enemyType = enemy.GetType();

            HashSet<string> blacklist = netManager != null
                ? netManager.ModdedEnemiesBlacklist
                : SkinwalkerConfig.ParseEnemyNameList(SkinwalkerConfig.ModdedEnemiesBlacklist.Value);
            if (SkinwalkerConfig.MatchesEnemyNameSet(enemy, blacklist))
            {
                LogModdedEnemyOnce(enemy, false, "blacklist");
                return false;
            }

            HashSet<string> whitelist = netManager != null
                ? netManager.ModdedEnemiesWhitelist
                : SkinwalkerConfig.ParseEnemyNameList(SkinwalkerConfig.ModdedEnemiesWhitelist.Value);
            if (SkinwalkerConfig.MatchesEnemyNameSet(enemy, whitelist))
            {
                LogModdedEnemyOnce(enemy, true, "whitelist");
                return true;
            }

            if (netManager != null && netManager.EnemyEnabledDict.TryGetValue(enemyType, out bool syncedEnabled))
            {
                return syncedEnabled;
            }

            if (netManager == null && SkinwalkerConfig.EnemyEntries.TryGetValue(enemyType, out EnemyConfigEntry localEntry))
            {
                return localEntry.configEntry.Value;
            }

            bool insideAllowed = netManager != null ? netManager.InsideModdedEnemies : SkinwalkerConfig.InsideModdedEnemies.Value;
            bool outsideAllowed = netManager != null ? netManager.OutsideModdedEnemies : SkinwalkerConfig.OutsideModdedEnemies.Value;
            bool daytimeAllowed = netManager != null ? netManager.DayTimeModdedEnemies : SkinwalkerConfig.DayTimeModdedEnemies.Value;
            bool nighttimeAllowed = netManager != null ? netManager.NightTimeModdedEnemies : SkinwalkerConfig.NightTimeModdedEnemies.Value;
            bool unspecifiedAllowed = netManager != null ? netManager.UnspecifiedModdedEnemies : SkinwalkerConfig.UnspecifiedModdedEnemies.Value;

            bool enabled;
            if (enemy.enemyType != null)
            {
                if (enemy.enemyType.isOutsideEnemy && !outsideAllowed)
                {
                    enabled = false;
                }
                else if (!enemy.enemyType.isOutsideEnemy && !insideAllowed)
                {
                    enabled = false;
                }
                else if (enemy.enemyType.isDaytimeEnemy && !daytimeAllowed)
                {
                    enabled = false;
                }
                else if (!enemy.enemyType.isDaytimeEnemy && !nighttimeAllowed)
                {
                    enabled = false;
                }
                else
                {
                    enabled = true;
                }
            }
            else
            {
                enabled = unspecifiedAllowed;
            }

            LogModdedEnemyOnce(enemy, enabled, "category");
            return enabled;
        }

        private void LogModdedEnemyOnce(EnemyAI enemy, bool enabled, string source)
        {
            Type enemyType = enemy.GetType();
            if (SkinwalkerConfig.EnemyEntries.ContainsKey(enemyType) || !loggedModdedEnemyTypes.Add(enemyType))
            {
                return;
            }

            string enemyName = enemy.enemyType != null ? enemy.enemyType.enemyName : "<null>";
            SkinwalkerLogger.Log($"Modded enemy detected: enemyName='{enemyName}', type='{enemyType.Name}', fullName='{enemyType.FullName}' -> enabled={enabled} ({source})");
        }

        private enum WavReadiness
        {
            NotReady,
            Ready,
            Invalid,
        }

        private static WavReadiness CheckWavFileReadiness(string path, out long fileLength)
        {
            fileLength = 0;
            try
            {
                // Requesting FileShare.Read (without Write) fails with IOException if Dissonance still holds a write lock.
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                fileLength = stream.Length;
                if (fileLength > MIN_VALID_WAV_BYTES && IsValidWavHeader(stream))
                {
                    return WavReadiness.Ready;
                }

                // Give recently written files a brief grace window before classifying them as permanently invalid.
                DateTime lastWriteUtc = File.GetLastWriteTimeUtc(path);
                if ((DateTime.UtcNow - lastWriteUtc).TotalSeconds < 2.0)
                {
                    return WavReadiness.NotReady;
                }

                return WavReadiness.Invalid;
            }
            catch (IOException)
            {
                return WavReadiness.NotReady;
            }
            catch (UnauthorizedAccessException)
            {
                return WavReadiness.NotReady;
            }
        }

        private static bool IsValidWavHeader(FileStream stream)
        {
            if (stream.Length < MIN_VALID_WAV_BYTES)
            {
                return false;
            }

            stream.Position = 0;
            using BinaryReader reader = new BinaryReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);

            // RIFF....WAVE
            uint riffTag = reader.ReadUInt32();
            uint riffSize = reader.ReadUInt32();
            uint waveTag = reader.ReadUInt32();
            if (riffTag != 0x46464952u || waveTag != 0x45564157u || riffSize < 36u)
            {
                return false;
            }

            bool hasValidFmt = false;
            bool hasNonEmptyData = false;
            int chunksVisited = 0;

            while (stream.Position + 8 <= stream.Length && chunksVisited < 32)
            {
                chunksVisited++;
                uint chunkId = reader.ReadUInt32();
                uint chunkSize = reader.ReadUInt32();
                long chunkStart = stream.Position;

                if (chunkSize > (ulong)(stream.Length - chunkStart))
                {
                    return false;
                }

                // "fmt "
                if (chunkId == 0x20746D66u)
                {
                    if (chunkSize < 16u)
                    {
                        return false;
                    }

                    ushort audioFormat = reader.ReadUInt16();
                    ushort channels = reader.ReadUInt16();
                    uint sampleRate = reader.ReadUInt32();
                    uint byteRate = reader.ReadUInt32();
                    ushort blockAlign = reader.ReadUInt16();
                    ushort bitsPerSample = reader.ReadUInt16();

                    bool supportedFormat = audioFormat == 1 || audioFormat == 3 || audioFormat == 0xFFFE;
                    if (!supportedFormat ||
                        channels == 0 || channels > 8 ||
                        sampleRate < 4000u || sampleRate > 192000u ||
                        byteRate == 0u || blockAlign == 0 || bitsPerSample == 0)
                    {
                        return false;
                    }

                    hasValidFmt = true;
                }
                // "data"
                else if (chunkId == 0x61746164u)
                {
                    if (chunkSize > 0u)
                    {
                        hasNonEmptyData = true;
                    }
                }

                if (hasValidFmt && hasNonEmptyData)
                {
                    return true;
                }

                long nextPos = chunkStart + chunkSize + (chunkSize & 1u);
                if (nextPos < chunkStart || nextPos > stream.Length)
                {
                    break;
                }

                stream.Position = nextPos;
            }

            return hasValidFmt && hasNonEmptyData;
        }

        private IEnumerator CacheWavFile(string[] paths, List<AudioClip> referencedList, bool deleteAfterCaching)
        {
            int generation = recordingGeneration;
            foreach (string path in paths)
            {
                if (deleteAfterCaching && generation != recordingGeneration) yield break;
                if (deleteAfterCaching && loadedRecordedPaths.Contains(path))
                {
                    TryDeleteRecordedFile(path);
                    continue;
                }

                if (!File.Exists(path) || failedAudioPaths.Contains(path))
                {
                    continue;
                }

                if (deleteAfterCaching && discardBeforeUtc != default && IsPreviousSession(path)) continue;
                WavReadiness readiness = CheckWavFileReadiness(path, out long fileLength);
                if (readiness == WavReadiness.NotReady)
                {
                    continue;
                }

                if (readiness == WavReadiness.Invalid)
                {
                    if (deleteAfterCaching)
                    {
                        loadedRecordedPaths.Add(path);
                        TryDeleteRecordedFile(path);
                    }
                    else
                    {
                        failedAudioPaths.Add(path);
                        SkinwalkerLogger.LogWarning($"Skipping invalid or truncated WAV file before FMOD load: {path} (bytes={fileLength})");
                    }

                    continue;
                }

                if (deleteAfterCaching && fileLength > MAX_VALID_WAV_BYTES)
                {
                    loadedRecordedPaths.Add(path);
                    TryDeleteRecordedFile(path);
                    continue;
                }

                if (!inFlightAudioPaths.Add(path))
                {
                    continue;
                }

                try
                {
                    string fileUri = new Uri(Path.GetFullPath(path)).AbsoluteUri;
                    using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(fileUri, AudioType.WAV))
                    {
                        yield return request.SendWebRequest();
                        if (deleteAfterCaching && generation != recordingGeneration)
                        {
                            if (request.result == Result.Success)
                            {
                                var stale = DownloadHandlerAudioClip.GetContent(request);
                                if (stale != null) Destroy(stale);
                            }
                            yield break;
                        }

                        if (request.result != Result.Success)
                        {
                            failedAudioPaths.Add(path);
                            SkinwalkerLogger.LogWarning($"Request failed for file at path: {path}\n Request Result: {request.result}");
                            continue;
                        }

                        AudioClip audioClip = DownloadHandlerAudioClip.GetContent(request);
                        if (audioClip != null)
                        {
                            if (!deleteAfterCaching)
                            {
                                referencedList?.Add(audioClip);
                            }
                            else if (audioClip.length > 0.9f && HasAudibleSignal(audioClip))
                            {
                                AudioClip clipToCache = audioClip;
                                bool normalize = SkinwalkerConfig.NormalizeRecordedVoices == null || SkinwalkerConfig.NormalizeRecordedVoices.Value;
                                float minDur = GetConfiguredMinVoiceDuration();
                                if (normalize && VoiceAudioProcessor.TryProcessRecordedClip(audioClip, true, out AudioClip processedClip, minDur) && processedClip != null)
                                {
                                    Destroy(audioClip);
                                    clipToCache = processedClip;
                                }

                                RegisterRecordedClip(clipToCache, "legacy_wav", ulong.MaxValue, false);
                            }
                            else
                            {
                                Destroy(audioClip);
                            }
                        }
                    }

                    if (deleteAfterCaching)
                    {
                        loadedRecordedPaths.Add(path);
                        TryDeleteRecordedFile(path);
                    }
                }
                finally
                {
                    inFlightAudioPaths.Remove(path);
                }

                // Spread multi-file decoding across frames to avoid main-thread hitches.
                yield return null;
            }
        }

        private bool IsPreviousSession(string path)
        {
            try { return File.GetLastWriteTimeUtc(path) < discardBeforeUtc; }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        private void TryDeleteRecordedFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                loadedRecordedPaths.Remove(path);
            }
            catch (IOException)
            {
                // File may still be held open by Dissonance; loadedRecordedPaths prevents re-loading it until deleted.
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to delete cached wav file {path}: {ex.Message}");
            }
        }

        private void DisableRecording()
        {
            recordingEnabled = false;
            activeInMemoryCapture = false;
            MemoryVoiceCapture.SetCapturing(false);
            if (DebugSettings.Instance == null)
            {
                return;
            }

            DebugSettings.Instance.EnablePlaybackDiagnostics = false;
            DebugSettings.Instance.RecordFinalAudio = false;
        }

        public bool TryGetSample(out AudioClip audioClip)
        {
            return TryGetSampleForEnemy(null, out audioClip, out _);
        }

        public bool TryGetSample(out AudioClip audioClip, out bool shouldDestroyAfterPlay)
        {
            return TryGetSampleForEnemy(null, out audioClip, out shouldDestroyAfterPlay);
        }

        public bool TryGetSampleForEnemy(EnemyAI enemy, out AudioClip audioClip, out bool shouldDestroyAfterPlay)
        {
            audioClip = null;
            shouldDestroyAfterPlay = false;
            bool useRecorded;

            if (IsVoiceRecordingEnabled && AreCustomSoundsEnabled)
            {
                float random = UnityEngine.Random.Range(SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MIN, SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MAX + 1);
                useRecorded = random > SkinwalkerConfig.CustomSoundFrequency.Value;

                if (useRecorded && recordedVoicePool.TotalCount == 0 && cachedCustomAudio.Count > 0)
                {
                    useRecorded = false;
                }
                else if (!useRecorded && cachedCustomAudio.Count == 0 && recordedVoicePool.TotalCount > 0)
                {
                    useRecorded = true;
                }
            }
            else if (IsVoiceRecordingEnabled)
            {
                useRecorded = true;
            }
            else
            {
                useRecorded = false;
            }

            if (useRecorded)
            {
                if (recordedVoicePool.TotalCount == 0)
                {
                    return false;
                }

                string preferredKey = ResolvePreferredSpeakerKeyForEnemy(enemy);
                bool balanced = SkinwalkerConfig.BalancedSpeakerSampling == null ||
                                SkinwalkerConfig.BalancedSpeakerSampling.Value;
                if (!recordedVoicePool.TryTake(preferredKey, balanced, max => UnityEngine.Random.Range(0, max), out audioClip, out _) ||
                    audioClip == null)
                {
                    return false;
                }

                if (ReferenceEquals(audioClip, pendingUpload.Clip))
                {
                    pendingUpload = default;
                }

                shouldDestroyAfterPlay = true;
                return true;
            }

            if (cachedCustomAudio.Count == 0)
            {
                return false;
            }

            int index = UnityEngine.Random.Range(0, cachedCustomAudio.Count);
            audioClip = cachedCustomAudio[index];
            if (audioClip == null)
            {
                SkinwalkerLogger.LogWarning("TryGetSample.audioClip was null");
                return false;
            }

            shouldDestroyAfterPlay = false;
            return true;
        }

        internal int PendingScheduledDestroyCount => scheduledDestroyClips.Count;

        public void ScheduleDestroyAfterPlayback(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (scheduledDestroyClips.Count >= MAX_SCHEDULED_DESTROY_CLIPS)
            {
                SweepScheduledClipDestroys(destroyAll: false, forceImmediate: true);
                while (scheduledDestroyClips.Count >= MAX_SCHEDULED_DESTROY_CLIPS)
                {
                    AudioClip oldest = scheduledDestroyClips[0].Clip;
                    scheduledDestroyClips.RemoveAt(0);
                    if (oldest != null)
                    {
                        Destroy(oldest);
                    }
                }
            }

            float destroyAt = Time.realtimeSinceStartup + Mathf.Clamp(clip.length + 1f, 1f, 10f);
            scheduledDestroyClips.Add(new ScheduledClipDestroy(clip, destroyAt));
        }

        private void SweepScheduledClipDestroys(bool destroyAll, bool forceImmediate = false)
        {
            if (scheduledDestroyClips.Count == 0)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            if (!destroyAll && !forceImmediate && now < nextDestroySweepTime)
            {
                return;
            }

            nextDestroySweepTime = now + DESTROY_SWEEP_INTERVAL;
            for (int i = scheduledDestroyClips.Count - 1; i >= 0; i--)
            {
                ScheduledClipDestroy entry = scheduledDestroyClips[i];
                if (destroyAll || now >= entry.DestroyAtRealtime)
                {
                    if (entry.Clip != null)
                    {
                        Destroy(entry.Clip);
                    }
                    scheduledDestroyClips.RemoveAt(i);
                }
            }
        }

        public bool CanAcceptSyncedClip()
        {
            // Per-speaker fair eviction guarantees client uploads (including the host's own voice)
            // are never starved when the pool reaches MAX_CACHED_AUDIO.
            return true;
        }

        public void AddSyncedRecordedClip(AudioClip clip)
        {
            AddSyncedRecordedClip(clip, null);
        }

        public void AddSyncedRecordedClip(AudioClip clip, string speakerKey)
        {
            if (clip == null)
            {
                return;
            }

            recordedVoicePool.Add(clip, speakerKey, out AudioClip evicted);
            DestroyEvictedClip(evicted);
        }

        public void ClearCache()
        {
            recordingGeneration++;
            MemoryVoiceCapture.ClearPending(recordingGeneration);
            if (!SkinwalkerConfig.KeepFilesBetweenSessions.Value) discardBeforeUtc = DateTime.UtcNow;
            pendingUpload = default;
            recordedVoicePool.Clear(clip =>
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            });
            SweepScheduledClipDestroys(destroyAll: true);
            failedAudioPaths.Clear();
            loadedRecordedPaths.Clear();
        }
    }
}
