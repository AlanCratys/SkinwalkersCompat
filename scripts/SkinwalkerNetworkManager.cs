namespace SkinwalkersCompat
{
    using BepInEx.Configuration;
    using GameNetcodeStuff;
    using System;
    using System.Collections.Generic;
    using Unity.Collections;
    using Unity.Netcode;
    using UnityEngine;

    public class SkinwalkerNetworkManager : MonoBehaviour
    {
        internal const byte PROTOCOL_VERSION = 4;
        internal const byte HIGH_QUALITY_MIN_PROTOCOL = 3;
        internal const byte UPLOAD_SPEAKER_TAG = 0xA4;
        private const int MAX_WRITER_BYTES = 327680;
        private const string SYNC_CONFIG_MSG = "SkinwalkersCompat_SyncConfig";
        private const string REQUEST_CONFIG_MSG = "SkinwalkersCompat_RequestConfig";
        private const string PLAY_AUDIO_MSG = "SkinwalkersCompat_PlayAudio";
        private const string UPLOAD_CLIP_MSG = "SkinwalkersCompat_UploadClip";
        private const float CLIENT_UPLOAD_COOLDOWN = 10f;
        private const float OTHER_SPEAKER_UPLOAD_COOLDOWN = 45f;
        private const float HOST_PER_CLIENT_UPLOAD_INTERVAL = 7f;
        private const float HOST_GLOBAL_UPLOAD_BURST_INTERVAL = 1.5f;
        private const float REMOTE_RANGE_MARGIN_LEGACY = 25f;
        private const float REMOTE_RANGE_MARGIN_DYNAMIC = 15f;
        private const float HOST_CONFIG_RELOAD_DEBOUNCE = 0.35f;

        public Dictionary<Type, bool> EnemyEnabledDict { get; } = new();
        public bool InsideModdedEnemies { get; private set; }
        public bool OutsideModdedEnemies { get; private set; }
        public bool DayTimeModdedEnemies { get; private set; }
        public bool NightTimeModdedEnemies { get; private set; }
        public bool UnspecifiedModdedEnemies { get; private set; }
        public float VoiceLineFrequency { get; private set; }
        public bool SyncVoicePlayback { get; private set; }
        public bool SyncWithHost { get; private set; } = SkinwalkerConfig.DEFAULT_SYNC_WITH_HOST;
        public string ModdedEnemiesWhitelistRaw { get; private set; } = "";
        public string ModdedEnemiesBlacklistRaw { get; private set; } = "";
        public HashSet<string> ModdedEnemiesWhitelist { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ModdedEnemiesBlacklist { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsHostSession => isHostingSession;
        public bool IsHostSyncedPlaybackActive { get; private set; }
        public bool HasAudioSyncedClients => isHostingSession && clientProtocols.Count > 0;

        public static SkinwalkerNetworkManager Instance { get; private set; }

        private readonly Dictionary<ulong, byte> clientProtocols = new();
        private readonly Dictionary<ulong, float> nextAcceptUploadByClient = new();
        private readonly List<ulong> reusableTargetClients = new();
        private readonly List<ulong> reusableHqTargets = new();
        private readonly List<ulong> reusableLegacyTargets = new();
        private byte hostProtocolVersion = 2;
        private bool isRegisteredWithNetcode;
        private NetworkManager registeredManager;
        private bool isHostingSession;
        private float nextClientUploadTime;
        private float nextOtherSpeakerUploadTime;
        private float nextHostGlobalUploadBurstTime;
        private bool hostConfigDirty;
        private float hostConfigReloadAt;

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

            if (SkinwalkerConfig.SyncWithHost != null)
            {
                SkinwalkerConfig.SyncWithHost.SettingChanged += OnSyncWithHostChanged;
            }

            if (SkinwalkerConfig.BoundConfigFile != null)
            {
                SkinwalkerConfig.BoundConfigFile.SettingChanged += OnBoundConfigSettingChanged;
            }

            LoadLocalConfig(log: false);
        }

        private void Update()
        {
            if (!hostConfigDirty || Time.realtimeSinceStartup < hostConfigReloadAt)
            {
                return;
            }

            hostConfigDirty = false;
            if (isHostingSession)
            {
                ApplyHostHotConfigReload();
            }
            else if (!IsHostSyncedPlaybackActive)
            {
                LoadLocalConfig(log: true);
                SkinwalkerBehaviour.NotifyConfigChanged();
                SkinwalkerModPersistent.Instance?.NotifyConfigChanged();
            }
        }

        internal static bool ShouldUseHighQualityCodec(byte peerProtocol)
        {
            return peerProtocol >= HIGH_QUALITY_MIN_PROTOCOL;
        }

        internal static bool ShouldAttachUploadSpeakerTag(byte hostProtocol, ulong speakerClientId)
        {
            return hostProtocol >= PROTOCOL_VERSION && speakerClientId != ulong.MaxValue;
        }

        internal static void WriteUploadSpeakerTag(ref FastBufferWriter writer, ulong speakerClientId)
        {
            writer.WriteValueSafe(UPLOAD_SPEAKER_TAG);
            writer.WriteValueSafe(speakerClientId);
        }

        internal static bool TryReadUploadSpeakerTag(ref FastBufferReader reader, out ulong speakerClientId)
        {
            speakerClientId = ulong.MaxValue;
            if (!reader.TryBeginRead(1 + sizeof(ulong)))
            {
                return false;
            }

            reader.ReadValueSafe(out byte tag);
            reader.ReadValueSafe(out ulong parsedClientId);
            if (tag != UPLOAD_SPEAKER_TAG || parsedClientId == ulong.MaxValue)
            {
                return false;
            }

            speakerClientId = parsedClientId;
            return true;
        }

        internal static bool CanAcceptClientUpload(
            Dictionary<ulong, float> perClientNextAllowed,
            ulong senderClientId,
            float nowRealtime,
            float globalNextAllowed,
            float perClientInterval,
            float globalBurstInterval,
            out float updatedGlobalNextAllowed)
        {
            updatedGlobalNextAllowed = globalNextAllowed;
            if (nowRealtime < globalNextAllowed)
            {
                return false;
            }

            if (perClientNextAllowed != null &&
                perClientNextAllowed.TryGetValue(senderClientId, out float nextAllowed) &&
                nowRealtime < nextAllowed)
            {
                return false;
            }

            if (perClientNextAllowed != null)
            {
                perClientNextAllowed[senderClientId] = nowRealtime + perClientInterval;
            }

            updatedGlobalNextAllowed = nowRealtime + globalBurstInterval;
            return true;
        }

        internal static bool IsClientSyncConfigured()
        {
            return SkinwalkerConfig.SyncWithHost == null || SkinwalkerConfig.SyncWithHost.Value;
        }

        internal static bool ShouldApplyHostConfig(bool isHosting, bool syncWithHost)
        {
            return !isHosting && syncWithHost;
        }

        internal static bool ShouldAcceptSyncedPlayback(bool isHosting, bool syncWithHost, bool hostSyncedActive)
        {
            return !isHosting && syncWithHost && hostSyncedActive;
        }

        internal static bool ShouldUploadToHost(bool isHosting, bool syncWithHost, bool hostSyncedActive)
        {
            return !isHosting && syncWithHost && hostSyncedActive;
        }

        internal static bool HandleClientProtocolRegistration(Dictionary<ulong, byte> protocols, ulong senderClientId, ulong serverClientId, byte clientProtocol, out bool optedOut)
        {
            optedOut = false;
            if (clientProtocol == 0)
            {
                protocols.Remove(senderClientId);
                optedOut = true;
                return false;
            }

            if (clientProtocol >= 2 && senderClientId != serverClientId)
            {
                bool changed = !protocols.TryGetValue(senderClientId, out byte prev) || prev != clientProtocol;
                protocols[senderClientId] = clientProtocol;
                return changed;
            }

            return false;
        }

        public void InitializeForLobby()
        {
            UnregisterNetcodeHandlers();
            LoadLocalConfig(log: true);
            RegisterNetcodeHandlers();
        }

        public void CleanupForMenu()
        {
            UnregisterNetcodeHandlers();
            LoadLocalConfig(log: false);
            if (SkinwalkerModPersistent.Instance != null)
            {
                SkinwalkerModPersistent.Instance.ClearCache();
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (SkinwalkerConfig.SyncWithHost != null)
            {
                SkinwalkerConfig.SyncWithHost.SettingChanged -= OnSyncWithHostChanged;
            }
            if (SkinwalkerConfig.BoundConfigFile != null)
            {
                SkinwalkerConfig.BoundConfigFile.SettingChanged -= OnBoundConfigSettingChanged;
            }

            UnregisterNetcodeHandlers();

            if (SkinwalkerModPersistent.Instance != null)
            {
                SkinwalkerModPersistent.Instance.ClearCache();
            }

            Instance = null;
        }

        private void OnBoundConfigSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if ((!isHostingSession && IsHostSyncedPlaybackActive) || e?.ChangedSetting?.Definition == null)
            {
                return;
            }

            string section = e.ChangedSetting.Definition.Section;
            string key = e.ChangedSetting.Definition.Key;
            bool affectsSyncedState =
                string.Equals(section, "Monster Voices", StringComparison.Ordinal) ||
                (string.Equals(section, "Voice Settings", StringComparison.Ordinal) &&
                 (string.Equals(key, "Voice Line Frequency", StringComparison.Ordinal) ||
                  string.Equals(key, "Sync Voice Playback", StringComparison.Ordinal)));

            if (!affectsSyncedState)
            {
                return;
            }

            hostConfigDirty = true;
            hostConfigReloadAt = Time.realtimeSinceStartup + HOST_CONFIG_RELOAD_DEBOUNCE;
        }

        private void ApplyHostHotConfigReload()
        {
            LoadLocalConfig(log: true);
            IsHostSyncedPlaybackActive = SyncVoicePlayback;
            SkinwalkerBehaviour.NotifyConfigChanged();
            SkinwalkerModPersistent.Instance?.NotifyConfigChanged();

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || clientProtocols.Count == 0)
            {
                return;
            }

            foreach (ulong clientId in clientProtocols.Keys)
            {
                SendConfigToClient(nm, clientId);
            }
        }

        private void LoadLocalConfig(bool log = true)
        {
            VoiceLineFrequency = SkinwalkerConfig.VoiceLineFrequency.Value;
            SyncVoicePlayback = SkinwalkerConfig.SyncVoicePlayback.Value;
            SyncWithHost = IsClientSyncConfigured();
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

            if (log)
            {
                SkinwalkerLogger.Log($"Loaded local Skinwalker config (Frequency={VoiceLineFrequency}, SyncVoicePlayback={SyncVoicePlayback}, SyncWithHost={SyncWithHost}, Enemies={EnemyEnabledDict.Count})");
            }
        }

        private void RegisterNetcodeHandlers()
        {
            clientProtocols.Clear();
            nextAcceptUploadByClient.Clear();
            nextHostGlobalUploadBurstTime = 0f;
            hostConfigDirty = false;
            hostProtocolVersion = 2;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                SkinwalkerLogger.LogWarning("NetworkManager not ready; using local config and local playback only.");
                return;
            }

            registeredManager = nm;
            isHostingSession = nm.IsServer || nm.IsHost || (GameNetworkManager.Instance != null && GameNetworkManager.Instance.isHostingGame);

            if (isHostingSession)
            {
                IsHostSyncedPlaybackActive = SyncVoicePlayback;
                nm.CustomMessagingManager.RegisterNamedMessageHandler(REQUEST_CONFIG_MSG, OnClientRequestedConfig);
                nm.CustomMessagingManager.RegisterNamedMessageHandler(UPLOAD_CLIP_MSG, OnClientUploadedClip);
                nm.OnClientDisconnectCallback += OnClientDisconnected;
                isRegisteredWithNetcode = true;
                SkinwalkerLogger.Log($"Host registered Skinwalker sync handlers (SyncVoicePlayback={SyncVoicePlayback}, protocol v{PROTOCOL_VERSION}).");
            }
            else if (nm.IsClient)
            {
                IsHostSyncedPlaybackActive = false;
                SyncWithHost = IsClientSyncConfigured();
                if (!SyncWithHost)
                {
                    isRegisteredWithNetcode = false;
                    SkinwalkerLogger.Log("Client SyncWithHost is disabled; keeping local config and local playback only.");
                    return;
                }

                nextClientUploadTime = Time.realtimeSinceStartup + UnityEngine.Random.Range(3f, 8f);
                nextOtherSpeakerUploadTime = nextClientUploadTime + 12f;
                nm.CustomMessagingManager.RegisterNamedMessageHandler(SYNC_CONFIG_MSG, OnHostConfigReceived);
                nm.CustomMessagingManager.RegisterNamedMessageHandler(PLAY_AUDIO_MSG, OnPlayAudioReceived);
                isRegisteredWithNetcode = true;
                RequestConfigFromHost(nm);
            }
        }

        private void UnregisterNetcodeHandlers()
        {
            clientProtocols.Clear();
            nextAcceptUploadByClient.Clear();
            IsHostSyncedPlaybackActive = false;
            hostConfigDirty = false;
            hostProtocolVersion = 2;
            nextClientUploadTime = 0f;
            nextOtherSpeakerUploadTime = 0f;
            nextHostGlobalUploadBurstTime = 0f;

            bool wasRegistered = isRegisteredWithNetcode;
            bool wasHosting = isHostingSession;
            NetworkManager nm = registeredManager;

            isRegisteredWithNetcode = false;
            registeredManager = null;
            isHostingSession = false;

            if (!wasRegistered || nm == null)
            {
                return;
            }

            if (wasHosting)
            {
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

        private void OnSyncWithHostChanged(object sender, EventArgs e)
        {
            SyncWithHost = IsClientSyncConfigured();
            if (isHostingSession || registeredManager == null || !registeredManager.IsClient || registeredManager.CustomMessagingManager == null)
            {
                return;
            }

            if (!SyncWithHost)
            {
                if (isRegisteredWithNetcode)
                {
                    SendOptOutToHost(registeredManager);
                    registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler(SYNC_CONFIG_MSG);
                    registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler(PLAY_AUDIO_MSG);
                    isRegisteredWithNetcode = false;
                }

                LoadLocalConfig();
                SkinwalkerBehaviour.NotifyConfigChanged();
                SkinwalkerModPersistent.Instance?.NotifyConfigChanged();
                SkinwalkerLogger.Log("Client disabled SyncWithHost; switched to local config and local playback.");
            }
            else if (!isRegisteredWithNetcode)
            {
                nextClientUploadTime = Time.realtimeSinceStartup + UnityEngine.Random.Range(3f, 8f);
                nextOtherSpeakerUploadTime = nextClientUploadTime + 12f;
                registeredManager.CustomMessagingManager.RegisterNamedMessageHandler(SYNC_CONFIG_MSG, OnHostConfigReceived);
                registeredManager.CustomMessagingManager.RegisterNamedMessageHandler(PLAY_AUDIO_MSG, OnPlayAudioReceived);
                isRegisteredWithNetcode = true;
                RequestConfigFromHost(registeredManager);
                SkinwalkerLogger.Log("Client enabled SyncWithHost; requesting sync config from host.");
            }
        }

        private static void SendOptOutToHost(NetworkManager nm)
        {
            try
            {
                using FastBufferWriter writer = new(4, Allocator.Temp);
                writer.WriteValueSafe((byte)0);
                nm.CustomMessagingManager.SendNamedMessage(REQUEST_CONFIG_MSG, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to notify host of Skinwalker sync opt-out: {ex.Message}");
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            clientProtocols.Remove(clientId);
            nextAcceptUploadByClient.Remove(clientId);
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

            bool added = HandleClientProtocolRegistration(clientProtocols, senderClientId, NetworkManager.ServerClientId, clientProtocol, out bool optedOut);
            if (optedOut)
            {
                SkinwalkerLogger.Log($"Client {senderClientId} opted out of synced voice playback.");
                return;
            }

            if (added)
            {
                SkinwalkerLogger.Log($"Client {senderClientId} registered for synced voice playback (protocol v{clientProtocol}).");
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
                // Trailing v3 field (safely ignored by v2 clients)
                writer.WriteValueSafe(PROTOCOL_VERSION);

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
            if (senderClientId != NetworkManager.ServerClientId || !ShouldApplyHostConfig(isHostingSession, IsClientSyncConfigured()))
            {
                if (!isHostingSession)
                {
                    IsHostSyncedPlaybackActive = false;
                }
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

                var updates = new Dictionary<Type, bool>();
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
                        updates[enemyType] = enabled;
                    }
                }

                bool hostSyncPlayback = false;
                if (reader.TryBeginRead(1))
                {
                    reader.ReadValueSafe(out hostSyncPlayback);
                }

                byte receivedHostProto = 2;
                if (reader.TryBeginRead(1))
                {
                    reader.ReadValueSafe(out receivedHostProto);
                }
                // Commit only after the entire config was read, including the optional v3 suffix.
                if (!ShouldApplyHostConfig(isHostingSession, IsClientSyncConfigured()))
                {
                    IsHostSyncedPlaybackActive = false;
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

                foreach (var update in updates) EnemyEnabledDict[update.Key] = update.Value;
                hostProtocolVersion = receivedHostProto;

                SyncVoicePlayback = hostSyncPlayback;
                IsHostSyncedPlaybackActive = hostSyncPlayback;
                SkinwalkerBehaviour.NotifyConfigChanged();
                SkinwalkerModPersistent.Instance?.NotifyConfigChanged();

                SkinwalkerLogger.Log(
                    $"Received Skinwalker config from host (Frequency={VoiceLineFrequency}, SyncedEnemies={enemyCount}, HostSyncedPlayback={IsHostSyncedPlaybackActive}, HostProto=v{hostProtocolVersion}).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to parse host Skinwalker config: {ex.Message}");
            }
        }

        public bool HasAnySyncedClientInRange(Vector3 position, float maxDist, ulong? onlyTargetClientId = null)
        {
            if (!isHostingSession || !IsHostSyncedPlaybackActive || clientProtocols.Count == 0)
            {
                return false;
            }

            List<ulong> targets = CollectTargetClients(position, maxDist, onlyTargetClientId);
            return targets.Count > 0;
        }

        private List<ulong> CollectTargetClients(Vector3 position, float maxDist, ulong? onlyTargetClientId)
        {
            reusableTargetClients.Clear();
            if (clientProtocols.Count == 0)
            {
                return reusableTargetClients;
            }

            if (onlyTargetClientId.HasValue)
            {
                if (clientProtocols.ContainsKey(onlyTargetClientId.Value))
                {
                    reusableTargetClients.Add(onlyTargetClientId.Value);
                }
                return reusableTargetClients;
            }

            bool dynamicRange = SkinwalkerConfig.DynamicVoiceBroadcastRange == null ||
                                SkinwalkerConfig.DynamicVoiceBroadcastRange.Value;
            float effectiveDist = maxDist + (dynamicRange ? REMOTE_RANGE_MARGIN_DYNAMIC : REMOTE_RANGE_MARGIN_LEGACY);
            PlayerControllerB[] players = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;

            foreach (ulong clientId in clientProtocols.Keys)
            {
                PlayerControllerB matched = FindPlayerByClientId(players, clientId);
                if (matched == null)
                {
                    reusableTargetClients.Add(clientId);
                    continue;
                }

                if (matched.isPlayerDead)
                {
                    if (!dynamicRange || matched.spectatedPlayerScript == null || matched.spectatedPlayerScript.isPlayerDead)
                    {
                        reusableTargetClients.Add(clientId);
                    }
                    else if (Vector3.Distance(matched.spectatedPlayerScript.transform.position, position) <= effectiveDist)
                    {
                        reusableTargetClients.Add(clientId);
                    }
                    continue;
                }

                if (Vector3.Distance(matched.transform.position, position) <= effectiveDist)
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

        internal static void PartitionTargetsByProtocol(
            List<ulong> targets,
            Dictionary<ulong, byte> protocols,
            List<ulong> hqTargets,
            List<ulong> legacyTargets)
        {
            hqTargets.Clear();
            legacyTargets.Clear();

            if (targets == null || protocols == null)
            {
                return;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                ulong cid = targets[i];
                if (protocols.TryGetValue(cid, out byte proto) && ShouldUseHighQualityCodec(proto))
                {
                    hqTargets.Add(cid);
                }
                else
                {
                    legacyTargets.Add(cid);
                }
            }
        }

        public void BroadcastEnemyVoiceClip(EnemyAI ai, AudioClip clip, float maxDist, ulong? onlyTargetClientId = null)
        {
            if (!isHostingSession || !IsHostSyncedPlaybackActive || clientProtocols.Count == 0 ||
                ai == null || ai.NetworkObject == null || !ai.NetworkObject.IsSpawned || clip == null)
            {
                return;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                return;
            }

            List<ulong> targets = CollectTargetClients(ai.transform.position, maxDist, onlyTargetClientId);
            if (targets.Count == 0)
            {
                return;
            }

            PartitionTargetsByProtocol(targets, clientProtocols, reusableHqTargets, reusableLegacyTargets);

            if (reusableHqTargets.Count > 0)
            {
                bool preferOpus = SkinwalkerConfig.UseOpusSyncCodec == null || SkinwalkerConfig.UseOpusSyncCodec.Value;
                int bitrate = SkinwalkerConfig.SyncOpusBitrate != null
                    ? SkinwalkerConfig.SyncOpusBitrate.Value
                    : VoiceAudioCodec.DEFAULT_OPUS_BITRATE;

                EncodedVoiceClip v3Encoded = default;
                bool encodedOk = preferOpus && VoiceAudioCodec.TryEncodeClipOpus(clip, bitrate, out v3Encoded);
                if (!encodedOk)
                {
                    encodedOk = VoiceAudioCodec.TryEncodeClipHighQuality(clip, SkinwalkerConfig.SyncAudioSampleRate.Value, out v3Encoded);
                }

                if (encodedOk)
                {
                    SendEncodedPlayAudio(nm, ai, reusableHqTargets, in v3Encoded);
                }
                else
                {
                    reusableLegacyTargets.AddRange(reusableHqTargets);
                }
            }

            if (reusableLegacyTargets.Count > 0 &&
                VoiceAudioCodec.TryEncodeClipLegacy(clip, out EncodedVoiceClip legacyEncoded))
            {
                SendEncodedPlayAudio(nm, ai, reusableLegacyTargets, in legacyEncoded);
            }
        }

        private static void SendEncodedPlayAudio(NetworkManager nm, EnemyAI ai, List<ulong> targets, in EncodedVoiceClip encoded)
        {
            int initialSize = (encoded.Data != null ? encoded.Data.Length : 0) + 64;
            int maxSize = Math.Max(initialSize + 64, MAX_WRITER_BYTES);
            FastBufferWriter writer = new(initialSize, Allocator.Temp, maxSize);
            try
            {
                writer.WriteValueSafe(ai.NetworkObjectId);
                VoiceAudioCodec.WriteTo(ref writer, in encoded);
                nm.CustomMessagingManager.SendNamedMessage(PLAY_AUDIO_MSG, targets, writer, NetworkDelivery.ReliableFragmentedSequenced);
                SkinwalkerLogger.LogVerbose($"Synced voice broadcast: enemy={ai.name} codec={encoded.Codec} rate={encoded.SampleRate} samples={encoded.SampleCount} bytes={encoded.Data?.Length ?? 0} targets={targets.Count}");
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
            if (senderClientId != NetworkManager.ServerClientId ||
                !ShouldAcceptSyncedPlayback(isHostingSession, IsClientSyncConfigured(), IsHostSyncedPlaybackActive))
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
                MaskedPresentation.NotifyVoicePlayback(ai, clip);
                SkinwalkerModPersistent.Instance?.ScheduleDestroyAfterPlayback(clip);
                SkinwalkerLogger.LogVerbose($"Synced voice received & played: enemy={ai.name} codec={encoded.Codec} rate={encoded.SampleRate} samples={encoded.SampleCount} bytes={encoded.Data?.Length ?? 0}");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to handle synced voice playback message: {ex.Message}");
            }
        }

        public bool TryUploadRecordedClipToHost(AudioClip clip)
        {
            return TryUploadRecordedClipToHost(clip, ulong.MaxValue, isHostSpeaker: false);
        }

        public bool TryUploadRecordedClipToHost(AudioClip clip, ulong speakerClientId, bool isHostSpeaker)
        {
            if (!ShouldUploadToHost(isHostingSession, IsClientSyncConfigured(), IsHostSyncedPlaybackActive) || clip == null)
            {
                return true;
            }

            float now = Time.realtimeSinceStartup;
            if (now < nextClientUploadTime)
            {
                return false;
            }

            bool balancedPriority = SkinwalkerConfig.BalancedSpeakerSampling == null ||
                                    SkinwalkerConfig.BalancedSpeakerSampling.Value;
            if (balancedPriority && !isHostSpeaker && now < nextOtherSpeakerUploadTime)
            {
                // Host already captures other teammates locally via Dissonance; save bandwidth and
                // keep the upload window open for the host's own voice.
                return false;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
            {
                return true;
            }

            bool preferOpus = SkinwalkerConfig.UseOpusSyncCodec == null || SkinwalkerConfig.UseOpusSyncCodec.Value;
            int opusBitrate = SkinwalkerConfig.SyncOpusBitrate != null
                ? SkinwalkerConfig.SyncOpusBitrate.Value
                : VoiceAudioCodec.DEFAULT_OPUS_BITRATE;

            EncodedVoiceClip encoded = default;
            bool encodedOk = false;

            if (ShouldUseHighQualityCodec(hostProtocolVersion))
            {
                encodedOk = preferOpus && VoiceAudioCodec.TryEncodeClipOpus(clip, opusBitrate, out encoded);
                if (!encodedOk)
                {
                    encodedOk = VoiceAudioCodec.TryEncodeClipHighQuality(clip, SkinwalkerConfig.SyncAudioSampleRate.Value, out encoded);
                }
            }

            if (!encodedOk)
            {
                encodedOk = VoiceAudioCodec.TryEncodeClipLegacy(clip, out encoded);
            }

            if (!encodedOk)
            {
                return true;
            }

            int initialSize = (encoded.Data != null ? encoded.Data.Length : 0) + 80;
            int maxSize = Math.Max(initialSize + 64, MAX_WRITER_BYTES);
            FastBufferWriter writer = new(initialSize, Allocator.Temp, maxSize);
            try
            {
                VoiceAudioCodec.WriteTo(ref writer, in encoded);
                if (ShouldAttachUploadSpeakerTag(hostProtocolVersion, speakerClientId))
                {
                    WriteUploadSpeakerTag(ref writer, speakerClientId);
                }

                nm.CustomMessagingManager.SendNamedMessage(UPLOAD_CLIP_MSG, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
                nextClientUploadTime = now + CLIENT_UPLOAD_COOLDOWN + UnityEngine.Random.Range(0f, 4f);
                if (!isHostSpeaker)
                {
                    nextOtherSpeakerUploadTime = now + OTHER_SPEAKER_UPLOAD_COOLDOWN + UnityEngine.Random.Range(0f, 10f);
                }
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
            if (!isHostingSession || !IsHostSyncedPlaybackActive || !clientProtocols.ContainsKey(senderClientId))
            {
                return;
            }

            if (SkinwalkerModPersistent.Instance == null)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            if (!CanAcceptClientUpload(
                    nextAcceptUploadByClient,
                    senderClientId,
                    now,
                    nextHostGlobalUploadBurstTime,
                    HOST_PER_CLIENT_UPLOAD_INTERVAL,
                    HOST_GLOBAL_UPLOAD_BURST_INTERVAL,
                    out float updatedGlobalBurst))
            {
                return;
            }

            try
            {
                if (!VoiceAudioCodec.TryReadFrom(ref reader, out EncodedVoiceClip encoded))
                {
                    return;
                }

                string speakerKey = TryReadUploadSpeakerTag(ref reader, out ulong uploadedSpeakerClientId)
                    ? VoiceClipPool<AudioClip>.MakePlayerKey(uploadedSpeakerClientId)
                    : VoiceClipPool<AudioClip>.MakeLegacyUploadKey(senderClientId);

                if (!VoiceAudioCodec.TryDecodeToAudioClip(in encoded, "SkinwalkerClientVoice", out AudioClip clip) || clip == null)
                {
                    return;
                }

                nextHostGlobalUploadBurstTime = updatedGlobalBurst;
                SkinwalkerModPersistent.Instance.AddSyncedRecordedClip(clip, speakerKey);
                SkinwalkerLogger.LogVerbose($"Accepted client-uploaded voice clip from {senderClientId} (key={speakerKey}): codec={encoded.Codec} rate={encoded.SampleRate} samples={encoded.SampleCount} bytes={encoded.Data?.Length ?? 0}");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to decode client-contributed voice clip from {senderClientId}: {ex.Message}");
            }
        }
    }
}
