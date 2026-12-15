namespace SkinwalkersCompat
{
    using UnityEngine;

    public class SkinwalkerBehaviour : MonoBehaviour
    {
        private AudioSource audioSource;

        public const float PLAY_INTERVAL_MIN = 15f;
        public const float PLAY_INTERVAL_MAX = 40f;
        private const float MAX_DIST = 100f;

        private float nextTimeToPlayAudio;

        private EnemyAI ai;

        public void Initialize(EnemyAI ai)
        {
            this.ai = ai;
            audioSource = ai.creatureVoice;
            SetNextTime();
        }

        private void Update()
        {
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
                audioSource == null)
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

        private void AttemptPlaySoundHostSynced(SkinwalkerNetworkManager netManager)
        {
            if (ai is DressGirlAI girlAi)
            {
                if (girlAi.hauntingPlayer == null ||
                    (!girlAi.staringInHaunt && !girlAi.moveTowardsDestination))
                {
                    return;
                }

                bool playOnHost = girlAi.hauntingPlayer == StartOfRound.Instance.localPlayerController;
                ulong targetClientId = girlAi.hauntingPlayer.actualClientId;

                if (!playOnHost && !netManager.HasAnySyncedClientInRange(transform.position, MAX_DIST, targetClientId))
                {
                    return;
                }

                if (!SkinwalkerModPersistent.Instance.TryGetSample(out AudioClip girlSample, out bool destroyGirlSample))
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
                    netManager.BroadcastEnemyVoiceClip(ai, girlSample, MAX_DIST, targetClientId);
                }

                if (destroyGirlSample)
                {
                    SkinwalkerModPersistent.Instance.ScheduleDestroyAfterPlayback(girlSample);
                }

                return;
            }

            bool hostInRange = TryGetLocalListenerPosition(out Vector3 listenerPos) &&
                               Vector3.Distance(listenerPos, transform.position) < MAX_DIST;
            bool remoteInRange = netManager.HasAnySyncedClientInRange(transform.position, MAX_DIST);

            if (!hostInRange && !remoteInRange)
            {
                return;
            }

            if (!SkinwalkerModPersistent.Instance.TryGetSample(out AudioClip sample, out bool shouldDestroyAfterPlay))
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
                netManager.BroadcastEnemyVoiceClip(ai, sample, MAX_DIST);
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

            if (Vector3.Distance(listenerPosition, transform.position) < MAX_DIST &&
                SkinwalkerModPersistent.Instance.TryGetSample(out AudioClip sample, out bool shouldDestroyAfterPlay))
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
