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
        public const bool DEFAULT_SYNC_WITH_HOST = true;
        public const bool DEFAULT_ENABLE_REALISTIC_MASKED = false;
        public const bool DEFAULT_MASKED_MIMIC_COSMETICS = true;
        public const bool DEFAULT_MASKED_MATCH_SUIT = true;
        public const bool DEFAULT_SHOW_MASKED_PLAYER_NAMES = true;
        public const bool DEFAULT_MASKED_VOICE_HEAD_SCALE = true;
        public const float DEFAULT_MASKED_VOICE_HEAD_SCALE_STRENGTH = 2.5f;
        public const float DEFAULT_MASKED_VOICE_HEAD_SCALE_MAX = 0.8f;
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
        public static ConfigEntry<bool> EnableRealisticMasked;
        public static ConfigEntry<bool> MaskedMimicPlayerCosmetics;
        public static ConfigEntry<bool> MaskedMimicMatchSuit;
        public static ConfigEntry<bool> ShowMaskedPlayerNames;
        public static ConfigEntry<bool> MaskedVoiceHeadScale;
        public static ConfigEntry<float> MaskedVoiceHeadScaleStrength;
        public static ConfigEntry<float> MaskedVoiceHeadScaleMax;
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
            GenerateMaskedMimicryConfig(configFile);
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
        }

        private static void GenerateMaskedMimicryConfig(ConfigFile configFile)
        {
            EnableRealisticMasked = configFile.Bind(
                MASKED_MIMICRY,
                "Enable Realistic Masked",
                DEFAULT_ENABLE_REALISTIC_MASKED,
                "Master switch for Realistic Masked (default false; client-side visual). Turning this ON enables all three sub-features below by default: (1) Cosmetics & Suit Mimicry, (2) Overhead Player Name, and (3) Talking Heads Voice Head Scaling (only active when BomBom-TalkingHeads is installed). Turning this OFF disables all Realistic Masked visual effects at once." +
                "\n[中文] 拟真假人总开关（仅客户端视觉，默认 false）：关闭时停用全部拟真假人视觉效果；开启总开关后，下方三级子开关默认全部开启——① 服饰与宇航服模仿、② 头顶显示玩家名字、③ 兼容 Talking Heads 说话头部缩放（未安装 Talking Heads 时自动不生效）。");
            SkinwalkerLogger.Log($"EnableRealisticMasked; VALUE LOADED FROM CONFIG: {EnableRealisticMasked.Value}");

            MaskedMimicPlayerCosmetics = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Mimic Player Cosmetics",
                DEFAULT_MASKED_MIMIC_COSMETICS,
                "Sub-option 1 of 'Enable Realistic Masked' (default true; client-side visual; takes effect only when 'Enable Realistic Masked' is true). Both naturally spawned and player-converted Masked enemies mimic a real connected player's cosmetics (compatible with MoreCompany, MoreCompanyCosmetics, and third-party bone-attached cosmetic mods)." +
                "\n[中文] 【拟真假人子开关 1 · 服饰】假人模仿玩家妆容（仅客户端视觉，默认 true，需开启总开关 Enable Realistic Masked 生效）：开启后，自然生成与玩家转化产生的假人都会模仿房内真实玩家的装饰妆容（兼容 MoreCompany 及第三方骨骼挂件装饰 Mod）；关闭后恢复原版或其他 Mod 默认外观，对后续生成的假人生效。");
            SkinwalkerLogger.Log($"MaskedMimicPlayerCosmetics; VALUE LOADED FROM CONFIG: {MaskedMimicPlayerCosmetics.Value}");

            MaskedMimicMatchSuit = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Match Player Suit",
                DEFAULT_MASKED_MATCH_SUIT,
                "Sub-option under Cosmetics (default true; client-side visual; takes effect only when 'Enable Realistic Masked' and 'Masked Mimic Player Cosmetics' are both true). Naturally spawned Masked enemies also wear the mimicked player's suit (compatible with More_Suits). Set false if you prefer MaskFixes/vanilla random suits." +
                "\n[中文] 【拟真假人子开关 1 · 宇航服】假人同步模仿玩家宇航服（默认 true，需同时开启总开关与 Masked Mimic Player Cosmetics 生效）：开启后自然生成的假人会穿上所模仿玩家的宇航服（兼容 More_Suits）；若希望保留原版或 MaskFixes 的随机宇航服可单独关闭。");
            SkinwalkerLogger.Log($"MaskedMimicMatchSuit; VALUE LOADED FROM CONFIG: {MaskedMimicMatchSuit.Value}");

            ShowMaskedPlayerNames = configFile.Bind(
                MASKED_MIMICRY,
                "Show Player Name Above Masked",
                DEFAULT_SHOW_MASKED_PLAYER_NAMES,
                "Sub-option 2 of 'Enable Realistic Masked' (default true; client-side visual; takes effect only when 'Enable Realistic Masked' is true). Shows the mimicked player's name above each Masked enemy's head (24m range with line-of-sight occlusion). Converted Masked enemies use their real mimickingPlayer; naturally spawned ones use the same stable player mapping as cosmetic mimicry." +
                "\nThe label is local-only and does not enter masked.meshRenderers." +
                "\n[中文] 【拟真假人子开关 2 · 名字】假人头顶显示玩家名字（仅客户端视觉，默认 true，需开启总开关 Enable Realistic Masked 生效）：在假人头顶显示其所模仿玩家的名字（支持 24m 距离与视线遮挡防隔墙透视）；玩家转化假人使用实际 mimickingPlayer，自然生成假人沿用与妆容模仿相同的稳定玩家映射。名牌仅本机可见，不写入假人渲染器列表。");
            SkinwalkerLogger.Log($"ShowMaskedPlayerNames; VALUE LOADED FROM CONFIG: {ShowMaskedPlayerNames.Value}");

            MaskedVoiceHeadScale = configFile.Bind(
                MASKED_MIMICRY,
                "Masked Voice Head Scale",
                DEFAULT_MASKED_VOICE_HEAD_SCALE,
                "Sub-option 3 of 'Enable Realistic Masked' (default true; client-side visual; takes effect ONLY when 'Enable Realistic Masked' is true AND BomBom-TalkingHeads is installed). While SkinwalkersCompat plays a mimicked voice clip on a Masked enemy, smoothly scales its spine.004 head bone from live speech amplitude, synced to Talking Heads' ScaleSpeed & AmplitudeMultiplier. Automatically inactive when Talking Heads is not installed." +
                "\n[中文] 【拟真假人子开关 3 · 兼容 Talking Heads】假人模仿语音时头部缩放（仅客户端视觉，默认 true，需开启总开关且已安装 BomBom-TalkingHeads 才生效；未安装时自动不生效）：检测到 Talking Heads 后，假人播放拟声时会同步其缩放速率与倍率，按实时语音振幅平滑放大并复原 spine.004 头部骨骼，不修改真人头部，也不联机同步缩放。");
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
