namespace SkinwalkersCompat
{
    using BepInEx;
    using Dissonance;
    using System;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    [BepInDependency(LobbyCompatBridge.LobbyCompatibilityGuid, BepInDependency.DependencyFlags.SoftDependency)]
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
            MirageCompatGuard.EnsureInitialized();
            LobbyCompatBridge.TryRegister();
            MaskedCosmeticMimicry.Install();
            MaskedPresentation.Install();
            MaskedSpawnRateController.Install();

            if (SkinwalkerConfig.VoiceLineFrequency.Value <= 0f)
            {
                SkinwalkerLogger.LogWarning("VoiceLineFrequency set to <= 0. Skipping voice mimicry initialization (Masked cosmetic mimicry remains governed by its own toggle).");
                return;
            }

            MemoryVoiceCapture.Install();
            DiagnosticWavGuard.Install();
            CreateSkinwalkerModPersistent();
            SetDissonanceLogLevel();

            SceneManager.sceneLoaded += SkinwalkerNetworkManagerHandler.OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SkinwalkerNetworkManagerHandler.OnSceneLoaded;
            MemoryVoiceCapture.Uninstall();
            DiagnosticWavGuard.Uninstall();
            MaskedCosmeticMimicry.Uninstall();
            MaskedPresentation.Uninstall();
            MaskedSpawnRateController.Uninstall();
            OpusNativeCodec.ReleaseCachedHandles();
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
