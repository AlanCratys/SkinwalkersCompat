namespace SkinwalkersCompat
{
    using BepInEx.Bootstrap;
    using System;
    using System.Reflection;

    /// <summary>
    /// Zero-hard-dependency, O(1) soft registration bridge for BMX.LobbyCompatibility (1.5.x).
    /// Registers SkinwalkersCompat as ClientOptional / VersionStrictness.None because the mod
    /// supports Host+Client sync, client-only local fallback, vanilla peers, and mixed v2.2/2.3/2.4 lobbies.
    /// </summary>
    internal static class LobbyCompatBridge
    {
        public const string LobbyCompatibilityGuid = "BMX.LobbyCompatibility";

        private static bool attempted;
        private static bool registered;

        public static bool IsRegistered => registered;

        public static bool TryRegister()
        {
            if (attempted)
            {
                return registered;
            }

            attempted = true;
            try
            {
                if (Chainloader.PluginInfos == null ||
                    !Chainloader.PluginInfos.TryGetValue(LobbyCompatibilityGuid, out var info) ||
                    info?.Instance == null)
                {
                    return false;
                }

                Assembly lcAsm = info.Instance.GetType().Assembly;
                if (TryRegisterWithAssembly(lcAsm, PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_VERSION, out string error))
                {
                    registered = true;
                    SkinwalkerLogger.Log(
                        $"[Compat] Registered with {LobbyCompatibilityGuid} (ClientOptional / None, v{PluginInfo.PLUGIN_VERSION}).");
                    return true;
                }

                if (!string.IsNullOrEmpty(error))
                {
                    SkinwalkerLogger.LogWarning($"[Compat] {LobbyCompatibilityGuid} registration skipped: {error}");
                }
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"[Compat] {LobbyCompatibilityGuid} registration skipped: {ex.Message}");
            }

            return false;
        }

        internal static bool TryRegisterWithAssembly(
            Assembly lcAsm,
            string pluginGuid,
            string pluginVersion,
            out string error)
        {
            error = null;
            if (lcAsm == null || string.IsNullOrWhiteSpace(pluginGuid) || string.IsNullOrWhiteSpace(pluginVersion))
            {
                error = "invalid arguments";
                return false;
            }

            try
            {
                Type helperType = lcAsm.GetType("LobbyCompatibility.Features.PluginHelper", throwOnError: false);
                Type levelType = lcAsm.GetType("LobbyCompatibility.Enums.CompatibilityLevel", throwOnError: false);
                Type strictType = lcAsm.GetType("LobbyCompatibility.Enums.VersionStrictness", throwOnError: false);
                if (helperType == null || levelType == null || strictType == null)
                {
                    error = "missing LobbyCompatibility API types";
                    return false;
                }

                MethodInfo register = helperType.GetMethod(
                    "RegisterPlugin",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string), typeof(Version), levelType, strictType },
                    null);
                if (register == null)
                {
                    error = "missing PluginHelper.RegisterPlugin(string, Version, CompatibilityLevel, VersionStrictness)";
                    return false;
                }

                Version ver = Version.TryParse(pluginVersion, out Version parsed) ? parsed : new Version(2, 4, 1);
                object levelVal = Enum.Parse(levelType, "ClientOptional", ignoreCase: false);
                object strictVal = Enum.Parse(strictType, "None", ignoreCase: false);
                register.Invoke(null, new object[] { pluginGuid, ver, levelVal, strictVal });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return false;
            }
        }
    }
}
