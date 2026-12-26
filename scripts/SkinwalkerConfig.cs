namespace SkinwalkersCompat
{
    using BepInEx.Configuration;
    using System;
    using System.Collections.Generic;
    using System.Reflection;

    public static class SkinwalkerConfig
    {
        public const float DEFAULT_FOLDER_SCAN_INTERVAL = 8f;
        public const int CUSTOM_SOUND_FREQUENCY_MIN = 0;
        public const int CUSTOM_SOUND_FREQUENCY_MAX = 100;
        public const float DEFAULT_VOICE_FREQUENCY = 1f;
        public const bool DEFAULT_SYNC_VOICE_PLAYBACK = true;
        public const bool DEFAULT_SYNC_WITH_HOST = true;
        public const bool DEFAULT_ENABLE_REALISTIC_MASKED = false;
        public const bool DEFAULT_MASKED_MIMIC_COSMETICS = true;
        public const bool DEFAULT_MASKED_MATCH_SUIT = true;
        public const bool DEFAULT_SHOW_MASKED_PLAYER_NAMES = true;
        public const bool DEFAULT_MASKED_VOICE_HEAD_SCALE = true;
        public const float DEFAULT_MASKED_VOICE_HEAD_SCALE_STRENGTH = 2.5f;
        public const float DEFAULT_MASKED_VOICE_HEAD_SCALE_MAX = 0.8f;
        public const bool DEFAULT_BALANCED_SPEAKER_SAMPLING = true;
        public const float DEFAULT_MIN_VOICE_CLIP_DURATION = 0.65f;
        public const bool DEFAULT_DYNAMIC_VOICE_BROADCAST_RANGE = true;
        public const bool DEFAULT_MATCH_MIMICKED_PLAYER_VOICE = true;
        public const bool DEFAULT_INSIDE_ENEMIES = true;
        public const bool DEFAULT_OUTSIDE_ENEMIES = true;
        public const bool DEFAULT_DAYTIME_ENEMIES = false;
        public const bool DEFAULT_NIGHTTIME_ENEMIES = true;
        public const bool DEFAULT_UNSPECIFIED_ENEMIES = true;

        private const string EXTRA_SETTINGS = "Extra Settings";
        private const string MONSTER_VOICES = "Monster Voices";
        private const string MASKED_MIMICRY = "Masked Mimicry";

        public static ConfigEntry<float> VoiceLineFrequency;
        public static ConfigEntry<bool> SyncVoicePlayback;
        public static ConfigEntry<bool> SyncWithHost;
        public static ConfigEntry<int> SyncAudioSampleRate;
        public static ConfigEntry<bool> InMemoryVoiceCapture;
        public static ConfigEntry<bool> NormalizeRecordedVoices;
        public static ConfigEntry<bool> UseOpusSyncCodec;
        public static ConfigEntry<int> SyncOpusBitrate;
        public static ConfigEntry<bool> BalancedSpeakerSampling;
        public static ConfigEntry<float> MinVoiceClipDuration;
        public static ConfigEntry<bool> DynamicVoiceBroadcastRange;
        public static ConfigEntry<bool> EnableRealisticMasked;
        public static ConfigEntry<bool> MaskedMimicPlayerCosmetics;
        public static ConfigEntry<bool> MaskedMimicMatchSuit;
        public static ConfigEntry<bool> ShowMaskedPlayerNames;
        public static ConfigEntry<bool> MatchMimickedPlayerVoice;
        public static ConfigEntry<bool> MaskedVoiceHeadScale;
        public static ConfigEntry<float> MaskedVoiceHeadScaleStrength;
        public static ConfigEntry<float> MaskedVoiceHeadScaleMax;
        public static ConfigEntry<bool> KeepFilesBetweenSessions;
        public static ConfigEntry<float> TimeForFileCaching;
        public static ConfigEntry<bool> AddCustomFiles;
        public static ConfigEntry<float> CustomSoundFrequency;
        public static ConfigEntry<bool> VerboseVoiceLogging;

        public static Dictionary<Type, EnemyConfigEntry> EnemyEntries = new();
        public static ConfigEntry<bool> InsideModdedEnemies;
        public static ConfigEntry<bool> OutsideModdedEnemies;
        public static ConfigEntry<bool> DayTimeModdedEnemies;
        public static ConfigEntry<bool> NightTimeModdedEnemies;
        public static ConfigEntry<bool> UnspecifiedModdedEnemies;
        public static ConfigEntry<string> ModdedEnemiesWhitelist;
        public static ConfigEntry<string> ModdedEnemiesBlacklist;
        public static ConfigFile BoundConfigFile { get; private set; }

        public static void InitConfig(ConfigFile configFile)
        {
            BoundConfigFile = configFile;
            BuildEnemyEntries(GetAllEnemyTypes());

            GenerateVoiceLineConfig(configFile);
            bool migratedLegacy = GenerateMaskedMimicryConfig(configFile);
            GenerateMonsterVoicesConfig(configFile);
            GenerateModdedMonsterConfig(configFile);
            GenerateExtraConfig(configFile);

            // Persist legacy key migration without ever toggling SaveOnConfigSet = false
            // (setting SaveOnConfigSet = false causes LethalPerformance to permanently blacklist the ConfigFile).
            if (migratedLegacy)
            {
                configFile.Save();
            }
        }

        private static void GenerateVoiceLineConfig(ConfigFile configFile)
        {
            VoiceLineFrequency = configFile.Bind("Voice Settings",
                                                "Voice Line Frequency",
                                                DEFAULT_VOICE_FREQUENCY,
                                                $"{DEFAULT_VOICE_FREQUENCY} is the default, and voice lines will occur every {SkinwalkerBehaviour.PLAY_INTERVAL_MIN} to {SkinwalkerBehaviour.PLAY_INTERVAL_MAX} seconds per enemy." +
                                                $"\nSetting this to 2 means they will occur twice as often, 0.5 means half as often, etc." +
                                                $"\nSetting this to 0 disables the mod." +
                                                $"\n[中文] 怪物模仿语音频率（默认 {DEFAULT_VOICE_FREQUENCY}，每只怪物每 {SkinwalkerBehaviour.PLAY_INTERVAL_MIN}~{SkinwalkerBehaviour.PLAY_INTERVAL_MAX} 秒触发一次）：设为 2 频率翻倍，0.5 减半，0 禁用语音模仿（改为 0 或从 0 恢复需重启游戏生效；联机同步时跟随房主，关闭 Sync With Host 或离线时使用本机值）。");
            SkinwalkerLogger.Log($"VoiceLineFrequency; VALUE LOADED FROM CONFIG: {VoiceLineFrequency.Value}");

            SyncVoicePlayback = configFile.Bind("Voice Settings",
                                                "Sync Voice Playback",
                                                DEFAULT_SYNC_VOICE_PLAYBACK,
                                                "When enabled by the host, all clients running SkinwalkersCompat hear the exact same mimicked voice clip from the same monster at the same time (v3 protocol: prefers 48kHz Opus compression with automatic lossless Delta-PCM fallback, and backward compatibility with v2 clients)." +
                                                "\nIf the host does not have SkinwalkersCompat installed (or sets this to false), clients automatically fall back to client-side local playback." +
                                                "\n[中文] 房主语音同步广播开关（仅房主生效，默认 true）：开启后，所有开启同步的客机会在同一时刻听到同一只怪物说出完全相同的拟声（v3 协议优先使用 48kHz Opus 压缩传输，关闭或不可用时自动回退无损 Delta-PCM，并兼容已发布的 v2 客户端）；关闭后（或房主未安装本 Mod 时），客机自动回退为各自本地播放。");
            SkinwalkerLogger.Log($"SyncVoicePlayback; VALUE LOADED FROM CONFIG: {SyncVoicePlayback.Value}");

            SyncWithHost = configFile.Bind("Voice Settings",
                                           "Sync With Host",
                                           DEFAULT_SYNC_WITH_HOST,
                                           "Client-side option (default true; affects only this client). When enabled and the host has 'Sync Voice Playback' enabled, this client receives host voice/monster settings, uploads recorded clips, and plays host-synced monster voices (automatically falls back to local playback if host disables sync or does not have this mod)." +
                                           "\nWhen set to false, this client stays in local-only mode: keeps local frequency and monster settings, ignores host config and synced voice broadcasts, and does not upload recordings. Does not affect other players." +
                                           "\n[中文] 客机同步房主开关（仅影响本机客户端，默认 true）：开启时若房主也启用了 Sync Voice Playback，则同步房主频率与怪物配置、上传本机录音并收听房主同步拟声（房主关闭或未安装本 Mod 时自动回退为本地播放）；关闭时强制保持纯本地拟声，保留本机频率与怪物配置，退出同步语音上传与播放，且不会因收到房主配置而重新启用，不影响房内其他玩家。修改后即时生效或下次进房生效。");
            SkinwalkerLogger.Log($"SyncWithHost; VALUE LOADED FROM CONFIG: {SyncWithHost.Value}");

            SyncAudioSampleRate = configFile.Bind("Voice Settings",
                                                  "Sync Audio Sample Rate",
                                                  VoiceAudioCodec.DEFAULT_HQ_SAMPLE_RATE,
                                                  new ConfigDescription(
                                                      "Sample rate (Hz) used for v3 lossless Delta-PCM fallback voice transmission (24000 recommended; up to 48000 for original microphone bandwidth).\n[中文] v3 无损 Delta-PCM 回退采样率（Hz，范围 16000~48000，默认 24000 清晰宽带，最高 48000 原音质；在关闭 Opus 或缺少 opus.dll 时生效）。",
                                                      new AcceptableValueRange<int>(16000, 48000)));
            SkinwalkerLogger.Log($"SyncAudioSampleRate; VALUE LOADED FROM CONFIG: {SyncAudioSampleRate.Value}");

            InMemoryVoiceCapture = configFile.Bind("Voice Settings",
                                                   "In-Memory Voice Capture",
                                                   true,
                                                   "Client-side option (default true). Captures decoded teammate voices directly in memory from Dissonance playback without writing temporary .wav files to Dissonance_Diagnostics." +
                                                   "\nAutomatically falls back to legacy disk WAV capture if disabled or if 'Keep Files Between Sessions' is enabled." +
                                                   "\n[中文] 内存直采队友语音（仅本地，默认 true）：直接从 Dissonance 播放管线在内存中截取队友语音，免去 Dissonance_Diagnostics 临时 .wav 磁盘读写与句柄占用；关闭或开启“Keep Files Between Sessions”时自动回退为旧版磁盘录音模式。");
            SkinwalkerLogger.Log($"InMemoryVoiceCapture; VALUE LOADED FROM CONFIG: {InMemoryVoiceCapture.Value}");

            NormalizeRecordedVoices = configFile.Bind("Voice Settings",
                                                      "Normalize Recorded Voices",
                                                      true,
                                                      "Client-side option (default true). Applies lightweight 85 Hz high-pass rumble removal, active-speech RMS loudness normalization, and soft-clip limiting to recorded voices for clearer, more consistent monster mimicry." +
                                                      "\nDoes not modify files inside Custom_Sounds." +
                                                      "\n[中文] 录音样本响度归一与去喷麦（仅本地，默认 true）：对录制的队友语音执行轻量 85 Hz 高通去低频喷麦、有效人声 RMS 响度归一与软限幅防破音，让怪物模仿音量更稳定清晰（不影响 Custom_Sounds 自定义音效）。");
            SkinwalkerLogger.Log($"NormalizeRecordedVoices; VALUE LOADED FROM CONFIG: {NormalizeRecordedVoices.Value}");

            UseOpusSyncCodec = configFile.Bind("Voice Settings",
                                               "Use Opus Sync Codec",
                                               true,
                                               "When enabled (default true), v3 peers compress synced 48 kHz voice clips using the game's built-in Opus codec (~5-11x smaller network packets than lossless Delta-PCM)." +
                                               "\nAutomatically falls back to v3 lossless Delta-PCM if disabled or if native opus.dll is unavailable." +
                                               "\n[中文] 启用内置 Opus 联机同步编码（默认 true）：开启后，v3 协议端之间使用游戏内置 Opus 编码压缩 48 kHz 同步语音，联机包体积可缩小约 5~11 倍并保持清晰宽带音质；关闭或缺少原生 opus.dll 时自动回退为 v3 无损 Delta-PCM。");
            SkinwalkerLogger.Log($"UseOpusSyncCodec; VALUE LOADED FROM CONFIG: {UseOpusSyncCodec.Value}");

            SyncOpusBitrate = configFile.Bind("Voice Settings",
                                              "Sync Opus Bitrate",
                                              VoiceAudioCodec.DEFAULT_OPUS_BITRATE,
                                              new ConfigDescription(
                                                  "Target Opus bitrate in bps for v3 synced voice clips (default 48000 = 48 kbps crisp wideband voice; range 16000-96000).\n[中文] v3 Opus 同步语音目标码率（bps，范围 16000~96000，默认 48000 即 48 kbps 清晰宽带人声；越高细节越足、带宽占用略增，仅在 Use Opus Sync Codec 开启时生效）。",
                                                  new AcceptableValueRange<int>(OpusNativeCodec.MIN_BITRATE, OpusNativeCodec.MAX_BITRATE)));
            SkinwalkerLogger.Log($"SyncOpusBitrate; VALUE LOADED FROM CONFIG: {SyncOpusBitrate.Value}");

            BalancedSpeakerSampling = configFile.Bind("Voice Settings",
                                                      "Balanced Speaker Sampling",
                                                      DEFAULT_BALANCED_SPEAKER_SAMPLING,
                                                      "When enabled (default true), recorded clips are grouped per speaker so monsters pick crewmates evenly instead of letting one talkative/open-mic player dominate the voice pool, and synced clients prioritize uploading the host's own voice.\n[中文] 说话人均衡分桶抽样（默认 true）：按说话人分桶存储并均衡抽样，防止单个话痨或开麦队友霸占拟声池，同时让装有本模组的客机优先上传房主本人的语音，满池时淘汰最话痨队友的旧片段而非丢弃上传。");

            MinVoiceClipDuration = configFile.Bind("Voice Settings",
                                                   "Min Voice Clip Duration",
                                                   DEFAULT_MIN_VOICE_CLIP_DURATION,
                                                   new ConfigDescription(
                                                       "Minimum trimmed duration (seconds) required to keep a recorded teammate voice clip (default 0.65s; range 0.35-2.5s). Filters out brief coughs, keyboard clicks, and mic-toggle pops.\n[中文] 录音最短有效时长（秒，范围 0.35~2.5，默认 0.65）：过滤咳嗽、敲键盘、开关麦等极短杂音碎片，让怪物每次触发拟声更像完整的一句话。",
                                                       new AcceptableValueRange<float>(0.35f, 2.5f)));

            DynamicVoiceBroadcastRange = configFile.Bind("Voice Settings",
                                                         "Dynamic Voice Broadcast Range",
                                                         DEFAULT_DYNAMIC_VOICE_BROADCAST_RANGE,
                                                         "When enabled (default true), scales each monster's playback & sync broadcast radius to its actual creatureVoice.maxDistance (+15 m safety margin, clamped to 25-100 m) and uses the spectated teammate's position for dead spectators. Saves host CPU and bandwidth on distant enemies players cannot hear.\n[中文] 动态语音广播半径（默认 true）：按每只怪物实际的 creatureVoice.maxDistance（+15 米安全余量，限制在 25~100 米）判断听众范围，阵亡观战者按当前观战队友位置判距，省去 50~125 米外听不到的无效 Opus 编码与广播带宽。");
        }

        private static bool GenerateMaskedMimicryConfig(ConfigFile configFile)
        {
            // Read & consume legacy 2.3.3 entries directly from BepInEx's OrphanedEntries without
            // ever writing SaveOnConfigSet = false (which triggers LethalPerformance's AddIgnoredConfigFile blacklist).
            bool migratedLegacy = false;
            bool names = true;
            bool appearance = true;

            if (TryConsumeLegacyBool(configFile, MASKED_MIMICRY, "Show Player Name Above Masked", out bool legacyNames))
            {
                names = legacyNames;
                migratedLegacy = true;
            }

            if (TryConsumeLegacyBool(configFile, MASKED_MIMICRY, "Masked Mimic Player Cosmetics", out bool legacyAppearance))
            {
                appearance = legacyAppearance;
                migratedLegacy = true;
            }

            if (TryConsumeLegacyBool(configFile, MASKED_MIMICRY, "Masked Match Player Suit", out _))
            {
                migratedLegacy = true;
            }

            EnableRealisticMasked = configFile.Bind(MASKED_MIMICRY, "Enable Realistic Masked",
                DEFAULT_ENABLE_REALISTIC_MASKED,
                "Realistic Masked master switch. Local visuals only.\n[中文] 拟真假人总开关。默认关闭，开启后可分别控制名字模拟与外观模拟，仅影响本机画面。");
            ShowMaskedPlayerNames = configFile.Bind(MASKED_MIMICRY, "Name Simulation - 名字模拟",
                names,
                "Show the copied player's name within 24 m and in line of sight.\n[中文] 拟真假人 · 名字模拟。显示模仿对象的名字，受 24 米距离与视线遮挡限制。");
            MaskedMimicPlayerCosmetics = configFile.Bind(MASKED_MIMICRY, "Appearance Simulation - 外观模拟",
                appearance,
                "Copy suit and accessories, hide both masks and suppress the reaching pose together.\n[中文] 拟真假人 · 外观模拟。同步宇航服与饰品、隐藏面具和眼光、禁止追逐抬手。关闭后恢复，不影响攻击判定。");
            MaskedMimicMatchSuit = MaskedMimicPlayerCosmetics; // Alias for older integrations, no separate setting.

            MatchMimickedPlayerVoice = configFile.Bind(
                MASKED_MIMICRY,
                "Match Mimicked Player Voice",
                DEFAULT_MATCH_MIMICKED_PLAYER_VOICE,
                "When enabled (default true), a Masked enemy prefers recorded voice clips from the exact crewmate it is mimicking (falls back to the normal crew voice pool if that player has no recorded clips yet). Works standalone and with RealisticMasked.\n[中文] 假人声皮一致（默认 true）：面具人（假人）说话时优先播放它所模仿的那名队友本人的录音（该队友暂未录到语音时自动回退至均衡全队池），独立使用或搭配 RealisticMasked 均生效。");

            MaskedVoiceHeadScale = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Voice Head Scale",
                DEFAULT_MASKED_VOICE_HEAD_SCALE,
                "Appearance option of 'Enable Realistic Masked' (default true; client-side visual; takes effect ONLY when 'Enable Realistic Masked' is true AND BomBom-TalkingHeads is installed). While SkinwalkersCompat plays a mimicked voice clip on a Masked enemy, smoothly scales its spine.004 head bone from live speech amplitude, synced to Talking Heads' ScaleSpeed & AmplitudeMultiplier. Automatically inactive when Talking Heads is not installed." +
                "\n[中文] 【拟真假人 · 外观模拟 · 兼容 Talking Heads】假人模仿语音时头部缩放（仅客户端视觉，默认 true，需开启总开关且已安装 BomBom-TalkingHeads 才生效；未安装时自动不生效）：检测到 Talking Heads 后，假人播放拟声时会同步其缩放速率与倍率，按实时语音振幅平滑放大并复原 spine.004 头部骨骼，不修改真人头部，也不联机同步缩放。");
            SkinwalkerLogger.Log($"MaskedVoiceHeadScale; VALUE LOADED FROM CONFIG: {MaskedVoiceHeadScale.Value}");

            MaskedVoiceHeadScaleStrength = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Voice Head Scale Strength",
                DEFAULT_MASKED_VOICE_HEAD_SCALE_STRENGTH,
                new ConfigDescription(
                    "Relative head-scale strength multiplier for mimicked Masked speech (default 2.5 = 1:1 with Talking Heads' AmplitudeMultiplier, range 0-10; active only when 'Enable Realistic Masked', 'Masked Voice Head Scale', and Talking Heads are all enabled).\n[中文] 假人说话时头部缩放强度系数（默认 2.5 即与 Talking Heads 倍率 1:1 同步，范围 0~10；仅在总开关、头部缩放子开关开启且已安装 Talking Heads 时生效，0 等同于关闭）。",
                    new AcceptableValueRange<float>(0f, 10f)));
            SkinwalkerLogger.Log($"MaskedVoiceHeadScaleStrength; VALUE LOADED FROM CONFIG: {MaskedVoiceHeadScaleStrength.Value}");

            MaskedVoiceHeadScaleMax = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Voice Head Scale Max",
                DEFAULT_MASKED_VOICE_HEAD_SCALE_MAX,
                new ConfigDescription(
                    "Maximum additional head scale during mimicked speech (default 0.8, range 0-2; 0.8 means at most 1.8x original size; active only when 'Enable Realistic Masked', 'Masked Voice Head Scale', and Talking Heads are all enabled).\n[中文] 假人说话时最大额外缩放量（默认 0.8，范围 0~2；0.8 表示头部最多放大到原来的 1.8 倍；仅在总开关、头部缩放子开关开启且已安装 Talking Heads 时生效）。",
                    new AcceptableValueRange<float>(0f, 2f)));
            SkinwalkerLogger.Log($"MaskedVoiceHeadScaleMax; VALUE LOADED FROM CONFIG: {MaskedVoiceHeadScaleMax.Value}");
            return migratedLegacy;
        }

        internal static bool TryConsumeLegacyBool(ConfigFile configFile, string section, string key, out bool value)
        {
            value = true;
            if (configFile == null || string.IsNullOrEmpty(section) || string.IsNullOrEmpty(key))
            {
                return false;
            }

            try
            {
                PropertyInfo orphanedProp = typeof(ConfigFile).GetProperty(
                    "OrphanedEntries",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (orphanedProp?.GetValue(configFile) is Dictionary<ConfigDefinition, string> orphaned)
                {
                    ConfigDefinition def = new(section, key);
                    if (orphaned.TryGetValue(def, out string raw))
                    {
                        orphaned.Remove(def);
                        if (bool.TryParse(raw?.Trim(), out bool parsed))
                        {
                            value = parsed;
                        }
                        return true;
                    }
                    return false;
                }
            }
            catch
            {
                // Fall back below if BepInEx internals ever change.
            }

            if (configFile.TryGetEntry<bool>(section, key, out ConfigEntry<bool> existing))
            {
                value = existing.Value;
                configFile.Remove(existing.Definition);
                return true;
            }

            return false;
        }

        private static void GenerateMonsterVoicesConfig(ConfigFile configFile)
        {
            foreach (EnemyConfigEntry enemyEntry in EnemyEntries.Values)
            {
                enemyEntry.SetConfigEntry(configFile, MONSTER_VOICES);
            }
        }

        private static void GenerateModdedMonsterConfig(ConfigFile configFile)
        {
            InsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Inside)", DEFAULT_INSIDE_ENEMIES, "Allow modded indoor enemies to mimic player voices.\n[中文] 开启后允许室内模组怪物模仿玩家语音，关闭后禁止（受黑白名单覆盖；联机同步时跟随房主）。");
            OutsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Outside)", DEFAULT_OUTSIDE_ENEMIES, "Allow modded outdoor enemies to mimic player voices.\n[中文] 开启后允许室外模组怪物模仿玩家语音，关闭后禁止（受黑白名单覆盖；联机同步时跟随房主）。");
            DayTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Day Time)", DEFAULT_DAYTIME_ENEMIES, "Allow modded daytime enemies to mimic player voices.\n[中文] 开启后允许白天模组怪物模仿玩家语音，关闭后禁止（受黑白名单覆盖；联机同步时跟随房主）。");
            NightTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Night Time)", DEFAULT_NIGHTTIME_ENEMIES, "Allow modded nighttime enemies to mimic player voices.\n[中文] 开启后允许夜晚模组怪物模仿玩家语音，关闭后禁止（受黑白名单覆盖；联机同步时跟随房主）。");
            UnspecifiedModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Unspecified)", DEFAULT_UNSPECIFIED_ENEMIES, "Allow modded enemies without a category to mimic player voices.\n[中文] 开启后允许未分类的模组怪物模仿玩家语音，关闭后禁止（受黑白名单覆盖；联机同步时跟随房主）。");

            ModdedEnemiesWhitelist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Whitelist",
                "",
                "Optional comma-separated list of modded enemy names to ALWAYS enable (overrides the Modded Enemies category toggles above)." +
                "\nMatches EnemyType.enemyName, EnemyAI class name, or full type name (case-insensitive)." +
                "\nExample: Rolling Giant, RollingGiantAI, Shy Guy" +
                "\nTip: Spawned modded enemies are logged once in LogOutput.log with their exact enemyName and type name." +
                "\n[中文] 模组怪物白名单（英文逗号分隔，留空不启用）：强制允许列表中怪物模仿语音（优先于上方分类开关，低于黑名单；支持 enemyName、EnemyAI 类名或完整类型名，联机同步时跟随房主）。");

            ModdedEnemiesBlacklist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Blacklist",
                "",
                "Optional comma-separated list of enemy names to ALWAYS disable (takes priority over both Whitelist and category toggles)." +
                "\nMatches EnemyType.enemyName, EnemyAI class name, or full type name (case-insensitive)." +
                "\nExample: Rolling Giant, RollingGiantAI" +
                "\n[中文] 怪物黑名单（英文逗号分隔，留空不启用）：强制禁止列表中怪物模仿语音（优先级高于白名单与分类开关；支持 enemyName、EnemyAI 类名或完整类型名，联机同步时跟随房主）。");
        }

        public static HashSet<string> ParseEnemyNameList(string raw)
        {
            HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return result;
            }

            string[] parts = raw.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    result.Add(trimmed);
                }
            }

            return result;
        }

        public static bool MatchesEnemyNameSet(EnemyAI enemy, HashSet<string> nameSet)
        {
            if (enemy == null || nameSet == null || nameSet.Count == 0)
            {
                return false;
            }

            Type type = enemy.GetType();
            if (nameSet.Contains(type.Name) || (!string.IsNullOrEmpty(type.FullName) && nameSet.Contains(type.FullName)))
            {
                return true;
            }

            if (enemy.enemyType != null && !string.IsNullOrEmpty(enemy.enemyType.enemyName) && nameSet.Contains(enemy.enemyType.enemyName.Trim()))
            {
                return true;
            }

            return false;
        }

        private static void GenerateExtraConfig(ConfigFile configFile)
        {
            KeepFilesBetweenSessions = configFile.Bind(EXTRA_SETTINGS,
                                                        "Keep Files Between Sessions",
                                                        false,
                                                        "If set to true, the content of Dissonance_Diagnostics won't be deleted on boot, keeping remaining sound files from previous sessions." +
                                                        "\n[中文] 跨局保留临时录音文件（仅本地，默认 false）：开启后启动与退出游戏时不会清空 Dissonance_Diagnostics 目录，保留上一局剩余录音；关闭后自动清理旧录音。");
            SkinwalkerLogger.Log($"KeepFilesBetweenSessions; VALUE LOADED FROM CONFIG: {KeepFilesBetweenSessions.Value}");

            TimeForFileCaching = configFile.Bind(EXTRA_SETTINGS,
                                                    "Time For File Caching",
                                                    DEFAULT_FOLDER_SCAN_INTERVAL,
                                                    "Dictates the interval (in seconds) at which we collect player recordings. Once recordings are collected, they're immediately deleted." +
                                                    "\nA higher number would increase the likelyhood of clips remaining for future sessions." +
                                                    $"\nValues under the default {DEFAULT_FOLDER_SCAN_INTERVAL} seconds will be ignored." +
                                                    $"\n[中文] 扫描并缓存玩家录音的间隔（秒，仅本地，最低 {DEFAULT_FOLDER_SCAN_INTERVAL} 秒，低于此值会被忽略）：缓存入内存后立即删除临时文件，修改后重启游戏生效。");
            SkinwalkerLogger.Log($"TimeForFileCaching; VALUE LOADED FROM CONFIG: {TimeForFileCaching.Value}");

            AddCustomFiles = configFile.Bind(EXTRA_SETTINGS,
                                            "Add custom sounds",
                                            false,
                                            "If set to true, will create a folder Custom_Sounds in which you can put your own audio files." +
                                            "\nNote that other players won't be able to hear these sounds, only you, therefore the folder content should be shared between players." +
                                            "\nUnlike the recorded voice lines, these files won't be deleted." +
                                            "\n[中文] 启用自定义音效文件夹（仅本地，默认 false）：开启后在游戏根目录创建 Custom_Sounds 文件夹以加载自定义 .wav 音效（仅自己能听见，不会被自动删除）；关闭后不加载自定义音效，修改后重启游戏生效。");
            SkinwalkerLogger.Log($"AddCustomFiles; VALUE LOADED FROM CONFIG: {AddCustomFiles.Value}");

            CustomSoundFrequency = configFile.Bind(EXTRA_SETTINGS,
                                                    "Custom sounds frequency",
                                                    50f,
                                                    $"Value between {CUSTOM_SOUND_FREQUENCY_MIN} and {CUSTOM_SOUND_FREQUENCY_MAX}. Dictates the frequency at which to play custom sounds vs recorded lines." +
                                                    $"\nIf set to {CUSTOM_SOUND_FREQUENCY_MIN}, only the recorded lines will play, deactivating the previous option." +
                                                    $"\nIf set to {CUSTOM_SOUND_FREQUENCY_MAX}, only the custom sounds will play, disabling the voice line recording." +
                                                    $"\n[中文] 自定义音效播放占比（{CUSTOM_SOUND_FREQUENCY_MIN}~{CUSTOM_SOUND_FREQUENCY_MAX}，默认 50，仅在 Add custom sounds 开启时生效）：0 仅播放玩家录音，100 仅播放自定义音效并禁用录音（切换为 100 或从 100 恢复需重启游戏生效）。");
            SkinwalkerLogger.Log($"CustomSoundFrequency; VALUE LOADED FROM CONFIG: {CustomSoundFrequency.Value}");

            VerboseVoiceLogging = configFile.Bind(EXTRA_SETTINGS,
                                                  "Verbose Voice Logging",
                                                  false,
                                                  "When false (default), high-frequency per-clip voice capture, upload, and broadcast logs are emitted at Debug level to reduce disk I/O during long multiplayer lobbies." +
                                                  "\nSet true only when diagnosing voice sync issues." +
                                                  "\n[中文] 详细语音流日志（默认 false）：关闭时，高频的每段录音采集、客机上传与同步广播日志仅输出到 Debug 级别，避免长局多人联机频繁写盘造成微卡；仅排错时开启。");
        }

        private static readonly Type[] VanillaEnemyTypes =
        {
            typeof(BaboonBirdAI),
            typeof(BlobAI),
            typeof(BushWolfEnemy),
            typeof(ButlerBeesEnemyAI),
            typeof(ButlerEnemyAI),
            typeof(CadaverBloomAI),
            typeof(CadaverGrowthAI),
            typeof(CaveDwellerAI),
            typeof(CentipedeAI),
            typeof(ClaySurgeonAI),
            typeof(CrawlerAI),
            typeof(DocileLocustBeesAI),
            typeof(DoublewingAI),
            typeof(DressGirlAI),
            typeof(FlowermanAI),
            typeof(FlowerSnakeEnemy),
            typeof(ForestGiantAI),
            typeof(GiantKiwiAI),
            typeof(HoarderBugAI),
            typeof(JesterAI),
            typeof(LassoManAI),
            typeof(MaskedPlayerEnemy),
            typeof(MouthDogAI),
            typeof(NutcrackerEnemyAI),
            typeof(PufferAI),
            typeof(PumaAI),
            typeof(RadMechAI),
            typeof(RedLocustBees),
            typeof(SandSpiderAI),
            typeof(SandWormAI),
            typeof(SpringManAI),
            typeof(StingrayAI),
        };

        private static void BuildEnemyEntries(IEnumerable<Type> enemyTypes)
        {
            EnemyEntries.Clear();
            foreach (Type enemyType in enemyTypes)
            {
                EnemyEntries[enemyType] = new EnemyConfigEntry(enemyType);
            }
        }

        private static IReadOnlyList<Type> GetAllEnemyTypes()
        {
            return VanillaEnemyTypes;
        }
    }
}
