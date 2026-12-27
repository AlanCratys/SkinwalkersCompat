namespace SkinwalkersCompat
{
    using BepInEx.Configuration;
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using UnityEngine;

    internal readonly struct VanillaMoonSpec
    {
        public readonly string CanonicalKey;
        public readonly string ConfigKey;
        public readonly string ChineseName;

        public VanillaMoonSpec(string canonicalKey, string configKey, string chineseName)
        {
            CanonicalKey = canonicalKey;
            ConfigKey = configKey;
            ChineseName = chineseName;
        }
    }

    /// <summary>
    /// Pure-C# moon key normalization, override parser, and spawn probability math
    /// for per-moon Masked spawn rate control (zero UnityEngine dependency for offline tests).
    /// </summary>
    internal static class MaskedSpawnRateMath
    {
        public const int INHERIT_VALUE = -1;
        public const int MAX_OVERRIDE_CHARS = 4096;
        public const int MAX_OVERRIDE_ENTRIES = 128;

        public static readonly VanillaMoonSpec[] PlayableVanillaMoons =
        {
            new("experimentation", "41 Experimentation", "41 实验"),
            new("assurance", "220 Assurance", "220 保障"),
            new("vow", "56 Vow", "56 誓言"),
            new("offense", "21 Offense", "21 进攻"),
            new("march", "61 March", "61 三月"),
            new("adamance", "20 Adamance", "20 坚毅"),
            new("rend", "85 Rend", "85 撕裂"),
            new("dine", "7 Dine", "7 饕餮"),
            new("titan", "8 Titan", "8 泰坦"),
            new("artifice", "68 Artifice", "68 巧匠"),
            new("embrion", "5 Embrion", "5 胚胎"),
        };

        private static readonly HashSet<string> KnownPlayableVanillaKeys = BuildVanillaKeySet();

        private static HashSet<string> BuildVanillaKeySet()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < PlayableVanillaMoons.Length; i++)
            {
                set.Add(PlayableVanillaMoons[i].CanonicalKey);
            }
            return set;
        }

        public static string NormalizeMoonKey(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw.Trim();
            while (trimmed.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 7).TrimEnd();
            }

            int start = 0;
            while (start < trimmed.Length &&
                   (char.IsDigit(trimmed[start]) || trimmed[start] == '-' || trimmed[start] == ' ' || trimmed[start] == '_'))
            {
                start++;
            }

            string slice = start < trimmed.Length ? trimmed.Substring(start) : trimmed;
            string token = NormalizeAlnumLower(slice);
            if (token.Length == 0)
            {
                token = NormalizeAlnumLower(trimmed);
            }

            if (token.EndsWith("level", StringComparison.Ordinal) && token.Length > 5)
            {
                token = token.Substring(0, token.Length - 5);
            }

            if (token == "company" || token == "companybuilding" || token == "thecompanybuilding")
            {
                return "gordion";
            }

            return token;
        }

        public static bool IsSafeOrBlockedMoon(string planetName, string assetName)
        {
            string k1 = NormalizeMoonKey(planetName);
            string k2 = NormalizeMoonKey(assetName);
            return k1 == "gordion" || k2 == "gordion";
        }

        public static bool IsKnownPlayableVanillaMoon(string planetName, string assetName, out string canonicalKey)
        {
            string k1 = NormalizeMoonKey(planetName);
            if (k1.Length > 0 && KnownPlayableVanillaKeys.Contains(k1))
            {
                canonicalKey = k1;
                return true;
            }

            string k2 = NormalizeMoonKey(assetName);
            if (k2.Length > 0 && KnownPlayableVanillaKeys.Contains(k2))
            {
                canonicalKey = k2;
                return true;
            }

            canonicalKey = k1.Length > 0 ? k1 : k2;
            return false;
        }

        /// <summary>
        /// Parses entries like "Aquatis:20, Infernis:15%, modded:10, CustomMoon:0, Other:-1".
        /// Values clamp to [-1, 100]; -1 means inherit/vanilla, 0 disables Masked, 1-100 is target %.
        /// </summary>
        public static Dictionary<string, int> ParseMoonOverrides(string raw)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return map;
            }

            string bounded = raw.Length > MAX_OVERRIDE_CHARS ? raw.Substring(0, MAX_OVERRIDE_CHARS) : raw;
            string[] parts = bounded.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length && map.Count < MAX_OVERRIDE_ENTRIES; i++)
            {
                string entry = parts[i].Trim();
                int sep = entry.IndexOf(':');
                if (sep <= 0)
                {
                    sep = entry.IndexOf('=');
                }
                if (sep <= 0 || sep >= entry.Length - 1)
                {
                    continue;
                }

                string rawKey = entry.Substring(0, sep).Trim();
                string rawVal = entry.Substring(sep + 1).Trim();
                if (rawVal.EndsWith("%", StringComparison.Ordinal))
                {
                    rawVal = rawVal.Substring(0, rawVal.Length - 1).Trim();
                }

                string keyToken = NormalizeAlnumLower(rawKey);
                string key = (keyToken == "all" || keyToken == "modded" || keyToken == "vanilla")
                    ? keyToken
                    : NormalizeMoonKey(rawKey);
                if (key.Length == 0 || key == "gordion")
                {
                    continue;
                }

                if (rawVal.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                    rawVal.Equals("none", StringComparison.OrdinalIgnoreCase) ||
                    rawVal.Equals("disable", StringComparison.OrdinalIgnoreCase))
                {
                    map[key] = 0;
                    continue;
                }

                if (rawVal.Equals("default", StringComparison.OrdinalIgnoreCase) ||
                    rawVal.Equals("vanilla", StringComparison.OrdinalIgnoreCase) ||
                    rawVal.Equals("auto", StringComparison.OrdinalIgnoreCase))
                {
                    map[key] = INHERIT_VALUE;
                    continue;
                }

                if (int.TryParse(rawVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pct))
                {
                    map[key] = ClampPercent(pct);
                }
            }

            return map;
        }

        /// <summary>
        /// Resolves effective Masked spawn percentage for a moon (-1 = keep vanilla untouched, 0 = off, 1..100 = %).
        /// Precedence:
        /// 1) Per-moon vanilla slider (>= 0)
        /// 2) Explicit moon entry in custom override map (planet name or asset name)
        /// 3) Group entry in custom override map ("modded" / "vanilla" / "all")
        /// 4) Global default slider (>= 0)
        /// 5) -1 (leave moon untouched)
        /// </summary>
        public static int ResolveTargetPercent(
            bool featureEnabled,
            bool spawnEnemiesAndScrap,
            string planetName,
            string assetName,
            Func<string, int> getVanillaSliderPercent,
            IReadOnlyDictionary<string, int> overrideMap,
            int globalDefaultPercent)
        {
            if (!featureEnabled || !spawnEnemiesAndScrap || IsSafeOrBlockedMoon(planetName, assetName))
            {
                return INHERIT_VALUE;
            }

            bool isVanilla = IsKnownPlayableVanillaMoon(planetName, assetName, out string canonicalKey);
            if (isVanilla && getVanillaSliderPercent != null)
            {
                int slider = ClampPercent(getVanillaSliderPercent(canonicalKey));
                if (slider >= 0)
                {
                    return slider;
                }
            }

            if (overrideMap != null && overrideMap.Count > 0)
            {
                string planetKey = NormalizeMoonKey(planetName);
                if (planetKey.Length > 0 && overrideMap.TryGetValue(planetKey, out int byPlanet) && byPlanet >= 0)
                {
                    return ClampPercent(byPlanet);
                }

                string assetKey = NormalizeMoonKey(assetName);
                if (assetKey.Length > 0 && overrideMap.TryGetValue(assetKey, out int byAsset) && byAsset >= 0)
                {
                    return ClampPercent(byAsset);
                }

                string groupKey = isVanilla ? "vanilla" : "modded";
                if (overrideMap.TryGetValue(groupKey, out int byGroup) && byGroup >= 0)
                {
                    return ClampPercent(byGroup);
                }

                if (overrideMap.TryGetValue("all", out int byAll) && byAll >= 0)
                {
                    return ClampPercent(byAll);
                }
            }

            int globalClamped = ClampPercent(globalDefaultPercent);
            return globalClamped >= 0 ? globalClamped : INHERIT_VALUE;
        }

        public static bool ShouldReplaceVentWithMasked(
            int targetPercent,
            int roll0To99,
            bool ventAlreadyMasked,
            bool maskedSpawningDisabled,
            int currentMaskedSpawned,
            int maxMaskedCount,
            float currentIndoorPower,
            float maxIndoorPower,
            float origEnemyPower,
            float maskedEnemyPower)
        {
            if (targetPercent <= 0 || ventAlreadyMasked || maskedSpawningDisabled)
            {
                return false;
            }

            int cap = maxMaskedCount > 0 ? maxMaskedCount : 4;
            if (currentMaskedSpawned >= cap)
            {
                return false;
            }

            float projectedPower = currentIndoorPower - Math.Max(0f, origEnemyPower) + Math.Max(0f, maskedEnemyPower);
            if (maxIndoorPower > 0f && projectedPower > maxIndoorPower + 0.01f)
            {
                return false;
            }

            int clampedTarget = targetPercent > 100 ? 100 : targetPercent;
            return roll0To99 >= 0 && roll0To99 < clampedTarget;
        }

        public static int ClampPercent(int raw)
        {
            if (raw < INHERIT_VALUE) return INHERIT_VALUE;
            if (raw > 100) return 100;
            return raw;
        }

        private static string NormalizeAlnumLower(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToLowerInvariant(c));
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Host-only, 100% vanilla-client-safe per-moon Masked spawn probability controller.
    /// Never resizes SelectableLevel.Enemies (avoiding EnemyVent.SyncVentSpawnTimeClientRpc
    /// IndexOutOfRangeException on vanilla clients). Instead, when enabled for a moon:
    ///   1) On LoadNewLevel, snapshots and suppresses that moon's native Masked rarity (if any)
    ///      so probabilities never double-count, and resets Masked's daily numberSpawned counter
    ///      so Masked-less moons never stay stuck at MaxCount across days.
    ///   2) On RoundManager.SpawnEnemyFromVent (after RealisticMasked), rolls the exact configured
    ///      percentage for that moon while conserving indoor enemy power and MaxCount, spawning
    ///      via standard NGO SpawnEnemyGameObject(..., maskedType).
    /// Restores all snapshotted rarities immediately when disabled or reset to -1.
    /// </summary>
    internal static class MaskedSpawnRateController
    {
        private sealed class NativeRaritySnapshot
        {
            public readonly SelectableLevel Level;
            public readonly Dictionary<SpawnableEnemyWithRarity, int> OriginalRarities = new();

            public NativeRaritySnapshot(SelectableLevel level)
            {
                Level = level;
            }
        }

        private static readonly Dictionary<int, NativeRaritySnapshot> Snapshots = new();
        private static readonly System.Random SpawnRng = new();
        private static Harmony harmony;
        private static EnemyType cachedMaskedType;
        private static Dictionary<string, int> cachedModdedOverrides = new(StringComparer.Ordinal);
        private static string cachedModdedOverridesRaw;

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }

            try
            {
                harmony = new Harmony($"{PluginInfo.PLUGIN_GUID}.MaskedSpawnRate");

                var loadLevel = AccessTools.Method(typeof(RoundManager), nameof(RoundManager.LoadNewLevel));
                if (loadLevel != null)
                {
                    var hmLoad = new HarmonyMethod(typeof(MaskedSpawnRateController), nameof(BeforeLoadNewLevel))
                    {
                        priority = Priority.Last
                    };
                    harmony.Patch(loadLevel, prefix: hmLoad);
                }

                var spawnVent = AccessTools.Method(typeof(RoundManager), nameof(RoundManager.SpawnEnemyFromVent));
                if (spawnVent != null)
                {
                    var hmVent = new HarmonyMethod(typeof(MaskedSpawnRateController), nameof(BeforeSpawnEnemyFromVent))
                    {
                        priority = Priority.Low,
                        after = new[] { "com.alan_team.realisticmasked" }
                    };
                    harmony.Patch(spawnVent, prefix: hmVent);
                }

                var sorDestroy = AccessTools.Method(typeof(StartOfRound), "OnDestroy");
                if (sorDestroy != null)
                {
                    harmony.Patch(sorDestroy, postfix: new HarmonyMethod(typeof(MaskedSpawnRateController), nameof(AfterStartOfRoundDestroy)));
                }

                if (SkinwalkerConfig.BoundConfigFile != null)
                {
                    SkinwalkerConfig.BoundConfigFile.SettingChanged += OnConfigSettingChanged;
                }

                RefreshCachedOverrides();
                SkinwalkerLogger.Log("Installed MaskedSpawnRateController (default disabled; host-only).");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to install MaskedSpawnRateController: {ex.Message}");
            }
        }

        public static void Uninstall()
        {
            if (SkinwalkerConfig.BoundConfigFile != null)
            {
                SkinwalkerConfig.BoundConfigFile.SettingChanged -= OnConfigSettingChanged;
            }

            RestoreAllSnapshots();
            Snapshots.Clear();
            cachedMaskedType = null;

            if (harmony == null)
            {
                return;
            }

            try
            {
                harmony.UnpatchSelf();
            }
            catch
            {
                // Ignore shutdown unpatch errors.
            }
            finally
            {
                harmony = null;
            }
        }

        private static void OnConfigSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (e?.ChangedSetting?.Definition == null ||
                !string.Equals(e.ChangedSetting.Definition.Section, SkinwalkerConfig.MASKED_SPAWN_RATE, StringComparison.Ordinal))
            {
                return;
            }

            RefreshCachedOverrides();

            if (SkinwalkerConfig.EnableCustomMaskedSpawnRate == null || !SkinwalkerConfig.EnableCustomMaskedSpawnRate.Value)
            {
                RestoreAllSnapshots();
                return;
            }

            // If host adjusts spawn rates while in orbit, keep snapshots synchronized before landing.
            StartOfRound sor = StartOfRound.Instance;
            if (sor != null && sor.IsServer && sor.inShipPhase && sor.levels != null)
            {
                for (int i = 0; i < sor.levels.Length; i++)
                {
                    ApplyOrRestoreForLevel(sor.levels[i]);
                }
            }
        }

        private static void AfterStartOfRoundDestroy()
        {
            RestoreAllSnapshots();
            Snapshots.Clear();
            cachedMaskedType = null;
        }

        private static void BeforeLoadNewLevel(RoundManager __instance, SelectableLevel newLevel)
        {
            if (__instance == null || !__instance.IsServer || newLevel == null)
            {
                return;
            }

            RefreshCachedOverrides();

            if (SkinwalkerConfig.EnableCustomMaskedSpawnRate == null || !SkinwalkerConfig.EnableCustomMaskedSpawnRate.Value)
            {
                RestoreLevelSnapshot(newLevel);
                return;
            }

            ApplyOrRestoreForLevel(newLevel);

            // Reset Masked's daily spawn counter on Host so moons that do not list Masked in
            // SelectableLevel.Enemies never carry stale numberSpawned across consecutive days.
            EnemyType maskedType = ResolveMaskedEnemyType();
            if (maskedType != null)
            {
                maskedType.numberSpawned = 0;
                maskedType.hasSpawnedAtLeastOne = false;
            }
        }

        private static bool BeforeSpawnEnemyFromVent(RoundManager __instance, EnemyVent vent)
        {
            if (__instance == null || !__instance.IsServer || vent == null || __instance.currentLevel == null)
            {
                return true;
            }

            if (SkinwalkerConfig.EnableCustomMaskedSpawnRate == null || !SkinwalkerConfig.EnableCustomMaskedSpawnRate.Value)
            {
                return true;
            }

            SelectableLevel level = __instance.currentLevel;
            int targetPct = ResolveTargetPercentForLevel(level);
            if (targetPct <= 0)
            {
                return true;
            }

            EnemyType maskedType = ResolveMaskedEnemyType();
            if (maskedType == null || maskedType.enemyPrefab == null)
            {
                return true;
            }

            EnemyType origType = vent.enemyType;
            bool alreadyMasked = ReferenceEquals(origType, maskedType) ||
                                 (origType != null && origType.enemyPrefab != null && origType.enemyPrefab.GetComponent<MaskedPlayerEnemy>() != null);

            int roll = SpawnRng.Next(0, 100);
            float origPower = origType != null ? origType.PowerLevel : 0f;

            if (!MaskedSpawnRateMath.ShouldReplaceVentWithMasked(
                    targetPct,
                    roll,
                    alreadyMasked,
                    maskedType.spawningDisabled,
                    maskedType.numberSpawned,
                    maskedType.MaxCount,
                    __instance.currentEnemyPower,
                    __instance.currentMaxInsidePower,
                    origPower,
                    maskedType.PowerLevel))
            {
                return true;
            }

            if (origType != null)
            {
                origType.numberSpawned = Math.Max(0, origType.numberSpawned - 1);
                __instance.currentEnemyPower = Mathf.Max(0f, __instance.currentEnemyPower - origType.PowerLevel + maskedType.PowerLevel);
                __instance.currentEnemyPowerNoDeaths = Mathf.Max(0f, __instance.currentEnemyPowerNoDeaths - origType.PowerLevel + maskedType.PowerLevel);
            }
            else
            {
                __instance.currentEnemyPower += maskedType.PowerLevel;
                __instance.currentEnemyPowerNoDeaths += maskedType.PowerLevel;
            }

            maskedType.numberSpawned++;
            maskedType.hasSpawnedAtLeastOne = true;

            Vector3 pos = vent.floorNode != null ? vent.floorNode.position : vent.transform.position;
            float yRot = vent.floorNode != null ? vent.floorNode.eulerAngles.y : vent.transform.eulerAngles.y;

            __instance.SpawnEnemyGameObject(pos, yRot, 0, maskedType);
            vent.OpenVentClientRpc();
            vent.occupied = false;

            SkinwalkerLogger.LogVerbose(
                $"[MaskedSpawnRate] Replaced vent spawn on '{level.PlanetName}' ({origType?.enemyName ?? "unknown"} -> Masked, target={targetPct}%, spawned={maskedType.numberSpawned}/{maskedType.MaxCount}).");
            return false;
        }

        private static void ApplyOrRestoreForLevel(SelectableLevel level)
        {
            if (level == null || level.Enemies == null || level.Enemies.Count == 0)
            {
                return;
            }

            int targetPct = ResolveTargetPercentForLevel(level);
            if (targetPct < 0)
            {
                RestoreLevelSnapshot(level);
                return;
            }

            bool hasOtherEnemy = false;
            bool hasMaskedEntry = false;
            for (int i = 0; i < level.Enemies.Count; i++)
            {
                SpawnableEnemyWithRarity entry = level.Enemies[i];
                if (entry == null || entry.enemyType == null)
                {
                    continue;
                }

                if (IsMaskedEnemyType(entry.enemyType))
                {
                    hasMaskedEntry = true;
                }
                else if (entry.rarity > 0)
                {
                    hasOtherEnemy = true;
                }
            }

            if (!hasMaskedEntry)
            {
                return;
            }

            // Only suppress native Masked rarity when at least one other indoor enemy exists to populate vents
            // (so vanilla vent assignment keeps valid indices for vanilla clients without double-rolling Masked).
            if (!hasOtherEnemy && targetPct > 0)
            {
                RestoreLevelSnapshot(level);
                return;
            }

            NativeRaritySnapshot snap = EnsureSnapshot(level);
            foreach (SpawnableEnemyWithRarity entry in snap.OriginalRarities.Keys)
            {
                entry.rarity = 0;
            }
        }

        private static NativeRaritySnapshot EnsureSnapshot(SelectableLevel level)
        {
            int id = level.GetInstanceID();
            if (Snapshots.TryGetValue(id, out NativeRaritySnapshot existing))
            {
                return existing;
            }

            var snap = new NativeRaritySnapshot(level);
            if (level.Enemies != null)
            {
                for (int i = 0; i < level.Enemies.Count; i++)
                {
                    SpawnableEnemyWithRarity entry = level.Enemies[i];
                    if (entry != null && IsMaskedEnemyType(entry.enemyType) && !snap.OriginalRarities.ContainsKey(entry))
                    {
                        snap.OriginalRarities[entry] = entry.rarity;
                    }
                }
            }

            Snapshots[id] = snap;
            return snap;
        }

        private static void RestoreLevelSnapshot(SelectableLevel level)
        {
            if (level == null || !Snapshots.TryGetValue(level.GetInstanceID(), out NativeRaritySnapshot snap))
            {
                return;
            }

            foreach (KeyValuePair<SpawnableEnemyWithRarity, int> kvp in snap.OriginalRarities)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.rarity = kvp.Value;
                }
            }
        }

        private static void RestoreAllSnapshots()
        {
            foreach (NativeRaritySnapshot snap in Snapshots.Values)
            {
                if (snap?.Level == null)
                {
                    continue;
                }

                foreach (KeyValuePair<SpawnableEnemyWithRarity, int> kvp in snap.OriginalRarities)
                {
                    if (kvp.Key != null)
                    {
                        kvp.Key.rarity = kvp.Value;
                    }
                }
            }
        }

        private static int ResolveTargetPercentForLevel(SelectableLevel level)
        {
            if (level == null)
            {
                return MaskedSpawnRateMath.INHERIT_VALUE;
            }

            bool enabled = SkinwalkerConfig.EnableCustomMaskedSpawnRate != null &&
                           SkinwalkerConfig.EnableCustomMaskedSpawnRate.Value;
            int globalPct = SkinwalkerConfig.DefaultMaskedSpawnChance != null
                ? SkinwalkerConfig.DefaultMaskedSpawnChance.Value
                : MaskedSpawnRateMath.INHERIT_VALUE;

            return MaskedSpawnRateMath.ResolveTargetPercent(
                enabled,
                level.spawnEnemiesAndScrap,
                level.PlanetName,
                level.name,
                SkinwalkerConfig.GetVanillaMoonMaskedChance,
                cachedModdedOverrides,
                globalPct);
        }

        private static void RefreshCachedOverrides()
        {
            string raw = SkinwalkerConfig.ModdedMoonsMaskedChance != null
                ? SkinwalkerConfig.ModdedMoonsMaskedChance.Value ?? string.Empty
                : string.Empty;
            if (string.Equals(raw, cachedModdedOverridesRaw, StringComparison.Ordinal))
            {
                return;
            }

            cachedModdedOverridesRaw = raw;
            cachedModdedOverrides = MaskedSpawnRateMath.ParseMoonOverrides(raw);
        }

        private static EnemyType ResolveMaskedEnemyType()
        {
            if (cachedMaskedType != null && cachedMaskedType.enemyPrefab != null)
            {
                return cachedMaskedType;
            }

            StartOfRound sor = StartOfRound.Instance;
            if (sor != null && sor.levels != null)
            {
                for (int i = 0; i < sor.levels.Length; i++)
                {
                    SelectableLevel lvl = sor.levels[i];
                    if (lvl == null || lvl.Enemies == null) continue;
                    for (int j = 0; j < lvl.Enemies.Count; j++)
                    {
                        EnemyType et = lvl.Enemies[j]?.enemyType;
                        if (IsMaskedEnemyType(et))
                        {
                            cachedMaskedType = et;
                            return et;
                        }
                    }
                }
            }

            EnemyType[] all = Resources.FindObjectsOfTypeAll<EnemyType>();
            for (int i = 0; i < all.Length; i++)
            {
                if (IsMaskedEnemyType(all[i]))
                {
                    cachedMaskedType = all[i];
                    return cachedMaskedType;
                }
            }

            return null;
        }

        private static bool IsMaskedEnemyType(EnemyType enemyType)
        {
            return enemyType != null &&
                   enemyType.enemyPrefab != null &&
                   enemyType.enemyPrefab.GetComponent<MaskedPlayerEnemy>() != null;
        }
    }
}
