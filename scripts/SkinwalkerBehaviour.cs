namespace SkinwalkersCompat
{
    using UnityEngine;

    public class SkinwalkerBehaviour : MonoBehaviour
    {
        private AudioSource audioSource;

        public const float PLAY_INTERVAL_MIN = 15f;
        public const float PLAY_INTERVAL_MAX = 40f;
        private const float MAX_DIST = 100f;
        private const float DYNAMIC_MIN_DIST = 25f;
        private const float DYNAMIC_MARGIN_DIST = 15f;
        private const float FALLBACK_VOICE_MAX_DIST = 45f;

        private static int configGeneration;

        private float nextTimeToPlayAudio;
        private int observedConfigGeneration;
        private EnemyAI ai;

        internal static void NotifyConfigChanged()
        {
            configGeneration++;
        }

        internal static float ComputeEffectiveMaxDistance(float audioMaxDistance, bool dynamicEnabled)
        {
            if (!dynamicEnabled)
            {
                return MAX_DIST;
            }

            float baseDist = audioMaxDistance > 1f ? audioMaxDistance : FALLBACK_VOICE_MAX_DIST;
            return Mathf.Clamp(baseDist + DYNAMIC_MARGIN_DIST, DYNAMIC_MIN_DIST, MAX_DIST);
        }

        public void Initialize(EnemyAI ai)
        {
            this.ai = ai;
            audioSource = ai.creatureVoice;
            observedConfigGeneration = configGeneration;
            SetNextTime();
        }

        private void Update()
        {
            if (observedConfigGeneration != configGeneration)
            {
                observedConfigGeneration = configGeneration;
                SetNextTime();
            }

            SkinwalkerNetworkManager netManager = SkinwalkerNetworkManager.Instance;
            if (netManager != null && !netManager.IsHostSession && netManager.IsHostSyncedPlaybackActive)
            {
                // Host drives synchronized playback via SkinwalkersCompat_PlayAudio.
                return;
            }

            if (Time.time > nextTimeToPlayAudio)
            {
                AttemptPlaySound();
                SetNextTime();
            }
        }

        private void AttemptPlaySound()
        {
            if (StartOfRound.Instance == null ||
                StartOfRound.Instance.localPlayerController == null ||
                SkinwalkerModPersistent.Instance == null ||
                ai == null ||
                ai.isEnemyDead ||
                audioSource == null ||
                !SkinwalkerModPersistent.Instance.IsEnemyCurrentlyEnabled(ai))
            {
                return;
            }

            SkinwalkerNetworkManager netManager = SkinwalkerNetworkManager.Instance;
            if (netManager != null && netManager.IsHostSession && netManager.IsHostSyncedPlaybackActive)
            {
                AttemptPlaySoundHostSynced(netManager);
                return;
            }

            AttemptPlaySoundLocal();
        }

        private float ResolveEffectiveMaxDistance()
        {
            bool dynamicEnabled = SkinwalkerConfig.DynamicVoiceBroadcastRange == null ||
                                  SkinwalkerConfig.DynamicVoiceBroadcastRange.Value;
            float sourceMax = audioSource != null ? audioSource.maxDistance : 0f;
            return ComputeEffectiveMaxDistance(sourceMax, dynamicEnabled);
        }

        private void AttemptPlaySoundHostSynced(SkinwalkerNetworkManager netManager)
        {
            float effectiveMaxDist = ResolveEffectiveMaxDistance();

            if (ai is DressGirlAI girlAi)
            {
                if (girlAi.hauntingPlayer == null ||
                    (!girlAi.staringInHaunt && !girlAi.moveTowardsDestination))
                {
                    return;
                }

                bool playOnHost = girlAi.hauntingPlayer == StartOfRound.Instance.localPlayerController;
                ulong targetClientId = girlAi.hauntingPlayer.actualClientId;

                if (!playOnHost && !netManager.HasAnySyncedClientInRange(transform.position, effectiveMaxDist, targetClientId))
                {
                    return;
                }

                if (!SkinwalkerModPersistent.Instance.TryGetSampleForEnemy(ai, out AudioClip girlSample, out bool destroyGirlSample))
                {
                    return;
                }

                if (playOnHost)
                {
                    audioSource.PlayOneShot(girlSample);
                    MaskedPresentation.NotifyVoicePlayback(ai, girlSample);
                }
                else
                {
                    netManager.BroadcastEnemyVoiceClip(ai, girlSample, effectiveMaxDist, targetClientId);
                }

                if (destroyGirlSample)
                {
                    SkinwalkerModPersistent.Instance.ScheduleDestroyAfterPlayback(girlSample);
                }

                return;
            }

            bool hostInRange = TryGetLocalListenerPosition(out Vector3 listenerPos) &&
                               Vector3.Distance(listenerPos, transform.position) < effectiveMaxDist;
            bool remoteInRange = netManager.HasAnySyncedClientInRange(transform.position, effectiveMaxDist);

            if (!hostInRange && !remoteInRange)
            {
                return;
            }

            if (!SkinwalkerModPersistent.Instance.TryGetSampleForEnemy(ai, out AudioClip sample, out bool shouldDestroyAfterPlay))
            {
                return;
            }

            if (hostInRange)
            {
                audioSource.PlayOneShot(sample);
                MaskedPresentation.NotifyVoicePlayback(ai, sample);
            }

            if (remoteInRange)
            {
                netManager.BroadcastEnemyVoiceClip(ai, sample, effectiveMaxDist);
            }

            if (shouldDestroyAfterPlay)
            {
                SkinwalkerModPersistent.Instance.ScheduleDestroyAfterPlayback(sample);
            }
        }

        private void AttemptPlaySoundLocal()
        {
            if (ai is DressGirlAI girlAi)
            {
                if (girlAi.hauntingPlayer != StartOfRound.Instance.localPlayerController ||
                    (!girlAi.staringInHaunt && !girlAi.moveTowardsDestination))
                {
                    return;
                }
            }

            if (!TryGetLocalListenerPosition(out Vector3 listenerPosition))
            {
                return;
            }

            float effectiveMaxDist = ResolveEffectiveMaxDistance();
            if (Vector3.Distance(listenerPosition, transform.position) < effectiveMaxDist &&
                SkinwalkerModPersistent.Instance.TryGetSampleForEnemy(ai, out AudioClip sample, out bool shouldDestroyAfterPlay))
            {
                audioSource.PlayOneShot(sample);
                MaskedPresentation.NotifyVoicePlayback(ai, sample);
                if (shouldDestroyAfterPlay)
                {
                    SkinwalkerModPersistent.Instance.ScheduleDestroyAfterPlayback(sample);
                }
            }
        }

        private static bool TryGetLocalListenerPosition(out Vector3 listenerPosition)
        {
            if (StartOfRound.Instance == null || StartOfRound.Instance.localPlayerController == null)
            {
                listenerPosition = default;
                return false;
            }

            if (StartOfRound.Instance.localPlayerController.isPlayerDead)
            {
                if (StartOfRound.Instance.spectateCamera == null)
                {
                    listenerPosition = default;
                    return false;
                }

                listenerPosition = StartOfRound.Instance.spectateCamera.transform.position;
                return true;
            }

            listenerPosition = StartOfRound.Instance.localPlayerController.transform.position;
            return true;
        }

        private void SetNextTime()
        {
            float frequency = SkinwalkerNetworkManager.Instance != null
                ? SkinwalkerNetworkManager.Instance.VoiceLineFrequency
                : SkinwalkerConfig.VoiceLineFrequency.Value;

            if (frequency <= 0f)
            {
                nextTimeToPlayAudio = float.PositiveInfinity;
                return;
            }

            float random = Random.Range(PLAY_INTERVAL_MIN, PLAY_INTERVAL_MAX);
            nextTimeToPlayAudio = Time.time + random / frequency;
        }
    }
}
