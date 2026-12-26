namespace SkinwalkersCompat
{
    using BepInEx.Bootstrap;
    using GameNetcodeStuff;
    using HarmonyLib;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using Unity.Netcode;
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Optional MaskedPlayerEnemy cosmetic mimicry ("假人模仿玩家妆容").
    /// Supports both naturally spawned and player-converted Masked enemies with two layers:
    /// 1) Native MoreCompany reflection bridge (including local host cosmetics and MoreCompanyCosmetics packs)
    /// 2) Generic third-party cosmetic cloning for bone-attached & SkinnedMeshRenderer cosmetic mods.
    /// </summary>
    internal static class MaskedCosmeticMimicry
    {
        private const int HiddenLocalPlayerLayer = 23; // EnemiesNotRendered (used to hide 1st-person local cosmetics)
        private const int DefaultVisibleLayer = 0;
        private const float MoreCompanyMaskedScaleMult = 0.38f;

        private static readonly FieldInfo EnemyEnabledField =
            AccessTools.Field(typeof(MaskedPlayerEnemy), "enemyEnabled");

        private static readonly HashSet<string> SkippedScavengerModelChildren = new(StringComparer.OrdinalIgnoreCase)
        {
            "metarig",
            "LOD1",
            "LOD2",
            "LOD3",
            "BetaBadge",
            "LevelSticker",
            "ArmsOnly",
            "ScavengerModel",
            "PlayerModel",
            "Mesh",
            "ScanNode",
        };

        private static readonly string[] ExcludedNameTokens =
        {
            "ItemHolder",
            "LocalItem",
            "ServerItem",
            "BetaBadge",
            "LevelSticker",
            "Camera",
            "Visor",
            "Helmet",
            "Blood",
            "Decal",
            "Spray",
            "Audio",
            "Voice",
            "NameTag",
            "Billboard",
            "ScanNode",
            "Collider",
            "Trigger",
            "Footstep",
            "ReservedItem",
            "Holster",
            "HUD",
            "BeltBag",
            "Jetpack",
            "MaskContainer",
            "ComedyMask",
            "TragedyMask",
            "HeadMask",
            "Flashlight",
            "Walkie",
        };

        private static Harmony harmony;

        public static void Install()
        {
            if (harmony != null)
            {
                return;
            }

            try
            {
                harmony = new Harmony($"{PluginInfo.PLUGIN_GUID}.MaskedCosmeticMimicry");

                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.Start), nameof(MaskedStartPostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.SetEnemyOutside), nameof(MaskedSetEnemyOutsidePostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.SetVisibilityOfMaskedEnemy), nameof(MaskedSetVisibilityPostfix));
                PatchMaskedPostfix(nameof(MaskedPlayerEnemy.KillEnemy), nameof(MaskedKillEnemyPostfix));

                harmony.Patch(AccessTools.Method(typeof(EnemyAI), nameof(EnemyAI.EnableEnemyMesh)),
                    prefix: new HarmonyMethod(typeof(MaskedCosmeticMimicry), nameof(PruneRemovedCosmetics)));
                SkinwalkerLogger.Log("Installed MaskedCosmeticMimicry hooks.");
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"Failed to install MaskedCosmeticMimicry: {ex.Message}");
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
                // Ignore shutdown unpatch errors
            }
            finally
            {
                harmony = null;
            }
        }

        private static void PatchMaskedPostfix(string targetMethodName, string postfixMethodName)
        {
            MethodInfo target = AccessTools.Method(typeof(MaskedPlayerEnemy), targetMethodName);
            MethodInfo postfix = AccessTools.Method(typeof(MaskedCosmeticMimicry), postfixMethodName);
            if (target == null || postfix == null)
            {
                SkinwalkerLogger.LogWarning($"MaskedCosmeticMimicry skipped missing target {targetMethodName}.");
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
            if (__instance == null)
            {
                return;
            }

            var controller = EnsureController(__instance);
            if (IsEnabled()) controller.ScheduleApply(waitExtraFrame: true);
        }

        private static void MaskedSetEnemyOutsidePostfix(MaskedPlayerEnemy __instance)
        {
            if (!IsEnabled() || __instance == null)
            {
                return;
            }

            EnsureController(__instance).ScheduleApply(waitExtraFrame: false);
        }

        private static void MaskedSetVisibilityPostfix(MaskedPlayerEnemy __instance)
        {
            if (!IsEnabled() || __instance == null)
            {
                return;
            }

            MaskedCosmeticMimicController controller = __instance.GetComponent<MaskedCosmeticMimicController>();
            if (controller != null)
            {
                controller.SyncVisibility();
            }
        }

        private static void MaskedKillEnemyPostfix(MaskedPlayerEnemy __instance)
        {
            if (!IsEnabled() || __instance == null)
            {
                return;
            }

            MaskedCosmeticMimicController controller = __instance.GetComponent<MaskedCosmeticMimicController>();
            if (controller != null)
            {
                controller.SyncVisibility();
            }
        }

        internal static bool IsEnabled()
        {
            return SkinwalkerConfig.EnableRealisticMasked != null &&
                   SkinwalkerConfig.EnableRealisticMasked.Value &&
                   SkinwalkerConfig.MaskedMimicPlayerCosmetics != null &&
                   SkinwalkerConfig.MaskedMimicPlayerCosmetics.Value &&
                   !MirageCompatGuard.ShouldYieldMaskedVisuals;
        }

        private static MaskedCosmeticMimicController EnsureController(MaskedPlayerEnemy masked)
        {
            MaskedCosmeticMimicController controller = masked.GetComponent<MaskedCosmeticMimicController>();
            if (controller == null)
            {
                controller = masked.gameObject.AddComponent<MaskedCosmeticMimicController>();
            }
            return controller;
        }

        internal static bool GetMaskedEnemyEnabled(MaskedPlayerEnemy masked)
        {
            if (masked == null)
            {
                return false;
            }

            if (EnemyEnabledField != null)
            {
                try
                {
                    return (bool)EnemyEnabledField.GetValue(masked);
                }
                catch
                {
                    // Fall back to renderer visibility check
                }
            }

            return true;
        }

        internal static PlayerControllerB GetPresentationTarget(MaskedPlayerEnemy masked)
        {
            if (masked.mimickingPlayer != null) return masked.mimickingPlayer;
            var controller = masked.GetComponent<MaskedCosmeticMimicController>();
            return controller != null ? controller.Target : SelectTargetPlayer(masked);
        }

        internal static PlayerControllerB SelectTargetPlayer(MaskedPlayerEnemy masked)
        {
            if (masked == null)
            {
                return null;
            }

            if (masked.mimickingPlayer != null)
            {
                return masked.mimickingPlayer;
            }

            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null)
            {
                return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            }

            List<PlayerControllerB> candidates = new(round.allPlayerScripts.Length);
            foreach (PlayerControllerB player in round.allPlayerScripts)
            {
                if (player != null && (player.isPlayerControlled || player.isPlayerDead))
                {
                    candidates.Add(player);
                }
            }

            if (candidates.Count == 0)
            {
                PlayerControllerB local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                return local;
            }

            candidates.Sort((a, b) => a.playerClientId.CompareTo(b.playerClientId));

            ulong seed = (ulong)(uint)round.randomMapSeed;
            ulong netId = masked.NetworkObject != null ? masked.NetworkObject.NetworkObjectId : (ulong)(uint)masked.GetInstanceID();
            ulong hash = unchecked((netId * 2654435761UL) ^ (seed * 2246822519UL) ^ 0x9E3779B97F4A7C15UL);
            int index = (int)(hash % (ulong)candidates.Count);
            return candidates[index];
        }

        internal static void ApplyMimicry(MaskedPlayerEnemy masked, MaskedCosmeticMimicController controller)
        {
            if (!IsEnabled() || masked == null || controller == null)
            {
                return;
            }

            PlayerControllerB target = controller.Target;
            if (target == null)
            {
                return;
            }

            bool isConverted = masked.mimickingPlayer != null;
            ulong targetClientId = target.playerClientId;

            // Avoid redundant work if already applied for the same target and mode.
            if (controller.HasApplied &&
                controller.AppliedClientId == targetClientId &&
                controller.AppliedWasConverted == isConverted &&
                controller.AppliedSuitId == target.currentSuitID && controller.SuitStillApplied)
            {
                controller.SyncVisibility();
                return;
            }

            controller.CaptureBase();
            int appliedSuitId = TryApplyPlayerSuit(masked, target);
            if (appliedSuitId < 0) return;

            Transform maskedModel = masked.transform.Find("ScavengerModel");
            Transform maskedMetarig = maskedModel != null ? maskedModel.Find("metarig") : null;
            if (maskedMetarig == null)
            {
                return;
            }

            int moreCompanyCount = MoreCompanyBridge.ApplyCosmetics(maskedMetarig, target);
            int thirdPartyCount = CloneThirdPartyCosmetics(maskedModel, maskedMetarig, target, controller);

            RefreshMaskedRenderers(masked);
            controller.RememberSuit();
            controller.HasApplied = true;
            controller.AppliedClientId = targetClientId;
            controller.AppliedWasConverted = isConverted;
            controller.AppliedSuitId = target.currentSuitID;
            controller.SyncVisibility();

            ulong id = masked.NetworkObject != null ? masked.NetworkObject.NetworkObjectId : (ulong)(uint)masked.GetInstanceID();
            SkinwalkerLogger.Log(
                $"[MaskedCosmetics] Masked #{id} ({(isConverted ? "converted" : "natural")}) mimicking '{target.playerUsername}' " +
                $"(clientId={targetClientId}, suit={(appliedSuitId >= 0 ? appliedSuitId.ToString() : "keep")}, moreCompany={moreCompanyCount}, thirdParty={thirdPartyCount}).");
        }

        private static int TryApplyPlayerSuit(MaskedPlayerEnemy masked, PlayerControllerB target)
        {
            try
            {
                StartOfRound round = StartOfRound.Instance;
                if (round == null || round.unlockablesList == null || round.unlockablesList.unlockables == null)
                {
                    return -1;
                }

                int suitId = target.currentSuitID;
                if (suitId < 0 || suitId >= round.unlockablesList.unlockables.Count)
                {
                    return -1;
                }

                masked.SetSuit(suitId);
                return suitId;
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"[MaskedCosmetics] Failed to apply suit {target.currentSuitID}: {ex.Message}");
                return -1;
            }
        }

        // Unity destroys removed accessories at frame end. A same-frame rebuild still
        // includes them, so prune stale references just before V81 calls CompareTag.
        private static void PruneRemovedCosmetics(EnemyAI __instance)
        {
            if (__instance is not MaskedPlayerEnemy masked || !masked ||
                !masked.TryGetComponent<MaskedCosmeticMimicController>(out var controller) ||
                !controller.HasChangedRenderers) return;

            if (masked.meshRenderers != null && Array.Exists(masked.meshRenderers, r => !r))
                masked.meshRenderers = Array.FindAll(masked.meshRenderers, r => r);
            if (masked.skinnedMeshRenderers != null && Array.Exists(masked.skinnedMeshRenderers, r => !r))
                masked.skinnedMeshRenderers = Array.FindAll(masked.skinnedMeshRenderers, r => r);
        }

        private static void RefreshMaskedRenderers(MaskedPlayerEnemy masked)
        {
            try
            {
                masked.skinnedMeshRenderers = masked.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
                masked.meshRenderers = masked.gameObject.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"[MaskedCosmetics] Failed to refresh masked renderers: {ex.Message}");
            }
        }

        private static int CloneThirdPartyCosmetics(
            Transform maskedModel,
            Transform maskedMetarig,
            PlayerControllerB target,
            MaskedCosmeticMimicController controller)
        {
            controller.ClearThirdPartyClones();

            Transform sourceModel = target.transform.Find("ScavengerModel");
            Transform sourceMetarig = sourceModel != null ? sourceModel.Find("metarig") : null;
            if (sourceModel == null || sourceMetarig == null)
            {
                return 0;
            }

            Dictionary<string, Transform> maskedBonesByPath = new(StringComparer.Ordinal);
            Dictionary<string, Transform> maskedBonesByName = new(StringComparer.Ordinal);
            IndexBones(maskedMetarig, string.Empty, maskedBonesByPath, maskedBonesByName);

            int clonedCount = 0;

            // 1) Bone-attached third-party cosmetics (hats, ears, glasses, backpacks, wings, tails, badges, etc.)
            CloneBoneChildrenRecursive(
                sourceMetarig,
                string.Empty,
                maskedBonesByPath,
                maskedBonesByName,
                controller,
                ref clonedCount);

            // 2) Direct ScavengerModel children (capes, dresses, custom SkinnedMeshRenderer overlays)
            for (int i = 0; i < sourceModel.childCount; i++)
            {
                Transform child = sourceModel.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                if (SkippedScavengerModelChildren.Contains(child.name) ||
                    maskedModel.Find(child.name) != null ||
                    ShouldSkipTransform(child))
                {
                    continue;
                }

                if (!HasAnyMeshRenderer(child))
                {
                    continue;
                }

                GameObject clone = CreateSanitizedClone(child.gameObject, maskedModel, child, maskedBonesByName, controller);
                if (clone != null)
                {
                    clonedCount++;
                }
            }

            return clonedCount;
        }

        private static void IndexBones(
            Transform current,
            string path,
            Dictionary<string, Transform> byPath,
            Dictionary<string, Transform> byName)
        {
            byPath[path] = current;
            if (!byName.ContainsKey(current.name))
            {
                byName[current.name] = current;
            }

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (child.GetComponent<MaskedMimickedCosmeticTag>() != null ||
                    MoreCompanyBridge.IsMoreCompanyCosmetic(child))
                {
                    continue;
                }

                string childPath = string.IsNullOrEmpty(path) ? child.name : $"{path}/{child.name}";
                IndexBones(child, childPath, byPath, byName);
            }
        }

        private static void CloneBoneChildrenRecursive(
            Transform sourceBone,
            string path,
            Dictionary<string, Transform> maskedBonesByPath,
            Dictionary<string, Transform> maskedBonesByName,
            MaskedCosmeticMimicController controller,
            ref int clonedCount)
        {
            maskedBonesByPath.TryGetValue(path, out Transform maskedBone);

            for (int i = 0; i < sourceBone.childCount; i++)
            {
                Transform child = sourceBone.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                string childPath = string.IsNullOrEmpty(path) ? child.name : $"{path}/{child.name}";

                // If this child exists as part of the Masked's own rig skeleton, recurse into it rather than cloning it.
                if (maskedBonesByPath.ContainsKey(childPath))
                {
                    CloneBoneChildrenRecursive(child, childPath, maskedBonesByPath, maskedBonesByName, controller, ref clonedCount);
                    continue;
                }

                if (maskedBone == null)
                {
                    continue;
                }

                // Skip MoreCompany cosmetics (handled natively by Layer 1) and non-cosmetic/gameplay objects.
                if (MoreCompanyBridge.IsMoreCompanyCosmetic(child) || ShouldSkipTransform(child))
                {
                    continue;
                }

                if (!HasAnyMeshRenderer(child))
                {
                    continue;
                }

                GameObject clone = CreateSanitizedClone(child.gameObject, maskedBone, child, maskedBonesByName, controller);
                if (clone != null)
                {
                    clonedCount++;
                }
            }
        }

        private static bool ShouldSkipTransform(Transform candidate)
        {
            if (candidate == null)
            {
                return true;
            }

            string name = candidate.name;
            for (int i = 0; i < ExcludedNameTokens.Length; i++)
            {
                if (name.IndexOf(ExcludedNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            // Never clone networked objects, held/holstered GrabbableObjects, cameras, UI canvases, or triggers.
            if (candidate.GetComponentInChildren<NetworkObject>(true) != null ||
                candidate.GetComponentInChildren<GrabbableObject>(true) != null ||
                candidate.GetComponentInChildren<PlayerControllerB>(true) != null ||
                candidate.GetComponentInChildren<DeadBodyInfo>(true) != null ||
                candidate.GetComponentInChildren<ScanNodeProperties>(true) != null ||
                candidate.GetComponentInChildren<InteractTrigger>(true) != null ||
                candidate.GetComponentInChildren<Camera>(true) != null ||
                candidate.GetComponentInChildren<AudioListener>(true) != null)
            {
                return true;
            }

            // Skip any object containing a MoreCompany CosmeticInstance anywhere in its subtree.
            if (MoreCompanyBridge.ContainsMoreCompanyCosmetic(candidate))
            {
                return true;
            }

            return false;
        }

        private static bool HasAnyMeshRenderer(Transform root)
        {
            return root.GetComponentInChildren<MeshRenderer>(true) != null ||
                   root.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }

        private static GameObject CreateSanitizedClone(
            GameObject source,
            Transform targetParent,
            Transform sourceTransform,
            Dictionary<string, Transform> maskedBonesByName,
            MaskedCosmeticMimicController controller)
        {
            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(source, targetParent, false);
                clone.name = $"{source.name}_MaskedMimic";
                clone.transform.localPosition = sourceTransform.localPosition;
                clone.transform.localRotation = sourceTransform.localRotation;
                clone.transform.localScale = sourceTransform.localScale;
                clone.SetActive(true);

                clone.AddComponent<MaskedMimickedCosmeticTag>();
                SanitizeCloneComponents(clone, maskedBonesByName);
                controller.TrackThirdPartyClone(clone);
                return clone;
            }
            catch (Exception ex)
            {
                SkinwalkerLogger.LogWarning($"[MaskedCosmetics] Failed to clone third-party cosmetic '{source.name}': {ex.Message}");
                return null;
            }
        }

        private static void SanitizeCloneComponents(GameObject root, Dictionary<string, Transform> maskedBonesByName)
        {
            // Strip physics, audio, netcode, and third-party scripts that could assume a PlayerControllerB parent.
            Component[] components = root.GetComponentsInChildren<Component>(true);
            for (int i = components.Length - 1; i >= 0; i--)
            {
                Component comp = components[i];
                if (comp == null || comp is Transform || comp is MaskedMimickedCosmeticTag)
                {
                    continue;
                }

                Type type = comp.GetType();
                string fullName = type.FullName ?? string.Empty;

                if (comp is MeshFilter || comp is Renderer)
                {
                    continue;
                }

                if (comp is NetworkBehaviour ||
                    comp is AudioSource ||
                    comp is Camera ||
                    comp is AudioListener ||
                    IsPhysicsOrUiType(type))
                {
                    UnityEngine.Object.DestroyImmediate(comp);
                    continue;
                }

                // Strip arbitrary third-party MonoBehaviours so scripts expecting PlayerControllerB never throw NREs.
                if (comp is MonoBehaviour && !fullName.StartsWith("UnityEngine.", StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(comp);
                }
            }

            // Normalize layers & renderer visibility (fixes 1st-person hidden local player cosmetics).
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                GameObject go = transforms[i].gameObject;
                if (go.layer == HiddenLocalPlayerLayer)
                {
                    go.layer = DefaultVisibleLayer;
                }
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                r.enabled = true;
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                }

                if (r is SkinnedMeshRenderer smr)
                {
                    RebindSkinnedMeshBones(smr, maskedBonesByName);
                }
            }
        }

        private static bool IsPhysicsOrUiType(Type type)
        {
            for (Type cur = type; cur != null; cur = cur.BaseType)
            {
                string name = cur.FullName;
                if (name == "UnityEngine.Collider" ||
                    name == "UnityEngine.Collider2D" ||
                    name == "UnityEngine.Rigidbody" ||
                    name == "UnityEngine.Rigidbody2D" ||
                    name == "UnityEngine.Joint" ||
                    name == "UnityEngine.Canvas")
                {
                    return true;
                }
            }
            return false;
        }

        private static void RebindSkinnedMeshBones(SkinnedMeshRenderer smr, Dictionary<string, Transform> maskedBonesByName)
        {
            if (smr == null || maskedBonesByName == null || maskedBonesByName.Count == 0)
            {
                return;
            }

            if (smr.rootBone != null && maskedBonesByName.TryGetValue(smr.rootBone.name, out Transform newRoot))
            {
                smr.rootBone = newRoot;
            }

            Transform[] oldBones = smr.bones;
            if (oldBones != null && oldBones.Length > 0)
            {
                bool changed = false;
                Transform[] rebound = new Transform[oldBones.Length];
                for (int i = 0; i < oldBones.Length; i++)
                {
                    Transform oldBone = oldBones[i];
                    if (oldBone != null && maskedBonesByName.TryGetValue(oldBone.name, out Transform mapped))
                    {
                        rebound[i] = mapped;
                        if (mapped != oldBone)
                        {
                            changed = true;
                        }
                    }
                    else
                    {
                        rebound[i] = oldBone;
                    }
                }

                if (changed)
                {
                    smr.bones = rebound;
                }
            }
        }

        internal sealed class MaskedMimickedCosmeticTag : MonoBehaviour
        {
        }

        [DefaultExecutionOrder(9000)]
        internal sealed class MaskedCosmeticMimicController : MonoBehaviour
        {
            private static readonly int HandsOut = Animator.StringToHash("HandsOut");
            private static readonly FieldInfo HandsState = AccessTools.Field(typeof(MaskedPlayerEnemy), "handsOut");
            private readonly List<(Renderer renderer, bool wasOff)> maskParts = new();
            private readonly List<(SkinnedMeshRenderer renderer, Material original)> suits = new();
            private Material appliedSuit;
            private Light glow;
            private float glowIntensity;
            private bool active;
            private bool captured;
            private float nextCheck;
            private PlayerControllerB target;
            private Action restoreCosmetics;
            private bool converted;
            public bool SuitStillApplied => !masked.rendererLOD0 || masked.rendererLOD0.sharedMaterial == appliedSuit;
            public void RememberSuit() => appliedSuit = masked.rendererLOD0 ? masked.rendererLOD0.sharedMaterial : null;
            public PlayerControllerB Target
            {
                get
                {
                    if (masked.mimickingPlayer != null)
                    {
                        converted = true;
                        return target = masked.mimickingPlayer;
                    }
                    if (converted || !target || (!target.isPlayerControlled && !target.isPlayerDead))
                    {
                        converted = false;
                        target = SelectTargetPlayer(masked);
                    }
                    return target;
                }
            }

            public bool HasChangedRenderers { get; private set; }

            public void CaptureBase()
            {
                HasChangedRenderers = true;
                if (captured) return;
                captured = true;
                foreach (var lod in new[] { masked.rendererLOD0, masked.rendererLOD1, masked.rendererLOD2 })
                    if (lod) suits.Add((lod, lod.sharedMaterial));
                restoreCosmetics = MoreCompanyBridge.SaveAppearance(masked.transform.Find("ScavengerModel/metarig"));
            }

            private void CaptureMasks()
            {
                var seen = new HashSet<Renderer>();
                void Remember(Renderer r)
                {
                    if (r && seen.Add(r)) maskParts.Add((r, r.forceRenderingOff));
                }
                if (masked.maskTypes != null)
                    foreach (var mask in masked.maskTypes)
                        if (mask) foreach (var part in mask.GetComponentsInChildren<Renderer>(true)) Remember(part);
                if (masked.maskEyesGlow != null)
                    foreach (var eye in masked.maskEyesGlow) Remember(eye);
                glow = masked.maskEyesGlowLight;
                if (glow) glowIntensity = glow.intensity;
            }

            // Runs after enemy AI and before animation evaluation. Do not change the
            // handsOut gameplay field, network messages, kill animation or colliders.
            private void Update()
            {
                if (!masked || !IsEnabled())
                {
                    if (active || captured) Restore();
                    return;
                }
                if (!active)
                {
                    active = true;
                    CaptureMasks();
                    nextCheck = 0;
                }
                foreach (var part in maskParts)
                    if (part.renderer && !part.renderer.forceRenderingOff) part.renderer.forceRenderingOff = true;
                if (glow && glow.intensity != 0f) glow.intensity = 0f;
                Animator animator = masked.creatureAnimator;
                if (animator && animator.isInitialized && animator.GetBool(HandsOut))
                    animator.SetBool(HandsOut, false);
                if (masked.isEnemyDead || applyRoutine != null || Time.unscaledTime < nextCheck) return;
                nextCheck = Time.unscaledTime + .35f;
                var current = Target;
                if (current && (!HasApplied || AppliedClientId != current.playerClientId ||
                    AppliedWasConverted != (masked.mimickingPlayer != null) ||
                    AppliedSuitId != current.currentSuitID || !SuitStillApplied))
                    ApplyMimicry(masked, this);
            }

            private void Restore()
            {
                foreach (var part in maskParts)
                    if (part.renderer) part.renderer.forceRenderingOff = part.wasOff;
                maskParts.Clear();
                if (glow && glow.intensity == 0f) glow.intensity = glowIntensity;
                glow = null;
                if (active && masked && masked.creatureAnimator && masked.creatureAnimator.isInitialized &&
                    HandsState?.GetValue(masked) is bool reaching)
                    masked.creatureAnimator.SetBool(HandsOut, reaching);
                foreach (var lod in suits)
                    if (lod.renderer && lod.renderer.sharedMaterial == appliedSuit) lod.renderer.sharedMaterial = lod.original;
                suits.Clear();
                restoreCosmetics?.Invoke();
                restoreCosmetics = null;
                ClearThirdPartyClones();
                HasApplied = active = captured = false;
                appliedSuit = null;
                if (masked && masked.gameObject.activeInHierarchy) RefreshMaskedRenderers(masked);
            }

            private void OnDisable()
            {
                if (applyRoutine != null) StopCoroutine(applyRoutine);
                applyRoutine = null;
                if (active || captured) Restore();
            }

            private readonly List<GameObject> thirdPartyClones = new();
            private readonly List<Renderer> thirdPartyRenderers = new();
            private Transform cachedMetarig;
            private Coroutine applyRoutine;
            private MaskedPlayerEnemy masked;

            public bool HasApplied { get; set; }
            public ulong AppliedClientId { get; set; } = ulong.MaxValue;
            public bool AppliedWasConverted { get; set; }
            public int AppliedSuitId { get; set; } = int.MinValue;

            private void Awake()
            {
                masked = GetComponent<MaskedPlayerEnemy>();
            }

            public void ScheduleApply(bool waitExtraFrame)
            {
                if (!isActiveAndEnabled)
                {
                    return;
                }

                if (applyRoutine != null)
                {
                    StopCoroutine(applyRoutine);
                }

                applyRoutine = StartCoroutine(ApplyDeferred(waitExtraFrame));
            }

            private IEnumerator ApplyDeferred(bool waitExtraFrame)
            {
                yield return null;
                if (waitExtraFrame)
                {
                    yield return null;
                }

                applyRoutine = null;
                if (masked == null)
                {
                    masked = GetComponent<MaskedPlayerEnemy>();
                }

                if (masked != null && !masked.isEnemyDead)
                {
                    ApplyMimicry(masked, this);
                }
            }

            public void TrackThirdPartyClone(GameObject clone)
            {
                if (clone != null)
                {
                    thirdPartyClones.Add(clone);
                    Renderer[] renderers = clone.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null)
                        {
                            thirdPartyRenderers.Add(renderers[i]);
                        }
                    }
                }
            }

            public void ClearThirdPartyClones()
            {
                for (int i = thirdPartyClones.Count - 1; i >= 0; i--)
                {
                    GameObject go = thirdPartyClones[i];
                    if (go != null)
                    {
                        Destroy(go);
                    }
                }
                thirdPartyClones.Clear();
                thirdPartyRenderers.Clear();
            }

            public void SyncVisibility()
            {
                if (masked == null)
                {
                    masked = GetComponent<MaskedPlayerEnemy>();
                    if (masked == null)
                    {
                        return;
                    }
                }

                bool visible = GetMaskedEnemyEnabled(masked);
                for (int i = thirdPartyRenderers.Count - 1; i >= 0; i--)
                {
                    Renderer r = thirdPartyRenderers[i];
                    if (r == null)
                    {
                        thirdPartyRenderers.RemoveAt(i);
                        continue;
                    }

                    r.enabled = visible;
                }

                if (cachedMetarig == null)
                {
                    Transform maskedModel = masked.transform.Find("ScavengerModel");
                    cachedMetarig = maskedModel != null ? maskedModel.Find("metarig") : null;
                }

                if (cachedMetarig != null)
                {
                    MoreCompanyBridge.SyncVisibility(cachedMetarig, visible);
                }
            }

            private void OnDestroy()
            {
                ClearThirdPartyClones();
            }
        }

        /// <summary>
        /// Reflection-only bridge for MoreCompany so SkinwalkersCompat stays 100% soft-compatible
        /// whether MoreCompany is installed or not.
        /// </summary>
        private static class MoreCompanyBridge
        {
            private static bool initialized;
            private static bool available;

            private static Type mainClassType;
            private static Type cosmeticApplicationType;
            private static Type cosmeticInstanceType;
            private static Type cosmeticRegistryType;
            private static Type parentTypeEnum;

            private static FieldInfo playerIdsAndCosmeticsField;
            private static FieldInfo locallySelectedCosmeticsField;
            private static MethodInfo getCosmeticsToSyncMethod;

            private static FieldInfo appParentTypeField;
            private static FieldInfo appDetachedHeadField;
            private static FieldInfo appSpawnedCosmeticsField;
            private static FieldInfo appSpawnedCosmeticsIdsField;
            private static MethodInfo appClearCosmeticsMethod;
            private static MethodInfo appApplyCosmeticMethod;
            private static MethodInfo appRefreshPositionsMethod;

            private static object parentTypeMaskedEnemyValue;

            private static void EnsureInitialized()
            {
                if (initialized)
                {
                    return;
                }

                initialized = true;
                try
                {
                    Assembly mcAsm = ResolveAssemblyByGuidOrName("me.swipez.melonloader.morecompany", "MoreCompany");
                    if (mcAsm == null)
                    {
                        available = false;
                        return;
                    }

                    mainClassType = mcAsm.GetType("MoreCompany.MainClass", throwOnError: false);
                    cosmeticApplicationType = mcAsm.GetType("MoreCompany.Cosmetics.CosmeticApplication", throwOnError: false);
                    cosmeticInstanceType = mcAsm.GetType("MoreCompany.Cosmetics.CosmeticInstance", throwOnError: false);
                    cosmeticRegistryType = mcAsm.GetType("MoreCompany.Cosmetics.CosmeticRegistry", throwOnError: false);
                    parentTypeEnum = mcAsm.GetType("MoreCompany.Cosmetics.ParentType", throwOnError: false);

                    if (mainClassType == null || cosmeticApplicationType == null || cosmeticInstanceType == null || parentTypeEnum == null)
                    {
                        available = false;
                        return;
                    }

                    playerIdsAndCosmeticsField = AccessTools.Field(mainClassType, "playerIdsAndCosmetics");
                    locallySelectedCosmeticsField = cosmeticRegistryType != null
                        ? AccessTools.Field(cosmeticRegistryType, "locallySelectedCosmetics")
                        : null;
                    getCosmeticsToSyncMethod = cosmeticRegistryType != null
                        ? AccessTools.Method(cosmeticRegistryType, "GetCosmeticsToSync")
                        : null;

                    appParentTypeField = AccessTools.Field(cosmeticApplicationType, "parentType");
                    appDetachedHeadField = AccessTools.Field(cosmeticApplicationType, "detachedHead");
                    appSpawnedCosmeticsField = AccessTools.Field(cosmeticApplicationType, "spawnedCosmetics");
                    appSpawnedCosmeticsIdsField = AccessTools.Field(cosmeticApplicationType, "spawnedCosmeticsIds");
                    appClearCosmeticsMethod = AccessTools.Method(cosmeticApplicationType, "ClearCosmetics");
                    appApplyCosmeticMethod = AccessTools.Method(cosmeticApplicationType, "ApplyCosmetic", new[] { typeof(string), typeof(bool) });
                    appRefreshPositionsMethod = AccessTools.Method(cosmeticApplicationType, "RefreshAllCosmeticPositions");

                    parentTypeMaskedEnemyValue = Enum.Parse(parentTypeEnum, "MaskedEnemy");

                    available = playerIdsAndCosmeticsField != null &&
                                appClearCosmeticsMethod != null &&
                                appApplyCosmeticMethod != null;
                }
                catch (Exception ex)
                {
                    available = false;
                    SkinwalkerLogger.LogWarning($"[MaskedCosmetics] MoreCompany bridge disabled: {ex.Message}");
                }
            }

            private static Assembly ResolveAssemblyByGuidOrName(string pluginGuid, string assemblyName)
            {
                if (Chainloader.PluginInfos.TryGetValue(pluginGuid, out var info) && info?.Instance != null)
                {
                    return info.Instance.GetType().Assembly;
                }

                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    try
                    {
                        if (string.Equals(loaded[i].GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase))
                        {
                            return loaded[i];
                        }
                    }
                    catch
                    {
                    }
                }
                return null;
            }

            public static bool IsMoreCompanyCosmetic(Transform t)
            {
                EnsureInitialized();
                if (!available || cosmeticInstanceType == null || t == null)
                {
                    return false;
                }

                return t.GetComponent(cosmeticInstanceType) != null;
            }

            public static bool ContainsMoreCompanyCosmetic(Transform t)
            {
                EnsureInitialized();
                if (!available || cosmeticInstanceType == null || t == null)
                {
                    return false;
                }

                return t.GetComponentInChildren(cosmeticInstanceType, true) != null;
            }

            public static Action SaveAppearance(Transform rig)
            {
                EnsureInitialized();
                if (!available || !rig) return null;
                Component original = rig.GetComponent(cosmeticApplicationType);
                var ids = original && appSpawnedCosmeticsIdsField?.GetValue(original) is List<string> current
                    ? new List<string>(current) : new List<string>();
                return () =>
                {
                    if (!rig || !rig.gameObject.activeInHierarchy) return;
                    try
                    {
                        var app = rig.GetComponent(cosmeticApplicationType);
                        if (!app || HasMatchingCosmetics(app, ids)) return;
                        appClearCosmeticsMethod.Invoke(app, null);
                        foreach (var id in ids) appApplyCosmeticMethod.Invoke(app, new object[] { id, false });
                        appRefreshPositionsMethod?.Invoke(app, null);
                    }
                    catch (Exception ex) { SkinwalkerLogger.LogWarning($"Masked appearance restore failed: {ex.Message}"); }
                };
            }

            public static int ApplyCosmetics(Transform maskedMetarig, PlayerControllerB target)
            {
                EnsureInitialized();
                if (!available || maskedMetarig == null || target == null)
                {
                    return 0;
                }

                try
                {
                    List<string> cosmeticIds = ResolvePlayerCosmeticIds(target);
                    Component app = maskedMetarig.GetComponent(cosmeticApplicationType);
                    if (cosmeticIds != null)
                    {
                        var unique = new HashSet<string>(StringComparer.Ordinal);
                        cosmeticIds.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !unique.Add(id));
                    }

                    if (cosmeticIds == null || cosmeticIds.Count == 0)
                    {
                        if (app != null)
                        {
                            appClearCosmeticsMethod.Invoke(app, null);
                        }
                        return 0;
                    }

                    // If MoreCompany already populated the exact same cosmetics on this Masked, don't duplicate/rescale.
                    if (app != null && HasMatchingCosmetics(app, cosmeticIds))
                    {
                        EnsureSpawnedCosmeticsActiveAndVisible(app, true);
                        return cosmeticIds.Count;
                    }

                    if (app == null)
                    {
                        app = maskedMetarig.gameObject.AddComponent(cosmeticApplicationType);
                    }

                    appParentTypeField?.SetValue(app, parentTypeMaskedEnemyValue);
                    appDetachedHeadField?.SetValue(app, false);
                    appClearCosmeticsMethod.Invoke(app, null);

                    for (int i = 0; i < cosmeticIds.Count; i++)
                    {
                        string cosmeticId = cosmeticIds[i];
                        if (!string.IsNullOrWhiteSpace(cosmeticId))
                        {
                            appApplyCosmeticMethod.Invoke(app, new object[] { cosmeticId, false });
                        }
                    }

                    if (appSpawnedCosmeticsField?.GetValue(app) is IList spawned)
                    {
                        for (int i = 0; i < spawned.Count; i++)
                        {
                            if (spawned[i] is Component instance && instance != null)
                            {
                                instance.transform.localScale *= MoreCompanyMaskedScaleMult;
                                NormalizeCosmeticObject(instance.gameObject, true);
                            }
                        }
                    }

                    appRefreshPositionsMethod?.Invoke(app, null);
                    return cosmeticIds.Count;
                }
                catch (Exception ex)
                {
                    SkinwalkerLogger.LogWarning($"[MaskedCosmetics] MoreCompany apply failed: {ex.Message}");
                    return 0;
                }
            }

            public static void SyncVisibility(Transform maskedMetarig, bool visible)
            {
                EnsureInitialized();
                if (!available || maskedMetarig == null)
                {
                    return;
                }

                try
                {
                    Component app = maskedMetarig.GetComponent(cosmeticApplicationType);
                    if (app != null)
                    {
                        EnsureSpawnedCosmeticsActiveAndVisible(app, visible);
                    }
                }
                catch
                {
                    // Ignore transient visibility errors
                }
            }

            private static List<string> ResolvePlayerCosmeticIds(PlayerControllerB target)
            {
                int clientId = (int)target.playerClientId;
                if (playerIdsAndCosmeticsField?.GetValue(null) is Dictionary<int, List<string>> map &&
                    map.TryGetValue(clientId, out List<string> synced) &&
                    synced != null &&
                    synced.Count > 0)
                {
                    return new List<string>(synced);
                }

                // Fallback for local host/solo player before/without self-sync entry in playerIdsAndCosmetics.
                PlayerControllerB local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (local != null && local == target)
                {
                    if (getCosmeticsToSyncMethod != null &&
                        getCosmeticsToSyncMethod.Invoke(null, null) is List<string> toSync &&
                        toSync.Count > 0)
                    {
                        return new List<string>(toSync);
                    }

                    if (locallySelectedCosmeticsField?.GetValue(null) is List<string> localSelected &&
                        localSelected.Count > 0)
                    {
                        return new List<string>(localSelected);
                    }
                }

                return null;
            }

            private static bool HasMatchingCosmetics(Component app, List<string> desired)
            {
                if (appSpawnedCosmeticsIdsField?.GetValue(app) is not List<string> existing ||
                    appSpawnedCosmeticsField?.GetValue(app) is not IList spawned ||
                    spawned.Count != desired.Count ||
                    existing.Count != desired.Count)
                {
                    return false;
                }

                for (int i = 0; i < desired.Count; i++)
                {
                    if (spawned[i] is not Component instance || instance == null ||
                        !string.Equals(existing[i], desired[i], StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                return true;
            }

            private static void EnsureSpawnedCosmeticsActiveAndVisible(Component app, bool visible)
            {
                if (appSpawnedCosmeticsField?.GetValue(app) is not IList spawned)
                {
                    return;
                }

                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] is Component instance && instance != null)
                    {
                        NormalizeCosmeticObject(instance.gameObject, visible);
                    }
                }
            }

            private static void NormalizeCosmeticObject(GameObject go, bool visible)
            {
                if (go == null)
                {
                    return;
                }

                if (!go.activeSelf)
                {
                    go.SetActive(true);
                }

                Transform[] transforms = go.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i].gameObject.layer == HiddenLocalPlayerLayer)
                    {
                        transforms[i].gameObject.layer = DefaultVisibleLayer;
                    }
                }

                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        renderers[i].enabled = visible;
                    }
                }
            }
        }
    }
}
