namespace SkinwalkersCompat
{
    using GameNetcodeStuff;
    using System;
    using System.Collections.Generic;
    using Unity.Collections;
    using Unity.Netcode;
    using UnityEngine;

    public class SkinwalkerNetworkManager : MonoBehaviour
    {
        private const byte PROTOCOL_VERSION = 2;
        private const string SYNC_CONFIG_MSG = "SkinwalkersCompat_SyncConfig";
        private const string REQUEST_CONFIG_MSG = "SkinwalkersCompat_RequestConfig";
        private const string PLAY_AUDIO_MSG = "SkinwalkersCompat_PlayAudio";
        private const string UPLOAD_CLIP_MSG = "SkinwalkersCompat_UploadClip";
        private const float CLIENT_UPLOAD_COOLDOWN = 10f;
        private const float HOST_ACCEPT_UPLOAD_INTERVAL = 5f;
        private const float REMOTE_RANGE_MARGIN = 25f;

        public Dictionary<Type, bool> EnemyEnabledDict { get; } = new();
        public bool InsideModdedEnemies { get; private set; }
        public bool OutsideModdedEnemies { get; private set; }
        public bool DayTimeModdedEnemies { get; private set; }
        public bool NightTimeModdedEnemies { get; private set; }
        public bool UnspecifiedModdedEnemies { get; private set; }
        public float VoiceLineFrequency { get; private set; }
        public bool SyncVoicePlayback { get; private set; }
        public string ModdedEnemiesWhitelistRaw { get; private set; } = "";
        public string ModdedEnemiesBlacklistRaw { get; private set; } = "";
        public HashSet<string> ModdedEnemiesWhitelist { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ModdedEnemiesBlacklist { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsHostSession => isHostingSession;
        public bool IsHostSyncedPlaybackActive { get; private set; }
        public bool HasAudioSyncedClients => isHostingSession && audioSyncedClients.Count > 0;

        public static SkinwalkerNetworkManager Instance { get; private set; }

        private readonly HashSet<ulong> audioSyncedClients = new();
        private readonly List<ulong> reusableTargetClients = new();
        private bool isRegisteredWithNetcode;
        private bool isHostingSession;
        private float nextClientUploadTime;
        private float nextHostAcceptUploadTime;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            LoadLocalConfig();
        }

        public void InitializeForLobby()
        {
            UnregisterNetcodeHandlers();
            LoadLocalConfig();
            RegisterNetcodeHandlers();
        }

        public void CleanupForMenu()
        {
            UnregisterNetcodeHandlers();
            if (SkinwalkerModPersistent.Instance != null)
            {
                SkinwalkerModPersistent.Instance.ClearCache();
            }
        }

        private void OnDestroy()
        {
            UnregisterNetcodeHandlers();

            if (SkinwalkerModPersistent.Instance != null)
            {
                SkinwalkerModPersistent.Instance.ClearCache();
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void LoadLocalConfig()
        {
            VoiceLineFrequency = SkinwalkerConfig.VoiceLineFrequency.Value;
            SyncVoicePlayback = SkinwalkerConfig.SyncVoicePlayback.Value;
            IsHostSyncedPlaybackActive = false;
            InsideModdedEnemies = SkinwalkerConfig.InsideModdedEnemies.Value;
            OutsideModdedEnemies = SkinwalkerConfig.OutsideModdedEnemies.Value;
            DayTimeModdedEnemies = SkinwalkerConfig.DayTimeModdedEnemies.Value;
            NightTimeModdedEnemies = SkinwalkerConfig.NightTimeModdedEnemies.Value;
            UnspecifiedModdedEnemies = SkinwalkerConfig.UnspecifiedModdedEnemies.Value;
            ModdedEnemiesWhitelistRaw = SkinwalkerConfig.ModdedEnemiesWhitelist.Value ?? "";
            ModdedEnemiesBlacklistRaw = SkinwalkerConfig.ModdedEnemiesBlacklist.Value ?? "";
            ModdedEnemiesWhitelist = SkinwalkerConfig.ParseEnemyNameList(ModdedEnemiesWhitelistRaw);
            ModdedEnemiesBlacklist = SkinwalkerConfig.ParseEnemyNameList(ModdedEnemiesBlacklistRaw);

            EnemyEnabledDict.Clear();
            foreach (EnemyConfigEntry entry in SkinwalkerConfig.EnemyEntries.Values)
            {
                EnemyEnabledDict[entry.EnemyType] = entry.configEntry.Value;
            }

            SkinwalkerLogger.Log($"Loaded local Skinwalker config (Frequency={VoiceLineFrequency}, SyncVoicePlayback={SyncVoicePlayback}, Enemies={EnemyEnabledDict.Count})");
        }

        private void RegisterNetcodeHandlers()
        {
            audioSyncedClients.Clear();
            nextHostAcceptUploadTime = 0f;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                SkinwalkerLogger.LogWarning("NetworkManager not ready; using local config and local playback only.");
                return;
            }

            isHostingSession = nm.IsServer || nm.IsHost || (GameNetworkManager.Instance != null && GameNetworkManager.Instance.isHostingGame);

            if (isHostingSession)
            {
                IsHostSyncedPlaybackActive = SyncVoicePlayback;
                nm.CustomMessagingManager.RegisterNamedMessageHandler(REQUEST_CONFIG_MSG, OnClientRequestedConfig);
                nm.CustomMessagingManager.RegisterNamedMessageHandler(UPLOAD_CLIP_MSG, OnClientUploadedClip);
                nm.OnClientConnectedCallback += OnClientConnected;
                nm.OnClientDisconnectCallback += OnClientDisconnected;
                isRegisteredWithNetcode = true;
                SkinwalkerLogger.Log($"Host registered Skinwalker sync handlers (SyncVoicePlayback={SyncVoicePlayback}).");
            }
            else if (nm.IsClient)
            {
                IsHostSyncedPlaybackActive = false;
                nextClientUploadTime = Time.realtimeSinceStartup + UnityEngine.Random.Range(3f, 10f);
                nm.CustomMessagingManager.RegisterNamedMessageHandler(SYNC_CONFIG_MSG, OnHostConfigReceived);
                nm.CustomMessagingManager.RegisterNamedMessageHandler(PLAY_AUDIO_MSG, OnPlayAudioReceived);
                isRegisteredWithNetcode = true;
                RequestConfigFromHost(nm);
            }
        }

        private void UnregisterNetcodeHandlers()
        {
            audioSyncedClients.Clear();
            IsHostSyncedPlaybackActive = false;

            if (!isRegisteredWithNetcode)
            {
                return;
            }

            isRegisteredWithNetcode = false;
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                return;
            }

            if (isHostingSession)
            {
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
                nm.CustomMessagingManager?.UnregisterNamedMessageHandler(REQUEST_CONFIG_MSG);
                nm.CustomMessagingManager?.UnregisterNamedMessageHandler(UPLOAD_CLIP_MSG);
            }
            else
            {
                nm.CustomMessagingManager?.UnregisterNamedMessageHandler(SYNC_CONFIG_MSG);
                nm.CustomMessagingManager?.UnregisterNamedMessageHandler(PLAY_AUDIO_MSG);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || clientId == nm.LocalClientId)
            {
                return;
            }

            SendConfigToClient(nm, clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            audioSyncedClients.Remove(clientId);
        }

        private void OnClientRequestedConfig(ulong senderClientId, FastBufferReader reader)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                return;
            }

            byte clientProtocol = 1;
            if (reader.TryBeginRead(1))
            {
                reader.ReadValueSafe(out clientProtocol);
            }

            if (clientProtocol >= PROTOCOL_VERSION && senderClientId != NetworkManager.ServerClientId)
            {
                if (audioSyncedClients.Add(senderClientId))
                {
                    SkinwalkerLogger.Log($"Client {senderClientId} registered for synced voice playback (protocol v{clientProtocol}).");
                }
            }

            SendConfigToClient(nm, senderClientId);
        }

