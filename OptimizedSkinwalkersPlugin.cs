namespace SkinwalkersCompat
{
    using BepInEx;
    using Dissonance;
    using System;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    [BepInIncompatibility("lynxdev.OptimizedSkinwalkers")]
    [BepInIncompatibility("RugbugRedfern.SkinwalkerMod")]
    public class SkinwalkersCompatPlugin : BaseUnityPlugin
    {
        public static SkinwalkersCompatPlugin Instance { get; private set; }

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

            SkinwalkerLogger.Initialize(PluginInfo.PLUGIN_GUID);
            SkinwalkerLogger.Log($"{PluginInfo.PLUGIN_NAME} STARTING UP v{PluginInfo.PLUGIN_VERSION}");

            SkinwalkerConfig.InitConfig(Config);

            if (SkinwalkerConfig.VoiceLineFrequency.Value <= 0f)
            {
                SkinwalkerLogger.LogWarning("VoiceLineFrequency set to <= 0. Aborting mod initialization");
                return;
            }

            CreateSkinwalkerModPersistent();
            DiagnosticWavGuard.Install();
            SetDissonanceLogLevel();

            SceneManager.sceneLoaded += SkinwalkerNetworkManagerHandler.OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SkinwalkerNetworkManagerHandler.OnSceneLoaded;
            DiagnosticWavGuard.Uninstall();
        }

        private void SetDissonanceLogLevel()
        {
            foreach (LogCategory category in Enum.GetValues(typeof(LogCategory)))
            {
                if (category == LogCategory.Core)
                {
                    continue;
                }

                Logs.SetLogLevel(category, Dissonance.LogLevel.Error);
            }
        }

        private void CreateSkinwalkerModPersistent()
        {
            GameObject modPersistent = new("SkinwalkersCompat Mod");
            modPersistent.AddComponent<SkinwalkerModPersistent>();
            modPersistent.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(modPersistent);
        }
    }
}
