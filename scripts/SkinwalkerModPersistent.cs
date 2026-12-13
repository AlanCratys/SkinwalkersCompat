namespace SkinwalkersCompat
{
    using Dissonance.Config;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using UnityEngine;
    using UnityEngine.Networking;
    using static UnityEngine.Networking.UnityWebRequest;

    public class SkinwalkerModPersistent : MonoBehaviour
    {
        private const int MAX_CACHED_AUDIO = 200;
        private const int MAX_SYNCED_CLIENT_FALLBACK_CLIPS = 20;
        private const long MIN_VALID_WAV_BYTES = 44;
        private const long MAX_VALID_WAV_BYTES = 2_600_000;
        private const float MIN_AUDIBLE_PEAK = 0.015f;
        private const int SILENCE_SAMPLE_WINDOW = 4096;

        private readonly List<AudioClip> cachedRecordedAudio = new();
        private readonly List<AudioClip> cachedCustomAudio = new();
        private readonly HashSet<Type> loggedModdedEnemyTypes = new();
        private readonly HashSet<string> inFlightAudioPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> failedAudioPaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> loadedRecordedPaths = new(StringComparer.OrdinalIgnoreCase);
        private RoundManager roundManager;
        private AudioClip pendingUploadClip;

        private bool isCleaningAudioCache;
        private bool recordingEnabled;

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

            folderScanRate = Mathf.Max(SkinwalkerConfig.DEFAULT_FOLDER_SCAN_INTERVAL, SkinwalkerConfig.TimeForFileCaching.Value);

            if (IsVoiceRecordingEnabled)
            {
                EnableRecording();
            }
        }

        private void Update()
        {
            if ((IsVoiceRecordingEnabled && !recordedFolderCreated) ||
                (AreCustomSoundsEnabled && !customFolderCreated))
            {
                return;
            }

            if (IsVoiceRecordingEnabled && !recordingEnabled)
            {
                EnableRecording();
            }

            if (IsVoiceRecordingEnabled && Time.realtimeSinceStartup > nextTimeToCheckFolder)
            {
                nextTimeToCheckFolder = Time.realtimeSinceStartup + folderScanRate;
                ScanThenCacheWavFiles(recordedAudioFolderPath, cachedRecordedAudio, true);
            }

            if (pendingUploadClip != null)
            {
                if (SkinwalkerNetworkManager.Instance is { IsHostSession: false, IsHostSyncedPlaybackActive: true } netManager)
                {
                    if (netManager.TryUploadRecordedClipToHost(pendingUploadClip))
                    {
                        pendingUploadClip = null;
                    }
                }
                else
                {
                    pendingUploadClip = null;
                }
            }

            HandleRoundManagerState();
            HandleSkinwalkerBehaviour();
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
                if (!Directory.Exists(recordedAudioFolderPath))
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
            if (DebugSettings.Instance == null)
            {
                return;
            }

            DebugSettings.Instance.EnablePlaybackDiagnostics = true;
            DebugSettings.Instance.RecordFinalAudio = true;
            recordingEnabled = true;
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

        private static bool TryCheckWavFileReady(string path, out long fileLength)
        {
            fileLength = 0;
            try
            {
                // Requesting FileShare.Read (without Write) fails with IOException if Dissonance still holds a write lock.
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                fileLength = stream.Length;
                return fileLength > MIN_VALID_WAV_BYTES;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private IEnumerator CacheWavFile(string[] paths, List<AudioClip> referencedList, bool deleteAfterCaching)
        {
            foreach (string path in paths)
            {
                if (deleteAfterCaching && loadedRecordedPaths.Contains(path))
                {
                    TryDeleteRecordedFile(path);
                    continue;
                }

                if (!File.Exists(path) || failedAudioPaths.Contains(path) || !TryCheckWavFileReady(path, out long fileLength))
                {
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

                        if (request.result != Result.Success)
                        {
                            failedAudioPaths.Add(path);
                            SkinwalkerLogger.LogWarning($"Request failed for file at path: {path}\n Request Result: {request.result}");
                            continue;
                        }

                        AudioClip audioClip = DownloadHandlerAudioClip.GetContent(request);
                        if (audioClip != null)
                        {
                            if (!deleteAfterCaching || (audioClip.length > 0.9f && HasAudibleSignal(audioClip)))
                            {
                                referencedList.Add(audioClip);

                                if (deleteAfterCaching &&
                                    SkinwalkerNetworkManager.Instance is { IsHostSession: false, IsHostSyncedPlaybackActive: true } netManager)
                                {
                                    if (!netManager.TryUploadRecordedClipToHost(audioClip))
                                    {
                                        pendingUploadClip = audioClip;
                                    }
                                    TrimSyncedClientFallbackCache();
                                }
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

            if (!isCleaningAudioCache && cachedRecordedAudio.Count > MAX_CACHED_AUDIO)
            {
                StartCoroutine(CleanAudioCache());
            }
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
            if (DebugSettings.Instance == null)
            {
                return;
            }

            DebugSettings.Instance.EnablePlaybackDiagnostics = false;
            DebugSettings.Instance.RecordFinalAudio = false;
        }

        public bool TryGetSample(out AudioClip audioClip)
        {
            return TryGetSample(out audioClip, out _);
        }

        public bool TryGetSample(out AudioClip audioClip, out bool shouldDestroyAfterPlay)
        {
            audioClip = null;
            shouldDestroyAfterPlay = false;
            List<AudioClip> chosenList;
            bool removeOncePlayed;

            if (IsVoiceRecordingEnabled && AreCustomSoundsEnabled)
            {
                float random = UnityEngine.Random.Range(SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MIN, SkinwalkerConfig.CUSTOM_SOUND_FREQUENCY_MAX + 1);
                removeOncePlayed = random > SkinwalkerConfig.CustomSoundFrequency.Value;
                chosenList = removeOncePlayed ? cachedRecordedAudio : cachedCustomAudio;

                if (chosenList.Count == 0)
                {
                    removeOncePlayed = !removeOncePlayed;
                    chosenList = removeOncePlayed ? cachedRecordedAudio : cachedCustomAudio;
                }
            }
            else if (IsVoiceRecordingEnabled)
            {
                chosenList = cachedRecordedAudio;
                removeOncePlayed = true;
            }
            else
            {
                chosenList = cachedCustomAudio;
                removeOncePlayed = false;
            }

            if (chosenList.Count == 0)
            {
                return false;
            }

            int index = UnityEngine.Random.Range(0, chosenList.Count);
            audioClip = chosenList[index];

            if (removeOncePlayed)
            {
                chosenList.RemoveAt(index);
                shouldDestroyAfterPlay = true;
            }

            if (audioClip == null)
            {
                SkinwalkerLogger.LogWarning("TryGetSample.audioClip was null");
                shouldDestroyAfterPlay = false;
                return false;
            }

            return true;
        }

        public void ScheduleDestroyAfterPlayback(AudioClip clip)
        {
            if (clip != null)
            {
                StartCoroutine(DestroyClipAfterDelay(clip, Mathf.Max(1f, clip.length + 1f)));
            }
        }

        private static IEnumerator DestroyClipAfterDelay(AudioClip clip, float delaySeconds)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
            if (clip != null)
            {
                Destroy(clip);
            }
        }

        private IEnumerator CleanAudioCache()
        {
            isCleaningAudioCache = true;

            while (cachedRecordedAudio.Count > MAX_CACHED_AUDIO)
            {
                int removeIndex = UnityEngine.Random.Range(0, cachedRecordedAudio.Count);
                AudioClip clip = cachedRecordedAudio[removeIndex];
                cachedRecordedAudio.RemoveAt(removeIndex);
                if (clip != null)
                {
                    Destroy(clip);
                }
                yield return null;
            }

            isCleaningAudioCache = false;
        }

        public bool CanAcceptSyncedClip()
        {
            return cachedRecordedAudio.Count < MAX_CACHED_AUDIO;
        }

        public void AddSyncedRecordedClip(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            cachedRecordedAudio.Add(clip);
            if (!isCleaningAudioCache && cachedRecordedAudio.Count > MAX_CACHED_AUDIO)
            {
                StartCoroutine(CleanAudioCache());
            }
        }

        private void TrimSyncedClientFallbackCache()
        {
            while (cachedRecordedAudio.Count > MAX_SYNCED_CLIENT_FALLBACK_CLIPS)
            {
                AudioClip oldest = cachedRecordedAudio[0];
                cachedRecordedAudio.RemoveAt(0);
                if (ReferenceEquals(oldest, pendingUploadClip))
                {
                    pendingUploadClip = null;
                }
                if (oldest != null)
                {
                    Destroy(oldest);
                }
            }
        }

        public void ClearCache()
        {
            pendingUploadClip = null;
            foreach (AudioClip clip in cachedRecordedAudio)
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }

            cachedRecordedAudio.Clear();
            failedAudioPaths.Clear();
            loadedRecordedPaths.Clear();
        }
    }
}