        private void RequestConfigFromHost(NetworkManager nm)
        {
            try
            {
                using FastBufferWriter writer = new(4, Allocator.Temp);
                writer.WriteValueSafe(PROTOCOL_VERSION);
                nm.CustomMessagingManager.SendNamedMessage(REQUEST_CONFIG_MSG, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                SkinwalkerLogger.Log($"Client requested Skinwalker config from host (protocol v{PROTOCOL_VERSION}).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to request Skinwalker config from host: {ex.Message}");
            }
        }

        private void SendConfigToClient(NetworkManager nm, ulong clientId)
        {
            try
            {
                using FastBufferWriter writer = new(2048, Allocator.Temp, 65536);
                writer.WriteValueSafe(VoiceLineFrequency);
                writer.WriteValueSafe(InsideModdedEnemies);
                writer.WriteValueSafe(OutsideModdedEnemies);
                writer.WriteValueSafe(DayTimeModdedEnemies);
                writer.WriteValueSafe(NightTimeModdedEnemies);
                writer.WriteValueSafe(UnspecifiedModdedEnemies);
                writer.WriteValueSafe(ModdedEnemiesWhitelistRaw ?? "");
                writer.WriteValueSafe(ModdedEnemiesBlacklistRaw ?? "");
                writer.WriteValueSafe(EnemyEnabledDict.Count);

                foreach (KeyValuePair<Type, bool> kvp in EnemyEnabledDict)
                {
                    writer.WriteValueSafe(kvp.Key.Name);
                    writer.WriteValueSafe(kvp.Value);
                }

                // Trailing v2 field (safely ignored by v2.1.5 clients)
                writer.WriteValueSafe(SyncVoicePlayback);

                nm.CustomMessagingManager.SendNamedMessage(SYNC_CONFIG_MSG, clientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
                SkinwalkerLogger.Log($"Sent Skinwalker config to client {clientId} (SyncVoicePlayback={SyncVoicePlayback}).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to send Skinwalker config to client {clientId}: {ex.Message}");
            }
        }

        private void OnHostConfigReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (senderClientId != NetworkManager.ServerClientId)
            {
                return;
            }

            try
            {
                reader.ReadValueSafe(out float frequency);
                reader.ReadValueSafe(out bool inside);
                reader.ReadValueSafe(out bool outside);
                reader.ReadValueSafe(out bool daytime);
                reader.ReadValueSafe(out bool nighttime);
                reader.ReadValueSafe(out bool unspecified);
                reader.ReadValueSafe(out string whitelistRaw);
                reader.ReadValueSafe(out string blacklistRaw);
                reader.ReadValueSafe(out int enemyCount);

                if (enemyCount < 0 || enemyCount > 512)
                {
                    SkinwalkerLogger.LogWarning($"Ignored Skinwalker config sync with invalid enemyCount={enemyCount}.");
                    return;
                }

                VoiceLineFrequency = frequency;
                InsideModdedEnemies = inside;
                OutsideModdedEnemies = outside;
                DayTimeModdedEnemies = daytime;
                NightTimeModdedEnemies = nighttime;
                UnspecifiedModdedEnemies = unspecified;
                ModdedEnemiesWhitelistRaw = whitelistRaw ?? "";
                ModdedEnemiesBlacklistRaw = blacklistRaw ?? "";
                ModdedEnemiesWhitelist = SkinwalkerConfig.ParseEnemyNameList(ModdedEnemiesWhitelistRaw);
                ModdedEnemiesBlacklist = SkinwalkerConfig.ParseEnemyNameList(ModdedEnemiesBlacklistRaw);

                Dictionary<string, Type> typeByName = new(SkinwalkerConfig.EnemyEntries.Count);
                foreach (Type enemyType in SkinwalkerConfig.EnemyEntries.Keys)
                {
                    typeByName[enemyType.Name] = enemyType;
                }

                for (int i = 0; i < enemyCount; i++)
                {
                    reader.ReadValueSafe(out string typeName);
                    reader.ReadValueSafe(out bool enabled);

                    if (typeByName.TryGetValue(typeName, out Type enemyType))
                    {
                        EnemyEnabledDict[enemyType] = enabled;
                    }
                }

                bool hostSyncPlayback = false;
                if (reader.TryBeginRead(1))
                {
                    reader.ReadValueSafe(out hostSyncPlayback);
                }

                SyncVoicePlayback = hostSyncPlayback;
                IsHostSyncedPlaybackActive = hostSyncPlayback;

                SkinwalkerLogger.Log(
                    $"Received Skinwalker config from host (Frequency={VoiceLineFrequency}, SyncedEnemies={enemyCount}, HostSyncedPlayback={IsHostSyncedPlaybackActive}).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to parse host Skinwalker config: {ex.Message}");
            }
        }

        public bool HasAnySyncedClientInRange(Vector3 position, float maxDist, ulong? onlyTargetClientId = null)
        {
            if (!isHostingSession || !IsHostSyncedPlaybackActive || audioSyncedClients.Count == 0)
            {
                return false;
            }

            List<ulong> targets = CollectTargetClients(position, maxDist + REMOTE_RANGE_MARGIN, onlyTargetClientId);
            return targets.Count > 0;
        }

        private List<ulong> CollectTargetClients(Vector3 position, float maxDist, ulong? onlyTargetClientId)
        {
            reusableTargetClients.Clear();
            if (audioSyncedClients.Count == 0)
            {
                return reusableTargetClients;
            }

            if (onlyTargetClientId.HasValue)
            {
                if (audioSyncedClients.Contains(onlyTargetClientId.Value))
                {
                    reusableTargetClients.Add(onlyTargetClientId.Value);
                }
                return reusableTargetClients;
            }

            PlayerControllerB[] players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;

            foreach (ulong clientId in audioSyncedClients)
            {
                PlayerControllerB matched = FindPlayerByClientId(players, clientId);
                if (matched == null || matched.isPlayerDead || Vector3.Distance(matched.transform.position, position) <= maxDist)
                {
                    reusableTargetClients.Add(clientId);
                }
            }

            return reusableTargetClients;
        }

        private static PlayerControllerB FindPlayerByClientId(PlayerControllerB[] players, ulong clientId)
        {
            if (players == null)
            {
                return null;
            }

            for (int i = 0; i < players.Length; i++)
            {
                PlayerControllerB player = players[i];
                if (player != null && (player.isPlayerControlled || player.isPlayerDead) && player.actualClientId == clientId)
                {
                    return player;
                }
            }

            return null;
        }

        public void BroadcastEnemyVoiceClip(EnemyAI ai, AudioClip clip, float maxDist, ulong? onlyTargetClientId = null)
        {
            if (!isHostingSession || !IsHostSyncedPlaybackActive || audioSyncedClients.Count == 0 ||
                ai == null || ai.NetworkObject == null || !ai.NetworkObject.IsSpawned || clip == null)
            {
                return;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                return;
            }

            List<ulong> targets = CollectTargetClients(ai.transform.position, maxDist + REMOTE_RANGE_MARGIN, onlyTargetClientId);
            if (targets.Count == 0)
            {
                return;
            }

            if (!VoiceAudioCodec.TryEncodeClip(clip, out EncodedVoiceClip encoded))
            {
                return;
            }

            int initialSize = (encoded.Data != null ? encoded.Data.Length : 0) + 64;
            FastBufferWriter writer = new(initialSize, Allocator.Temp, 65536);
            try
            {
                writer.WriteValueSafe(ai.NetworkObjectId);
                VoiceAudioCodec.WriteTo(ref writer, in encoded);
                nm.CustomMessagingManager.SendNamedMessage(PLAY_AUDIO_MSG, targets, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to broadcast synced voice clip for enemy {ai.name}: {ex.Message}");
            }
            finally
            {
                writer.Dispose();
            }
        }

        private void OnPlayAudioReceived(ulong senderClientId, FastBufferReader reader)
        {
            if (senderClientId != NetworkManager.ServerClientId || isHostingSession || !IsHostSyncedPlaybackActive)
            {
                return;
            }

            try
            {
                if (!reader.TryBeginRead(sizeof(ulong)))
                {
                    return;
                }

                reader.ReadValueSafe(out ulong enemyNetId);
                if (!VoiceAudioCodec.TryReadFrom(ref reader, out EncodedVoiceClip encoded))
                {
                    return;
                }

                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.SpawnManager == null ||
                    !nm.SpawnManager.SpawnedObjects.TryGetValue(enemyNetId, out NetworkObject netObj) ||
                    netObj == null)
                {
                    return;
                }

                EnemyAI ai = netObj.GetComponent<EnemyAI>();
                if (ai == null || ai.isEnemyDead || ai.creatureVoice == null)
                {
                    return;
                }

                if (ai is DressGirlAI girlAi)
                {
                    if (StartOfRound.Instance == null ||
                        StartOfRound.Instance.localPlayerController == null ||
                        girlAi.hauntingPlayer != StartOfRound.Instance.localPlayerController)
                    {
                        return;
                    }
                }

                if (!VoiceAudioCodec.TryDecodeToAudioClip(in encoded, "SkinwalkerSyncedVoice", out AudioClip clip) || clip == null)
                {
                    return;
                }

                ai.creatureVoice.PlayOneShot(clip);
                SkinwalkerModPersistent.Instance?.ScheduleDestroyAfterPlayback(clip);
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to handle synced voice playback message: {ex.Message}");
            }
        }

        public bool TryUploadRecordedClipToHost(AudioClip clip)
        {
            if (isHostingSession || !IsHostSyncedPlaybackActive || clip == null)
            {
                return true;
            }

            if (Time.realtimeSinceStartup < nextClientUploadTime)
            {
                return false;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                return true;
            }

            if (!VoiceAudioCodec.TryEncodeClip(clip, out EncodedVoiceClip encoded))
            {
                return true;
            }

            int initialSize = (encoded.Data != null ? encoded.Data.Length : 0) + 64;
            FastBufferWriter writer = new(initialSize, Allocator.Temp, 65536);
            try
            {
                VoiceAudioCodec.WriteTo(ref writer, in encoded);
                nm.CustomMessagingManager.SendNamedMessage(UPLOAD_CLIP_MSG, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
                nextClientUploadTime = Time.realtimeSinceStartup + CLIENT_UPLOAD_COOLDOWN + UnityEngine.Random.Range(0f, 4f);
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to upload recorded voice clip to host: {ex.Message}");
            }
            finally
            {
                writer.Dispose();
            }

            return true;
        }

        private void OnClientUploadedClip(ulong senderClientId, FastBufferReader reader)
        {
            if (!isHostingSession || !IsHostSyncedPlaybackActive || !audioSyncedClients.Contains(senderClientId))
            {
                return;
            }

            if (Time.realtimeSinceStartup < nextHostAcceptUploadTime ||
                SkinwalkerModPersistent.Instance == null ||
                !SkinwalkerModPersistent.Instance.CanAcceptSyncedClip())
            {
                return;
            }

            try
            {
                if (!VoiceAudioCodec.TryReadFrom(ref reader, out EncodedVoiceClip encoded))
                {
                    return;
                }

                if (!VoiceAudioCodec.TryDecodeToAudioClip(in encoded, "SkinwalkerClientVoice", out AudioClip clip) || clip == null)
                {
                    return;
                }

                SkinwalkerModPersistent.Instance.AddSyncedRecordedClip(clip);
                nextHostAcceptUploadTime = Time.realtimeSinceStartup + HOST_ACCEPT_UPLOAD_INTERVAL;
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to decode client-contributed voice clip from {senderClientId}: {ex.Message}");
            }
        }
    }
}
