namespace SkinwalkersCompat
{
    using BepInEx.Bootstrap;
    using GameNetcodeStuff;
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using TMPro;
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Client-side Masked presentation: a world-space name label above the head and
    /// Talking-Heads-style head scaling while this mod plays a mimicked voice clip.
    /// Both effects are intentionally independent from cosmetic mimicry and never
    /// synchronize transforms or UI state over the network.
    /// </summary>
    internal static class MaskedPresentation
    {
        private const float DefaultHeadScaleResponse = 20f;
        private const float NameHeightOffset = 0.56f;
        private const float NameHeadScaleLift = 0.24f;
        private const float MaxNameDistance = 24f;
        private const string HeadBoneName = "spine.004";

        private static Harmony harmony;

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }

            try
            {
                harmony = new Harmony($"{PluginInfo.PLUGIN_GUID}.MaskedPresentation");
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.Start), nameof(MaskedStartPostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.SetEnemyOutside), nameof(MaskedSetEnemyOutsidePostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.SetVisibilityOfMaskedEnemy), nameof(MaskedSetVisibilityPostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.KillEnemy), nameof(MaskedKillEnemyPostfix));
                SkinwalkerLogger.Log("Installed MaskedPresentation hooks.");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to install MaskedPresentation: {ex.Message}");
            }
        }

        public static void Uninstall()
        {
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

        internal static void NotifyVoicePlayback(EnemyAI enemy, AudioClip clip)
        {
            if (enemy is not MaskedPlayerEnemy masked || clip == null)
            {
                return;
            }

            if (!IsHeadScaleEnabled() || !TalkingHeadsBridge.IsAvailable())
            {
                return;
            }

            EnsureController(masked).PlayVoiceClip(clip);
        }

        private static void PatchMaskedPostfix(string targetMethodName, string postfixMethodName)
        {
            MethodInfo target = AccessTools.Method(typeof(MaskedPlayerEnemy), targetMethodName);
            MethodInfo postfix = AccessTools.Method(typeof(MaskedPresentation), postfixMethodName);
            if (target == null || postfix == null)
            {
                SkinwalkerLogger.LogWarning($"MaskedPresentation skipped missing target {targetMethodName}.");
                return;
            }

            HarmonyMethod hm = new(postfix)
            {
                priority = Priority.Last
            };
            harmony.Patch(target, postfix: hm);
        }

        private static void MaskedStartPostfix(MaskedPlayerEnemy __instance)
        {
            if (__instance != null)
            {
                EnsureController(__instance).RefreshPresentation();
            }
        }

        private static void MaskedSetEnemyOutsidePostfix(MaskedPlayerEnemy __instance)
        {
            if (__instance != null)
            {
                EnsureController(__instance).RefreshPresentation();
            }
        }

        private static void MaskedSetVisibilityPostfix(MaskedPlayerEnemy __instance)
        {
            if (__instance != null)
            {
                EnsureController(__instance).RefreshPresentation();
            }
        }

        private static void MaskedKillEnemyPostfix(MaskedPlayerEnemy __instance)
        {
            if (__instance != null)
            {
                EnsureController(__instance).OnEnemyKilled();
            }
        }

        private static bool IsMasterEnabled()
        {
            return SkinwalkerConfig.EnableRealisticMasked != null &&
                   SkinwalkerConfig.EnableRealisticMasked.Value;
        }

        private static bool IsNameEnabled()
        {
            return IsMasterEnabled() &&
                   SkinwalkerConfig.ShowMaskedPlayerNames != null &&
                   SkinwalkerConfig.ShowMaskedPlayerNames.Value &&
                   !MirageCompatGuard.ShouldYieldMaskedNameplate;
        }

        private static bool IsHeadScaleEnabled()
        {
            return MaskedCosmeticMimicry.IsEnabled() &&
                   SkinwalkerConfig.MaskedVoiceHeadScale != null &&
                   SkinwalkerConfig.MaskedVoiceHeadScale.Value;
        }

        private static float GetHeadScaleStrength()
        {
            return SkinwalkerConfig.MaskedVoiceHeadScaleStrength != null
                ? Mathf.Max(0f, SkinwalkerConfig.MaskedVoiceHeadScaleStrength.Value)
                : 2.5f;
        }

        private static MaskedPresentationController EnsureController(MaskedPlayerEnemy masked)
        {
            MaskedPresentationController controller = masked.GetComponent<MaskedPresentationController>();
            if (controller == null)
            {
                controller = masked.gameObject.AddComponent<MaskedPresentationController>();
            }
            return controller;
        }

        private const float EnvelopeRateHz = 20f;
        private const float OcclusionCheckInterval = 0.08f;

        internal static float[] BuildAmplitudeEnvelope(float[] samples, int channels, int sampleRate)
        {
            if (samples == null || samples.Length == 0 || channels <= 0 || sampleRate <= 0)
            {
                return null;
            }

            int totalFrames = samples.Length / channels;
            if (totalFrames <= 0)
            {
                return null;
            }

            int framesPerBin = Math.Max(1, (int)Math.Round(sampleRate / EnvelopeRateHz));
            int binCount = Math.Max(1, (totalFrames + framesPerBin - 1) / framesPerBin);
            float[] envelope = new float[binCount];

            for (int b = 0; b < binCount; b++)
            {
                int startFrame = b * framesPerBin;
                int endFrame = Math.Min(totalFrames, startFrame + framesPerBin);
                int sampleStart = startFrame * channels;
                int sampleEnd = endFrame * channels;
                int count = sampleEnd - sampleStart;
                if (count <= 0)
                {
                    continue;
                }

                double sumSq = 0d;
                for (int i = sampleStart; i < sampleEnd; i++)
                {
                    double s = samples[i];
                    sumSq += s * s;
                }

                envelope[b] = Mathf.Clamp01((float)Math.Sqrt(sumSq / count));
            }

            return envelope;
        }

        internal sealed class MaskedPresentationController : MonoBehaviour
        {
            private sealed class VoicePulse
            {
                public AudioClip Clip;
                public float StartTime;
                public float Duration;
                public float[] Envelope;
            }

            private readonly List<VoicePulse> voicePulses = new();
            private MaskedPlayerEnemy masked;
            private MaskedCosmeticMimicry.MaskedCosmeticMimicController cachedCosmeticController;
            private Transform headAnchor;
            private Transform headScaleTarget;
            private Vector3 headScaleBaseline = Vector3.one;
            private Vector3 lastWrittenHeadScale = Vector3.one;
            private bool hasHeadScaleBaseline;
            private bool hasWrittenHeadScale;
            private float appliedHeadScaleMultiplier = 1f;
            private float extraHeadScale;

            private GameObject nameLabelObject;
            private TextMeshPro nameLabel;
            private string displayedName;
            private bool cachedOccluded;
            private float nextOcclusionCheckTime;
            private bool warnedAboutHeadBone;
            private bool warnedAboutLabel;

            private void Awake()
            {
                masked = GetComponent<MaskedPlayerEnemy>();
                cachedCosmeticController = GetComponent<MaskedCosmeticMimicry.MaskedCosmeticMimicController>();
            }

            public void RefreshPresentation()
            {
                if (masked == null)
                {
                    masked = GetComponent<MaskedPlayerEnemy>();
                }
                if (cachedCosmeticController == null && masked != null)
                {
                    cachedCosmeticController = masked.GetComponent<MaskedCosmeticMimicry.MaskedCosmeticMimicController>();
                }
                nextOcclusionCheckTime = 0f;
            }

            public void PlayVoiceClip(AudioClip clip)
            {
                if (clip == null || clip.length <= 0.01f)
                {
                    return;
                }

                float now = Time.time;
                for (int i = voicePulses.Count - 1; i >= 0; i--)
                {
                    VoicePulse existing = voicePulses[i];
                    if (existing.Clip == clip && now - existing.StartTime < 0.05f)
                    {
                        return;
                    }
                }

                float[] envelope = TryPrecomputeClipEnvelope(clip);
                voicePulses.Add(new VoicePulse
                {
                    Clip = clip,
                    StartTime = now,
                    Duration = clip.length,
                    Envelope = envelope
                });
                ulong id = masked != null && masked.NetworkObject != null
                    ? masked.NetworkObject.NetworkObjectId
                    : (ulong)(uint)GetInstanceID();
                SkinwalkerLogger.LogVerbose(
                    $"[MaskedPresentation] Masked #{id} voice head pulse queued (duration={clip.length:F2}s).");
            }

            private static float[] TryPrecomputeClipEnvelope(AudioClip clip)
            {
                if (clip == null || clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
                {
                    return null;
                }

                int maxFrames = Math.Min(clip.samples, clip.frequency * 8);
                if (maxFrames <= 0)
                {
                    return null;
                }

                try
                {
                    float[] pcm = new float[maxFrames * clip.channels];
                    if (!clip.GetData(pcm, 0))
                    {
                        return null;
                    }

                    return BuildAmplitudeEnvelope(pcm, clip.channels, clip.frequency);
                }
                catch
                {
                    return null;
                }
            }

            public void OnEnemyKilled()
            {
                voicePulses.Clear();
                extraHeadScale = 0f;
                ApplyHeadScale(1f);
                HideNameLabel();
            }

            private void LateUpdate()
            {
                if (masked == null)
                {
                    return;
                }

                if (masked.isEnemyDead)
                {
                    voicePulses.Clear();
                }

                UpdateHeadScale();
                UpdateNameLabel();
            }

            private void OnDisable()
            {
                HideNameLabel();
            }

            private void OnDestroy()
            {
                RestoreHeadScale();
                if (nameLabelObject != null)
                {
                    Destroy(nameLabelObject);
                    nameLabelObject = null;
                    nameLabel = null;
                }
            }

            private void UpdateHeadScale()
            {
                float targetExtraScale = 0f;
                float now = Time.time;
                float strength = GetHeadScaleStrength();
                bool hasTalkingHeads = TalkingHeadsBridge.TryGetSettings(out float thSpeed, out float thMult);
                bool canScale = hasTalkingHeads && IsHeadScaleEnabled() && !masked.isEnemyDead;
                float responseSpeed = hasTalkingHeads ? Mathf.Clamp(thSpeed, 1f, 200f) : DefaultHeadScaleResponse;
                float effectiveStrength = hasTalkingHeads
                    ? Mathf.Max(0f, thMult) * (strength / SkinwalkerConfig.DEFAULT_MASKED_VOICE_HEAD_SCALE_STRENGTH)
                    : 0f;

                for (int i = voicePulses.Count - 1; i >= 0; i--)
                {
                    VoicePulse pulse = voicePulses[i];
                    float elapsed = now - pulse.StartTime;
                    if (pulse.Clip == null || elapsed >= pulse.Duration)
                    {
                        voicePulses.RemoveAt(i);
                        continue;
                    }

                    if (!canScale || effectiveStrength <= 0f)
                    {
                        continue;
                    }

                    float progress = Mathf.Clamp01(elapsed / pulse.Duration);
                    float amplitude = SamplePulseAmplitude(pulse, progress, elapsed);
                    float maxExtraScale = SkinwalkerConfig.MaskedVoiceHeadScaleMax != null
                        ? Mathf.Clamp(SkinwalkerConfig.MaskedVoiceHeadScaleMax.Value, 0f, 2f)
                        : 0.8f;
                    targetExtraScale = Mathf.Max(targetExtraScale, Mathf.Min(amplitude * effectiveStrength, maxExtraScale));
                }

                if (!canScale)
                {
                    targetExtraScale = 0f;
                }

                extraHeadScale = Mathf.MoveTowards(
                    extraHeadScale,
                    targetExtraScale,
                    responseSpeed * Time.deltaTime);
                ApplyHeadScale(1f + extraHeadScale);
            }

            private static float SamplePulseAmplitude(VoicePulse pulse, float progress, float elapsed)
            {
                float[] env = pulse.Envelope;
                if (env != null && env.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(progress * env.Length), 0, env.Length - 1);
                    return env[idx];
                }

                return FallbackAmplitude(elapsed);
            }

            private static float FallbackAmplitude(float elapsed)
            {
                // Speech-like fallback for streamed clips whose PCM cannot be read with GetData.
                float syllable = 0.72f + 0.28f * Mathf.Sin(elapsed * 23f) * Mathf.Sin(elapsed * 23f);
                return 0.15f * syllable;
            }

            private void ApplyHeadScale(float multiplier)
            {
                Transform target = ResolveHeadScaleTarget();
                if (target == null)
                {
                    return;
                }

                multiplier = Mathf.Max(0.05f, multiplier);
                bool isIdentity = Mathf.Abs(multiplier - 1f) < 0.0005f;
                if (isIdentity && Mathf.Abs(appliedHeadScaleMultiplier - 1f) < 0.0005f && !hasWrittenHeadScale)
                {
                    return;
                }

                Vector3 current = target.localScale;
                if (!hasHeadScaleBaseline)
                {
                    headScaleBaseline = IsFinite(current) ? current : Vector3.one;
                    hasHeadScaleBaseline = true;
                }
                else if (hasWrittenHeadScale && (current - lastWrittenHeadScale).sqrMagnitude > 0.000001f)
                {
                    // Animator or another mod wrote a fresh unscaled value this frame; adopt it as the new baseline.
                    if (IsFinite(current))
                    {
                        headScaleBaseline = current;
                    }
                }
                else if (!hasWrittenHeadScale && IsFinite(current))
                {
                    headScaleBaseline = current;
                }

                Vector3 targetScale = isIdentity ? headScaleBaseline : headScaleBaseline * multiplier;
                if (IsFinite(targetScale))
                {
                    target.localScale = targetScale;
                    lastWrittenHeadScale = targetScale;
                }

                appliedHeadScaleMultiplier = isIdentity ? 1f : multiplier;
                hasWrittenHeadScale = !isIdentity;
            }

            private void RestoreHeadScale()
            {
                Transform target = headScaleTarget;
                if (target != null && hasHeadScaleBaseline && hasWrittenHeadScale)
                {
                    if ((target.localScale - lastWrittenHeadScale).sqrMagnitude <= 0.000001f && IsFinite(headScaleBaseline))
                    {
                        target.localScale = headScaleBaseline;
                    }
                }

                hasHeadScaleBaseline = false;
                hasWrittenHeadScale = false;
                appliedHeadScaleMultiplier = 1f;
                lastWrittenHeadScale = Vector3.one;
                extraHeadScale = 0f;
            }

            private static bool IsFinite(Vector3 value)
            {
                return !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z) &&
                       !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
            }

            private Transform ResolveHeadScaleTarget()
            {
                if (headScaleTarget != null)
                {
                    return headScaleTarget;
                }

                Transform metarig = ResolveMetarig();
                headScaleTarget = FindChildExactName(metarig, HeadBoneName);
                if (headScaleTarget == null)
                {
                    // Masked.headTransform is the game's own head anchor and is a safe last resort.
                    headScaleTarget = masked != null ? masked.headTransform : null;
                }

                if (headScaleTarget == null && !warnedAboutHeadBone)
                {
                    warnedAboutHeadBone = true;
                    SkinwalkerLogger.LogWarning("[MaskedPresentation] Could not find spine.004 or headTransform on a Masked enemy.");
                }

                hasHeadScaleBaseline = false;
                return headScaleTarget;
            }

            private Transform ResolveHeadAnchor()
            {
                if (headAnchor != null)
                {
                    return headAnchor;
                }

                if (masked != null && masked.headTransform != null)
                {
                    headAnchor = masked.headTransform;
                    return headAnchor;
                }

                headAnchor = FindChildExactName(ResolveMetarig(), HeadBoneName);
                return headAnchor;
            }

            private Transform ResolveMetarig()
            {
                if (masked == null)
                {
                    return null;
                }

                Transform model = masked.transform.Find("ScavengerModel");
                return model != null ? model.Find("metarig") : null;
            }

            private static Transform FindChildExactName(Transform root, string wantedName)
            {
                if (root == null)
                {
                    return null;
                }

                if (string.Equals(root.name, wantedName, StringComparison.OrdinalIgnoreCase))
                {
                    return root;
                }

                for (int i = 0; i < root.childCount; i++)
                {
                    Transform found = FindChildExactName(root.GetChild(i), wantedName);
                    if (found != null)
                    {
                        return found;
                    }
                }

                return null;
            }

            private void UpdateNameLabel()
            {
                if (!IsNameEnabled() ||
                    masked == null ||
                    masked.isEnemyDead ||
                    !MaskedCosmeticMimicry.GetMaskedEnemyEnabled(masked))
                {
                    HideNameLabel();
                    return;
                }

                PlayerControllerB target = cachedCosmeticController != null
                    ? cachedCosmeticController.Target
                    : MaskedCosmeticMimicry.GetPresentationTarget(masked);
                string username = target != null ? target.playerUsername : null;
                if (string.IsNullOrWhiteSpace(username))
                {
                    HideNameLabel();
                    return;
                }

                Transform anchor = ResolveHeadAnchor();
                Camera camera = ResolveLocalCamera();
                if (anchor == null || camera == null)
                {
                    HideNameLabel();
                    return;
                }

                Vector3 labelPosition = anchor.position + Vector3.up * (NameHeightOffset + extraHeadScale * NameHeadScaleLift);
                Vector3 camPos = camera.transform.position;
                if ((labelPosition - camPos).sqrMagnitude > MaxNameDistance * MaxNameDistance)
                {
                    HideNameLabel();
                    return;
                }

                float unscaledNow = Time.unscaledTime;
                if (unscaledNow >= nextOcclusionCheckTime)
                {
                    nextOcclusionCheckTime = unscaledNow + OcclusionCheckInterval;
                    cachedOccluded = IsOccludedFromCamera(camPos, anchor.position);
                }

                if (cachedOccluded)
                {
                    HideNameLabel();
                    return;
                }

                if (!EnsureNameLabel())
                {
                    return;
                }

                if (!nameLabelObject.activeSelf)
                {
                    nameLabelObject.SetActive(true);
                }

                if (!string.Equals(displayedName, username, StringComparison.Ordinal))
                {
                    displayedName = username;
                    nameLabel.richText = false;
                    nameLabel.text = username;
                    nameLabel.ForceMeshUpdate();
                }

                nameLabelObject.transform.position = labelPosition;
                Vector3 toCamera = labelPosition - camera.transform.position;
                if (toCamera.sqrMagnitude > 0.0001f)
                {
                    nameLabelObject.transform.rotation =
                        Quaternion.LookRotation(toCamera, camera.transform.up);
                }
            }

            private bool EnsureNameLabel()
            {
                if (nameLabelObject != null && nameLabel != null)
                {
                    return true;
                }

                try
                {
                    // TextMeshPro is a MaskableGraphic and therefore requires a RectTransform from creation.
                    // Use the player-name convention so localization skips real usernames.
                    GameObject labelObject = new("PlayerNameText", typeof(RectTransform));
                    TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
                    TMP_FontAsset font = ResolvePlayerNameFont();
                    if (font != null)
                    {
                        label.font = font;
                    }

                    label.fontSize = 36f;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 18f;
                    label.fontSizeMax = 36f;
                    label.enableWordWrapping = false;
                    label.alignment = TextAlignmentOptions.Center;
                    label.overflowMode = TextOverflowModes.Overflow;
                    label.richText = false;
                    label.color = new Color(1f, 0.96f, 0.82f, 0.98f);
                    label.outlineColor = new Color32(0, 0, 0, 255);
                    label.outlineWidth = 0.22f;
                    label.rectTransform.sizeDelta = new Vector2(80f, 10f);
                    label.transform.localScale = Vector3.one * 0.025f;
                    label.ForceMeshUpdate();

                    Renderer renderer = label.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }

                    nameLabelObject = labelObject;
                    nameLabel = label;
                    displayedName = null;
                    warnedAboutLabel = false;
                    ulong id = masked != null && masked.NetworkObject != null
                        ? masked.NetworkObject.NetworkObjectId
                        : (ulong)(uint)GetInstanceID();
                    SkinwalkerLogger.Log($"[MaskedPresentation] Masked #{id} overhead name label created.");
                    return true;
                }
                catch (Exception ex)
                {
                    if (!warnedAboutLabel)
                    {
                        warnedAboutLabel = true;
                        SkinwalkerLogger.LogWarning($"[MaskedPresentation] Failed to create name label: {ex.Message}");
                    }
                    return false;
                }
            }

            private static TMP_FontAsset ResolvePlayerNameFont()
            {
                TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
                PlayerControllerB local = GameNetworkManager.Instance != null
                    ? GameNetworkManager.Instance.localPlayerController
                    : null;
                if (local == null || local.usernameCanvas == null)
                {
                    return fallback;
                }

                TMP_Text[] nativeLabels = local.usernameCanvas.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < nativeLabels.Length; i++)
                {
                    TMP_Text nativeLabel = nativeLabels[i];
                    if (nativeLabel != null && nativeLabel.font != null)
                    {
                        return nativeLabel.font;
                    }
                }

                return fallback;
            }

            private static Camera ResolveLocalCamera()
            {
                PlayerControllerB local = GameNetworkManager.Instance != null
                    ? GameNetworkManager.Instance.localPlayerController
                    : null;
                if (local != null && local.isPlayerDead &&
                    StartOfRound.Instance != null &&
                    StartOfRound.Instance.spectateCamera != null)
                {
                    return StartOfRound.Instance.spectateCamera;
                }

                if (local != null && local.gameplayCamera != null &&
                    local.gameplayCamera.gameObject.activeInHierarchy &&
                    local.gameplayCamera.enabled)
                {
                    return local.gameplayCamera;
                }

                if (Camera.main != null)
                {
                    return Camera.main;
                }

                return StartOfRound.Instance != null ? StartOfRound.Instance.spectateCamera : null;
            }

            private void HideNameLabel()
            {
                if (nameLabelObject != null && nameLabelObject.activeSelf)
                {
                    nameLabelObject.SetActive(false);
                }
            }

            private bool IsOccludedFromCamera(Vector3 cameraPosition, Vector3 targetPosition)
            {
                StartOfRound round = StartOfRound.Instance;
                if (round == null || masked == null)
                {
                    return false;
                }

                if ((targetPosition - cameraPosition).sqrMagnitude <= 0.16f)
                {
                    return false;
                }

                if (Physics.Linecast(
                        cameraPosition,
                        targetPosition,
                        out RaycastHit hit,
                        round.collidersAndRoomMaskAndDefault,
                        QueryTriggerInteraction.Ignore))
                {
                    return hit.collider != null && !hit.collider.transform.IsChildOf(masked.transform);
                }

                return false;
            }
        }

        /// <summary>
        /// Reflection-only bridge to BomBom-TalkingHeads so Masked speech scaling automatically
        /// mirrors the user's TalkingHeads ScaleSpeed & AmplitudeMultiplier when installed.
        /// </summary>
        private static class TalkingHeadsBridge
        {
            private const BindingFlags StaticDeclared =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
            private const BindingFlags InstanceAll =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            private static bool initialized;
            private static bool available;
            private static bool loggedDetection;
            private static PropertyInfo pluginConfigProp;
            private static FieldInfo pluginInstanceField;
            private static FieldInfo pluginConfigField;
            private static PropertyInfo scaleSpeedProp;
            private static PropertyInfo amplitudeMultProp;

            private static void EnsureInitialized()
            {
                if (initialized)
                {
                    return;
                }

                initialized = true;
                try
                {
                    Type pluginType = ResolveTalkingHeadsPluginType();
                    if (pluginType == null)
                    {
                        return;
                    }

                    // TalkingHeads.Plugin shadows BaseUnityPlugin.Config with a static property,
                    // so restrict lookup to DeclaredOnly static to avoid AmbiguousMatchException.
                    pluginConfigProp = pluginType.GetProperty("Config", StaticDeclared);
                    Type cfgType = pluginConfigProp?.PropertyType;
                    if (cfgType == null)
                    {
                        pluginInstanceField = pluginType.GetField("_instance", StaticDeclared);
                        pluginConfigField = pluginType.GetField("_config", InstanceAll);
                        cfgType = pluginConfigField?.FieldType;
                    }

                    if (cfgType == null)
                    {
                        return;
                    }

                    scaleSpeedProp = cfgType.GetProperty("ScaleSpeed", InstanceAll);
                    amplitudeMultProp = cfgType.GetProperty("AmplitudeMultiplier", InstanceAll);
                    available = scaleSpeedProp != null && amplitudeMultProp != null;
                }
                catch
                {
                    available = false;
                }
            }

            private static Type ResolveTalkingHeadsPluginType()
            {
                if (Chainloader.PluginInfos.TryGetValue("TalkingHeads", out var info) && info?.Instance != null)
                {
                    Type direct = info.Instance.GetType().Assembly.GetType("TalkingHeads.Plugin", throwOnError: false);
                    if (direct != null) return direct;
                }

                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    try
                    {
                        if (string.Equals(loaded[i].GetName().Name, "TalkingHeads", StringComparison.OrdinalIgnoreCase))
                        {
                            return loaded[i].GetType("TalkingHeads.Plugin", throwOnError: false);
                        }
                    }
                    catch
                    {
                    }
                }
                return null;
            }

            public static bool IsAvailable()
            {
                EnsureInitialized();
                return available;
            }

            public static bool TryGetSettings(out float scaleSpeed, out float amplitudeMultiplier)
            {
                scaleSpeed = DefaultHeadScaleResponse;
                amplitudeMultiplier = SkinwalkerConfig.DEFAULT_MASKED_VOICE_HEAD_SCALE_STRENGTH;
                EnsureInitialized();
                if (!available)
                {
                    return false;
                }

                try
                {
                    object cfg = null;
                    if (pluginConfigProp != null)
                    {
                        cfg = pluginConfigProp.GetValue(null);
                    }
                    else if (pluginInstanceField != null && pluginConfigField != null)
                    {
                        object instance = pluginInstanceField.GetValue(null);
                        if (instance != null)
                        {
                            cfg = pluginConfigField.GetValue(instance);
                        }
                    }

                    if (cfg == null)
                    {
                        return false;
                    }

                    scaleSpeed = Convert.ToSingle(scaleSpeedProp.GetValue(cfg));
                    amplitudeMultiplier = Convert.ToSingle(amplitudeMultProp.GetValue(cfg));
                    if (!loggedDetection)
                    {
                        loggedDetection = true;
                        SkinwalkerLogger.Log(
                            $"[MaskedPresentation] Detected TalkingHeads (ScaleSpeed={scaleSpeed:F1}, AmplitudeMultiplier={amplitudeMultiplier:F2}); syncing Masked head scaling.");
                    }

                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }
    }
}
