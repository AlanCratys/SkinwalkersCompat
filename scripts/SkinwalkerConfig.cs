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
        public const float MAX_VOICE_FREQUENCY = 100f;
        public const int MAX_ENEMY_NAME_LIST_CHARS = 8192;
        public const int MAX_PARSED_ENEMY_NAMES = 256;
        public const int MAX_ENEMY_NAME_ENTRY_CHARS = 128;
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
        public const bool DEFAULT_MATCH_MIMICKED_PLAYER_VOICE = true;
        public const bool DEFAULT_ENABLE_CUSTOM_MASKED_SPAWN_RATE = false;
        public const bool DEFAULT_INSIDE_ENEMIES = true;
        public const bool DEFAULT_OUTSIDE_ENEMIES = true;
        public const bool DEFAULT_DAYTIME_ENEMIES = false;
        public const bool DEFAULT_NIGHTTIME_ENEMIES = true;
        public const bool DEFAULT_UNSPECIFIED_ENEMIES = true;

        internal const string VOICE_SETTINGS = "Voice Settings";
        internal const string MASKED_MIMICRY = "Masked Mimicry";
        internal const string MASKED_SPAWN_RATE = "Masked Spawn Rate";
        internal const string MONSTER_VOICES = "Monster Voices";
        internal const string EXTRA_SETTINGS = "Extra Settings";

        // Internal runtime codec preference (always Opus-first with automatic lossless Delta-PCM fallback).
        internal static bool PreferOpusSyncCodec = true;

        // [Voice Settings]
        public static ConfigEntry<float> VoiceLineFrequency;
        public static ConfigEntry<bool> SyncVoicePlayback;
        public static ConfigEntry<bool> SyncWithHost;
        public static ConfigEntry<bool> BalancedSpeakerSampling;
        public static ConfigEntry<float> MinVoiceClipDuration;
        public static ConfigEntry<bool> NormalizeRecordedVoices;

        // [Masked Mimicry]
        public static ConfigEntry<bool> EnableRealisticMasked;
        public static ConfigEntry<bool> MaskedMimicPlayerCosmetics;
        public static ConfigEntry<bool> MaskedMimicMatchSuit;
        public static ConfigEntry<bool> ShowMaskedPlayerNames;
        public static ConfigEntry<bool> MatchMimickedPlayerVoice;
        public static ConfigEntry<bool> MaskedVoiceHeadScale;

        // [Masked Spawn Rate] (Host-only, default disabled)
        public static ConfigEntry<bool> EnableCustomMaskedSpawnRate;
        public static ConfigEntry<int> DefaultMaskedSpawnChance;
        public static Dictionary<string, ConfigEntry<int>> VanillaMoonMaskedChance { get; } = new(StringComparer.Ordinal);
        public static ConfigEntry<string> ModdedMoonsMaskedChance;

        // [Monster Voices]
        public static Dictionary<Type, EnemyConfigEntry> EnemyEntries = new();
        public static ConfigEntry<bool> InsideModdedEnemies;
        public static ConfigEntry<bool> OutsideModdedEnemies;
        public static ConfigEntry<bool> DayTimeModdedEnemies;
        public static ConfigEntry<bool> NightTimeModdedEnemies;
        public static ConfigEntry<bool> UnspecifiedModdedEnemies;
        public static ConfigEntry<string> ModdedEnemiesWhitelist;
        public static ConfigEntry<string> ModdedEnemiesBlacklist;

        // [Extra Settings]
        public static ConfigEntry<bool> AddCustomFiles;
        public static ConfigEntry<float> CustomSoundFrequency;
        public static ConfigEntry<bool> KeepFilesBetweenSessions;
        public static ConfigEntry<bool> VerboseVoiceLogging;

        public static ConfigFile BoundConfigFile { get; private set; }

        private static readonly (string Section, string Key)[] RetiredTechnicalKeys =
        {
            (VOICE_SETTINGS, "Sync Audio Sample Rate"),
            (VOICE_SETTINGS, "In-Memory Voice Capture"),
            (VOICE_SETTINGS, "Use Opus Sync Codec"),
            (VOICE_SETTINGS, "Sync Opus Bitrate"),
            (VOICE_SETTINGS, "Dynamic Voice Broadcast Range"),
            (MASKED_MIMICRY, "Masked Voice Head Scale Strength"),
            (MASKED_MIMICRY, "Masked Voice Head Scale Max"),
            (EXTRA_SETTINGS, "Time For File Caching"),
        };

        public static void InitConfig(ConfigFile configFile)
        {
            BoundConfigFile = configFile;
            BuildEnemyEntries(GetAllEnemyTypes());

            bool cleanedOrphans = GenerateVoiceLineConfig(configFile);
            cleanedOrphans |= GenerateMaskedMimicryConfig(configFile);
            GenerateMaskedSpawnRateConfig(configFile);
            GenerateMonsterVoicesConfig(configFile);
            GenerateModdedMonsterConfig(configFile);
            GenerateExtraConfig(configFile);
            cleanedOrphans |= PruneRetiredTechnicalKeys(configFile);

            // Persist legacy migration & retired-key cleanup without ever toggling SaveOnConfigSet = false
            // (setting SaveOnConfigSet = false causes LethalPerformance to permanently blacklist the ConfigFile).
            if (cleanedOrphans)
            {
                configFile.Save();
            }
        }

        internal static int GetVanillaMoonMaskedChance(string canonicalMoonKey)
        {
            if (string.IsNullOrEmpty(canonicalMoonKey))
            {
                return MaskedSpawnRateMath.INHERIT_VALUE;
            }

            return VanillaMoonMaskedChance.TryGetValue(canonicalMoonKey, out ConfigEntry<int> entry) && entry != null
                ? entry.Value
                : MaskedSpawnRateMath.INHERIT_VALUE;
        }

        private static bool GenerateVoiceLineConfig(ConfigFile configFile)
        {
            VoiceLineFrequency = configFile.Bind(
                VOICE_SETTINGS,
                "Voice Line Frequency",
                DEFAULT_VOICE_FREQUENCY,
                $"Mimic frequency multiplier (default {DEFAULT_VOICE_FREQUENCY}, every {SkinwalkerBehaviour.PLAY_INTERVAL_MIN}-{SkinwalkerBehaviour.PLAY_INTERVAL_MAX}s per enemy; 2 = 2x faster, 0 = off)." +
                $"\n[中文] 怪物模仿语音频率倍率（默认 {DEFAULT_VOICE_FREQUENCY}，2 翻倍，0.5 减半，0 关闭；联机同步时跟随房主）。");

            SyncVoicePlayback = configFile.Bind(
                VOICE_SETTINGS,
                "Sync Voice Playback",
                DEFAULT_SYNC_VOICE_PLAYBACK,
                "Host toggle (default true): nearby modded players hear the exact same mimicked voice at the same time." +
                "\n[中文] 房主语音同步（仅房主生效，默认 true）：开启后附近队友在同一时刻听到同一只怪物说同一句话。");

            SyncWithHost = configFile.Bind(
                VOICE_SETTINGS,
                "Sync With Host",
                DEFAULT_SYNC_WITH_HOST,
                "Client toggle (default true): sync voice & monster settings with host; disable to stay strictly local." +
                "\n[中文] 客机同步房主（仅影响本机，默认 true）：关闭后仅用本机配置和纯本地拟声，不影响他人。");

            BalancedSpeakerSampling = configFile.Bind(
                VOICE_SETTINGS,
                "Balanced Speaker Sampling",
                DEFAULT_BALANCED_SPEAKER_SAMPLING,
                "Sample every crewmate evenly so one talkative player never dominates, and prioritize uploading the host's voice." +
                "\n[中文] 全队声音均衡（默认 true）：按说话人均匀抽样防话痨霸榜，并优先收录房主语音。");

            MinVoiceClipDuration = configFile.Bind(
                VOICE_SETTINGS,
                "Min Voice Clip Duration",
                DEFAULT_MIN_VOICE_CLIP_DURATION,
                new ConfigDescription(
                    "Minimum trimmed voice length in seconds (default 0.65) to filter out coughs, key taps, and mic clicks.\n[中文] 最短有效语音时长（秒，默认 0.65）：过滤咳嗽、敲键盘与开关麦等极短杂音。",
                    new AcceptableValueRange<float>(0.35f, 2.5f)));

            NormalizeRecordedVoices = configFile.Bind(
                VOICE_SETTINGS,
                "Normalize Recorded Voices",
                true,
                "Balance recorded voice volume and reduce mic pops/rumble (does not modify Custom_Sounds)." +
                "\n[中文] 录音去喷麦与响度平衡（仅本地，默认 true）：让怪物模仿音量更清晰稳定（不影响自定义音效）。");

            SkinwalkerLogger.Log(
                $"Loaded Voice Settings (Frequency={VoiceLineFrequency.Value}, SyncHost={SyncVoicePlayback.Value}, SyncWithHost={SyncWithHost.Value}, Balanced={BalancedSpeakerSampling.Value}, MinDur={MinVoiceClipDuration.Value:F2}s).");
            return false;
        }

        private static bool GenerateMaskedMimicryConfig(ConfigFile configFile)
        {
            // Read & consume legacy 2.3.3 entries directly from BepInEx's OrphanedEntries without
            // ever writing SaveOnConfigSet = false (which triggers LethalPerformance's AddIgnoredConfigFile blacklist).
            bool migratedLegacy = false;
            bool names = DEFAULT_SHOW_MASKED_PLAYER_NAMES;
            bool appearance = DEFAULT_MASKED_MIMIC_COSMETICS;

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

            EnableRealisticMasked = configFile.Bind(
                MASKED_MIMICRY,
                "Enable Realistic Masked",
                DEFAULT_ENABLE_REALISTIC_MASKED,
                "Master switch for local Masked visual disguise (default false; visuals only, no hitbox changes)." +
                "\n[中文] 拟真假人总开关（默认关闭，仅影响本机画面，不改变攻击判定）。");

            ShowMaskedPlayerNames = configFile.Bind(
                MASKED_MIMICRY,
                "Name Simulation - 名字模拟",
                names,
                "Show the copied player's name within 24 m and in line of sight." +
                "\n[中文] 显示被模仿队友的名字，受 24 米距离与视线遮挡限制。");

            MaskedMimicPlayerCosmetics = configFile.Bind(
                MASKED_MIMICRY,
                "Appearance Simulation - 外观模拟",
                appearance,
                "Copy suit and cosmetics, hide both masks/eye glow, and lower the reaching chase pose." +
                "\n[中文] 同步宇航服与饰品、隐藏面具和眼光、放下追逐抬手。");
            MaskedMimicMatchSuit = MaskedMimicPlayerCosmetics; // Alias for older integrations

            MatchMimickedPlayerVoice = configFile.Bind(
                MASKED_MIMICRY,
                "Match Mimicked Player Voice",
                DEFAULT_MATCH_MIMICKED_PLAYER_VOICE,
                "Masked enemies prefer recorded voice clips from the exact crewmate they mimic (falls back to crew pool)." +
                "\n[中文] 假人声皮一致（默认 true）：假人开口优先播放当前模仿队友本人的语音。");

            MaskedVoiceHeadScale = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Voice Head Scale",
                DEFAULT_MASKED_VOICE_HEAD_SCALE,
                "Smoothly scale the Masked head while speaking when BomBom-TalkingHeads is installed (inactive if absent)." +
                "\n[中文] 兼容 Talking Heads 说话头部缩放（需开启总开关且装有 Talking Heads 才生效）。");

            return migratedLegacy;
        }

        private static void GenerateMaskedSpawnRateConfig(ConfigFile configFile)
        {
            EnableCustomMaskedSpawnRate = configFile.Bind(
                MASKED_SPAWN_RATE,
                "Enable Custom Masked Spawn Rate",
                DEFAULT_ENABLE_CUSTOM_MASKED_SPAWN_RATE,
                "Host-only master switch (default false). Enable to customize natural Masked spawn chance (%) per moon without breaking vanilla clients." +
                "\n[中文] 自定义各星球假人生成概率总开关（仅房主生效，默认关闭，开启后也完全兼容纯原版队友）。");

            DefaultMaskedSpawnChance = configFile.Bind(
                MASKED_SPAWN_RATE,
                "Default Masked Spawn Chance",
                MaskedSpawnRateMath.INHERIT_VALUE,
                new ConfigDescription(
                    "Global default Masked spawn chance (%) for moons left at -1 (including modded moons). -1 = keep vanilla, 0 = disable natural Masked, 1-100 = chance %.\n[中文] 全局默认假人生成概率（%），作用于下方保持 -1 的星球与模组星球：-1 保持原版，0 禁用，1~100 为生成概率。",
                    new AcceptableValueRange<int>(MaskedSpawnRateMath.INHERIT_VALUE, 100)));

            VanillaMoonMaskedChance.Clear();
            for (int i = 0; i < MaskedSpawnRateMath.PlayableVanillaMoons.Length; i++)
            {
                VanillaMoonSpec moon = MaskedSpawnRateMath.PlayableVanillaMoons[i];
                ConfigEntry<int> entry = configFile.Bind(
                    MASKED_SPAWN_RATE,
                    moon.ConfigKey,
                    MaskedSpawnRateMath.INHERIT_VALUE,
                    new ConfigDescription(
                        $"Masked spawn chance (%) on {moon.ConfigKey} ({moon.ChineseName}). -1 = default/vanilla, 0 = off.\n[中文] 「{moon.ChineseName}」假人生成概率（%）：-1 跟随默认/原版，0 禁用，1~100 为生成概率。",
                        new AcceptableValueRange<int>(MaskedSpawnRateMath.INHERIT_VALUE, 100)));
                VanillaMoonMaskedChance[moon.CanonicalKey] = entry;
            }

            ModdedMoonsMaskedChance = configFile.Bind(
                MASKED_SPAWN_RATE,
                "Modded Moons Spawn Chance",
                "",
                "Optional per-moon overrides for modded moons (comma-separated, e.g. Aquatis:20, Infernis:15, modded:10). 0 = off, -1 = default." +
                "\n[中文] 模组星球单独概率（英文逗号分隔，如 Aquatis:20, Infernis:15, modded:10；0 禁用，-1 跟随默认）。");
        }

        private static bool PruneRetiredTechnicalKeys(ConfigFile configFile)
        {
            bool removedAny = false;
            for (int i = 0; i < RetiredTechnicalKeys.Length; i++)
            {
                var (section, key) = RetiredTechnicalKeys[i];
                if (TryRemoveOrphanedKey(configFile, section, key))
                {
                    removedAny = true;
                }
            }
            return removedAny;
        }

        internal static bool TryRemoveOrphanedKey(ConfigFile configFile, string section, string key)
        {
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
                    return orphaned.Remove(new ConfigDefinition(section, key));
                }
            }
            catch
            {
                // Ignore if BepInEx internals change.
            }

            return false;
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
            InsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Inside)", DEFAULT_INSIDE_ENEMIES, "Allow modded indoor enemies to mimic voices. / 允许室内模组怪模仿语音。");
            OutsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Outside)", DEFAULT_OUTSIDE_ENEMIES, "Allow modded outdoor enemies to mimic voices. / 允许室外模组怪模仿语音。");
            DayTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Day Time)", DEFAULT_DAYTIME_ENEMIES, "Allow modded daytime enemies to mimic voices. / 允许白天模组怪模仿语音。");
            NightTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Night Time)", DEFAULT_NIGHTTIME_ENEMIES, "Allow modded nighttime enemies to mimic voices. / 允许夜晚模组怪模仿语音。");
            UnspecifiedModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Unspecified)", DEFAULT_UNSPECIFIED_ENEMIES, "Allow uncategorized modded enemies to mimic voices. / 允许未分类模组怪模仿语音。");

            ModdedEnemiesWhitelist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Whitelist",
                "",
                "Comma-separated modded enemy names to ALWAYS enable (overrides categories, below blacklist). Example: Rolling Giant, Shy Guy" +
                "\n[中文] 模组怪白名单（英文逗号分隔）：强制允许模仿，优先于上方分类开关。");

            ModdedEnemiesBlacklist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Blacklist",
                "",
                "Comma-separated enemy names to ALWAYS disable (highest priority). Example: Rolling Giant, Shy Guy" +
                "\n[中文] 怪物黑名单（英文逗号分隔）：强制禁止模仿，优先级最高。");
        }

        public static HashSet<string> ParseEnemyNameList(string raw)
        {
            HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return result;
            }

            string bounded = raw.Length > MAX_ENEMY_NAME_LIST_CHARS
                ? raw.Substring(0, MAX_ENEMY_NAME_LIST_CHARS)
                : raw;
            string[] parts = bounded.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                if (result.Count >= MAX_PARSED_ENEMY_NAMES)
                {
                    break;
                }

                string trimmed = part.Trim();
                if (trimmed.Length > 0)
                {
                    if (trimmed.Length > MAX_ENEMY_NAME_ENTRY_CHARS)
                    {
                        trimmed = trimmed.Substring(0, MAX_ENEMY_NAME_ENTRY_CHARS);
                    }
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
            AddCustomFiles = configFile.Bind(
                EXTRA_SETTINGS,
                "Add custom sounds",
                false,
                "Load local custom .wav files from <GameDir>/Custom_Sounds (local playback only; restart required)." +
                "\n[中文] 启用自定义音效文件夹 Custom_Sounds（仅本机可听，修改后需重启）。");

            CustomSoundFrequency = configFile.Bind(
                EXTRA_SETTINGS,
                "Custom sounds frequency",
                50f,
                new ConfigDescription(
                    "Mix ratio (0-100) between custom sounds and recorded voices when Add custom sounds is enabled (0 = voices only, 100 = custom only).\n[中文] 自定义音效占比（0~100，仅启用自定义音效时生效：0 仅录音，100 仅自定义音效）。",
                    new AcceptableValueRange<float>(CUSTOM_SOUND_FREQUENCY_MIN, CUSTOM_SOUND_FREQUENCY_MAX)));

            KeepFilesBetweenSessions = configFile.Bind(
                EXTRA_SETTINGS,
                "Keep Files Between Sessions",
                false,
                "Keep recorded diagnostic .wav files across launches (default false uses zero-disk in-memory capture)." +
                "\n[中文] 跨局保留临时录音文件（默认 false 使用零写盘内存直采，开启后回退磁盘录音并保留）。");

            VerboseVoiceLogging = configFile.Bind(
                EXTRA_SETTINGS,
                "Verbose Voice Logging",
                false,
                "Emit detailed per-clip voice logs for troubleshooting (keep false during normal play)." +
                "\n[中文] 详细语音排错日志（日常保持关闭以减少写盘，仅排错时开启）。");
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
