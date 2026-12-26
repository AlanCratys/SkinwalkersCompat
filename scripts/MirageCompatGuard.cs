namespace SkinwalkersCompat
{
    using BepInEx;
    using BepInEx.Bootstrap;
    using System;
    using System.IO;

    /// <summary>
    /// Zero-hot-path-reflection soft compatibility guard for qwbarch.Mirage (e.g. LITE_V81 modpack).
    /// Prevents double visual hijacking and overlapping overhead nameplates when Mirage's own
    /// masked visuals or player name tags are enabled, while preserving SkinwalkersCompat voice mimicry.
    /// </summary>
    internal static class MirageCompatGuard
    {
        public const string MiragePluginGuid = "qwbarch.Mirage";

        private static bool initialized;
        private static bool mirageInstalled;
        private static bool yieldMaskedVisuals;
        private static bool yieldMaskedNameplate;
        private static bool mirageVoiceActive;

        public static bool IsMirageInstalled
        {
            get
            {
                EnsureInitialized();
                return mirageInstalled;
            }
        }

        public static bool ShouldYieldMaskedVisuals
        {
            get
            {
                EnsureInitialized();
                return yieldMaskedVisuals;
            }
        }

        public static bool ShouldYieldMaskedNameplate
        {
            get
            {
                EnsureInitialized();
                return yieldMaskedNameplate;
            }
        }

        public static void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            try
            {
                mirageInstalled = Chainloader.PluginInfos != null &&
                                  Chainloader.PluginInfos.ContainsKey(MiragePluginGuid);
                if (!mirageInstalled)
                {
                    return;
                }

                // Conservative defaults matching Mirage 1.29.x if Mirage.General.cfg hasn't been written yet.
                bool copyVisuals = true;
                bool enableNameTags = true;
                bool voiceActive = true;

                string cfgPath = Path.Combine(Paths.ConfigPath, "Mirage.General.cfg");
                if (File.Exists(cfgPath))
                {
                    string text = File.ReadAllText(cfgPath);
                    ParseMirageGeneralConfig(text, out copyVisuals, out enableNameTags, out voiceActive);
                }

                yieldMaskedVisuals = copyVisuals;
                yieldMaskedNameplate = enableNameTags;
                mirageVoiceActive = voiceActive;

                SkinwalkerLogger.Log(
                    $"[Compat] Detected {MiragePluginGuid}: yieldVisuals={yieldMaskedVisuals}, yieldNameplate={yieldMaskedNameplate}, mirageVoiceActive={mirageVoiceActive}.");
                if (mirageVoiceActive)
                {
                    SkinwalkerLogger.LogWarning(
                        "[Compat] Mirage voice mimicry is also active in Mirage.General.cfg; set Mirage 'Mimic chance (masked enemies)' and '(non-masked enemies)' to 0 (or disable overlapping enemies) to avoid double voice mimicry.");
                }
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"[Compat] Mirage probe skipped: {ex.Message}");
            }
        }

        /// <summary>
        /// Pure-C# parser for Mirage.General.cfg (safe for offline unit tests).
        /// </summary>
        internal static void ParseMirageGeneralConfig(
            string content,
            out bool copyMaskedVisuals,
            out bool enablePlayerNameTags,
            out bool mirageVoiceMimicActive)
        {
            copyMaskedVisuals = true;
            enablePlayerNameTags = true;
            int maskedChance = 100;
            int nonMaskedChance = 80;

            if (!string.IsNullOrEmpty(content))
            {
                using StringReader sr = new(content);
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed[0] == '#' || trimmed[0] == '[')
                    {
                        continue;
                    }

                    int eq = trimmed.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = trimmed.Substring(0, eq).Trim();
                    string val = trimmed.Substring(eq + 1).Trim();

                    if (string.Equals(key, "Copy masked visuals", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(val, out bool b)) copyMaskedVisuals = b;
                    }
                    else if (string.Equals(key, "Enable player name tags", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(val, out bool b)) enablePlayerNameTags = b;
                    }
                    else if (string.Equals(key, "Mimic chance (masked enemies)", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(val, out int n)) maskedChance = n;
                    }
                    else if (string.Equals(key, "Mimic chance (non-masked enemies)", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(val, out int n)) nonMaskedChance = n;
                    }
                }
            }

            mirageVoiceMimicActive = maskedChance > 0 || nonMaskedChance > 0;
        }
    }
}
