namespace SkinwalkersCompat
{
    using BepInEx.Configuration;
    using System;
    using System.Collections.Generic;

    public static class SkinwalkerConfig
    {
        public const float DEFAULT_FOLDER_SCAN_INTERVAL = 8f;
        public const int CUSTOM_SOUND_FREQUENCY_MIN = 0;
        public const int CUSTOM_SOUND_FREQUENCY_MAX = 100;
        public const float DEFAULT_VOICE_FREQUENCY = 1f;
        public const bool DEFAULT_SYNC_VOICE_PLAYBACK = true;
        public const bool DEFAULT_INSIDE_ENEMIES = true;
        public const bool DEFAULT_OUTSIDE_ENEMIES = true;
        public const bool DEFAULT_DAYTIME_ENEMIES = false;
        public const bool DEFAULT_NIGHTTIME_ENEMIES = true;
        public const bool DEFAULT_UNSPECIFIED_ENEMIES = true;

        private const string EXTRA_SETTINGS = "Extra Settings";
        private const string MONSTER_VOICES = "Monster Voices";

        public static ConfigEntry<float> VoiceLineFrequency;
        public static ConfigEntry<bool> SyncVoicePlayback;
        public static ConfigEntry<bool> KeepFilesBetweenSessions;
        public static ConfigEntry<float> TimeForFileCaching;
        public static ConfigEntry<bool> AddCustomFiles;
        public static ConfigEntry<float> CustomSoundFrequency;

        public static Dictionary<Type, EnemyConfigEntry> EnemyEntries = new();
        public static ConfigEntry<bool> InsideModdedEnemies;
        public static ConfigEntry<bool> OutsideModdedEnemies;
        public static ConfigEntry<bool> DayTimeModdedEnemies;
        public static ConfigEntry<bool> NightTimeModdedEnemies;
        public static ConfigEntry<bool> UnspecifiedModdedEnemies;
        public static ConfigEntry<string> ModdedEnemiesWhitelist;
        public static ConfigEntry<string> ModdedEnemiesBlacklist;

        public static void InitConfig(ConfigFile configFile)
        {
            BuildEnemyEntries(GetAllEnemyTypes());

            GenerateVoiceLineConfig(configFile);
            GenerateMonsterVoicesConfig(configFile);
            GenerateModdedMonsterConfig(configFile);
            GenerateExtraConfig(configFile);
        }

        private static void GenerateVoiceLineConfig(ConfigFile configFile)
        {
            VoiceLineFrequency = configFile.Bind("Voice Settings",
                                                "Voice Line Frequency",
                                                DEFAULT_VOICE_FREQUENCY,
                                                $"{DEFAULT_VOICE_FREQUENCY} is the default, and voice lines will occur every {SkinwalkerBehaviour.PLAY_INTERVAL_MIN} to {SkinwalkerBehaviour.PLAY_INTERVAL_MAX} seconds per enemy." +
                                                $"\nSetting this to 2 means they will occur twice as often, 0.5 means half as often, etc." +
                                                $"\nSetting this to 0 disables the mod." +
                                                $"\n[中文] 默认值为 {DEFAULT_VOICE_FREQUENCY}，每只怪物每 {SkinwalkerBehaviour.PLAY_INTERVAL_MIN}~{SkinwalkerBehaviour.PLAY_INTERVAL_MAX} 秒模仿一次语音；设为 2 频率翻倍，0.5 减半，0 禁用。");
            SkinwalkerLogger.Log($"VoiceLineFrequency; VALUE LOADED FROM CONFIG: {VoiceLineFrequency.Value}");

            SyncVoicePlayback = configFile.Bind("Voice Settings",
                                                "Sync Voice Playback",
                                                DEFAULT_SYNC_VOICE_PLAYBACK,
                                                "When enabled by the host, all clients running SkinwalkersCompat hear the exact same mimicked voice clip from the same monster at the same time (compressed 12kHz IMA ADPCM over Netcode)." +
                                                "\nIf the host does not have SkinwalkersCompat installed (or sets this to false), clients automatically fall back to client-side local playback." +
                                                "\n[中文] 房主启用后，所有安装 SkinwalkersCompat 的玩家会在同一时刻听到同一只怪物说出完全相同的语音（12kHz IMA ADPCM 轻量压缩同步）；若房主未装本 Mod 或关闭此项，客机自动回退为纯客户端本地播放。");
            SkinwalkerLogger.Log($"SyncVoicePlayback; VALUE LOADED FROM CONFIG: {SyncVoicePlayback.Value}");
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
            InsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Inside)", DEFAULT_INSIDE_ENEMIES, "Allow modded indoor enemies to mimic player voices.\n[中文] 允许室内模组怪物模仿玩家语音。");
            OutsideModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Outside)", DEFAULT_OUTSIDE_ENEMIES, "Allow modded outdoor enemies to mimic player voices.\n[中文] 允许室外模组怪物模仿玩家语音。");
            DayTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Day Time)", DEFAULT_DAYTIME_ENEMIES, "Allow modded daytime enemies to mimic player voices.\n[中文] 允许白天模组怪物模仿玩家语音。");
            NightTimeModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Night Time)", DEFAULT_NIGHTTIME_ENEMIES, "Allow modded nighttime enemies to mimic player voices.\n[中文] 允许夜晚模组怪物模仿玩家语音。");
            UnspecifiedModdedEnemies = configFile.Bind(MONSTER_VOICES, "Modded Enemies (Unspecified)", DEFAULT_UNSPECIFIED_ENEMIES, "Allow modded enemies without a category to mimic player voices.\n[中文] 允许未分类的模组怪物模仿玩家语音。");

            ModdedEnemiesWhitelist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Whitelist",
                "",
                "Optional comma-separated list of modded enemy names to ALWAYS enable (overrides the Modded Enemies category toggles above)." +
                "\nMatches EnemyType.enemyName, EnemyAI class name, or full type name (case-insensitive)." +
                "\nExample: Rolling Giant, RollingGiantAI, Shy Guy" +
                "\nTip: Spawned modded enemies are logged once in LogOutput.log with their exact enemyName and type name." +
                "\n[中文] 模组怪物白名单（英文逗号分隔），强制启用模仿语音（优先于上方分类开关）。支持 enemyName 或 EnemyAI 类名。");

            ModdedEnemiesBlacklist = configFile.Bind(
                MONSTER_VOICES,
                "Modded Enemies Blacklist",
                "",
                "Optional comma-separated list of enemy names to ALWAYS disable (takes priority over both Whitelist and category toggles)." +
                "\nMatches EnemyType.enemyName, EnemyAI class name, or full type name (case-insensitive)." +
                "\nExample: Rolling Giant, RollingGiantAI" +
                "\n[中文] 怪物黑名单（英文逗号分隔），强制禁用模仿语音（优先级高于白名单与分类开关）。支持 enemyName 或 EnemyAI 类名。");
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
                                                        "\n[中文] 设为 true 时启动/退出游戏不会清空 Dissonance_Diagnostics 目录，保留上一局剩余录音。");
            SkinwalkerLogger.Log($"KeepFilesBetweenSessions; VALUE LOADED FROM CONFIG: {KeepFilesBetweenSessions.Value}");

            TimeForFileCaching = configFile.Bind(EXTRA_SETTINGS,
                                                    "Time For File Caching",
                                                    DEFAULT_FOLDER_SCAN_INTERVAL,
                                                    "Dictates the interval (in seconds) at which we collect player recordings. Once recordings are collected, they're immediately deleted." +
                                                    "\nA higher number would increase the likelyhood of clips remaining for future sessions." +
                                                    $"\nValues under the default {DEFAULT_FOLDER_SCAN_INTERVAL} seconds will be ignored." +
                                                    $"\n[中文] 扫描并缓存玩家录音的间隔（秒，最低 {DEFAULT_FOLDER_SCAN_INTERVAL} 秒）；缓存入内存后会立即删除本地临时文件。");
            SkinwalkerLogger.Log($"TimeForFileCaching; VALUE LOADED FROM CONFIG: {TimeForFileCaching.Value}");

            AddCustomFiles = configFile.Bind(EXTRA_SETTINGS,
                                            "Add custom sounds",
                                            false,
                                            "If set to true, will create a folder Custom_Sounds in which you can put your own audio files." +
                                            "\nNote that other players won't be able to hear these sounds, only you, therefore the folder content should be shared between players." +
                                            "\nUnlike the recorded voice lines, these files won't be deleted." +
                                            "\n[中文] 设为 true 时会在游戏目录生成 Custom_Sounds 文件夹，可放入自定义 .wav 音效（仅本地可听，不会被自动删除）。");
            SkinwalkerLogger.Log($"AddCustomFiles; VALUE LOADED FROM CONFIG: {AddCustomFiles.Value}");

            CustomSoundFrequency = configFile.Bind(EXTRA_SETTINGS,
                                                    "Custom sounds frequency",
                                                    50f,
                                                    $"Value between {CUSTOM_SOUND_FREQUENCY_MIN} and {CUSTOM_SOUND_FREQUENCY_MAX}. Dictates the frequency at which to play custom sounds vs recorded lines." +
                                                    $"\nIf set to {CUSTOM_SOUND_FREQUENCY_MIN}, only the recorded lines will play, deactivating the previous option." +
                                                    $"\nIf set to {CUSTOM_SOUND_FREQUENCY_MAX}, only the custom sounds will play, disabling the voice line recording." +
                                                    $"\n[中文] 自定义音效与玩家录音的播放占比（{CUSTOM_SOUND_FREQUENCY_MIN}~{CUSTOM_SOUND_FREQUENCY_MAX}）：0 仅播玩家录音，100 仅播自定义音效。");
            SkinwalkerLogger.Log($"CustomSoundFrequency; VALUE LOADED FROM CONFIG: {CustomSoundFrequency.Value}");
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