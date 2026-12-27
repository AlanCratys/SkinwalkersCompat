namespace SkinwalkersCompat
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Pure-C# per-speaker balanced voice clip pool (zero UnityEngine dependencies so it can be
    /// thoroughly tested offline). Prevents a single talkative/open-mic teammate from monopolizing
    /// monster mimicry, eliminates host-voice upload starvation at pool capacity, and supports
    /// speaker-targeted sampling for Masked enemies mimicking a specific teammate.
    /// </summary>
    internal sealed class VoiceClipPool<TClip> where TClip : class
    {
        public const string UnknownSpeakerKey = "unknown";
        public const int DefaultMaxSpeakerBuckets = 64;
        public const int MaxSpeakerKeyLength = 64;

        private readonly int maxTotalClips;
        private readonly int maxSpeakerBuckets;
        private readonly Dictionary<string, List<TClip>> buckets = new(StringComparer.Ordinal);
        private readonly List<string> bucketKeys = new();
        private readonly List<string> candidateScratch = new();
        private string lastPickedSpeakerKey;
        private int totalCount;

        public VoiceClipPool(int maxTotalClips, int maxSpeakerBuckets = DefaultMaxSpeakerBuckets)
        {
            this.maxTotalClips = Math.Max(1, maxTotalClips);
            this.maxSpeakerBuckets = Math.Max(1, maxSpeakerBuckets);
        }

        public int TotalCount => totalCount;
        public int SpeakerBucketCount => bucketKeys.Count;

        public static string NormalizeSpeakerKey(string speakerKey)
        {
            if (string.IsNullOrWhiteSpace(speakerKey))
            {
                return UnknownSpeakerKey;
            }

            string trimmed = speakerKey.Trim();
            return trimmed.Length <= MaxSpeakerKeyLength
                ? trimmed
                : trimmed.Substring(0, MaxSpeakerKeyLength);
        }

        public static string MakePlayerKey(ulong playerClientId)
        {
            return $"p:{playerClientId}";
        }

        public static string MakeDissonanceKey(string dissonanceName)
        {
            return string.IsNullOrWhiteSpace(dissonanceName)
                ? UnknownSpeakerKey
                : $"d:{dissonanceName.Trim()}";
        }

        public static string MakeLegacyUploadKey(ulong senderClientId)
        {
            return $"u:{senderClientId}";
        }

        public int GetSpeakerClipCount(string speakerKey)
        {
            string normalized = NormalizeSpeakerKey(speakerKey);
            return buckets.TryGetValue(normalized, out List<TClip> list) ? list.Count : 0;
        }

        /// <summary>
        /// Adds a clip to its speaker bucket. If the pool is at capacity, evicts the oldest clip
        /// from the largest bucket (fair eviction so talkative speakers never crowd out quieter
        /// teammates or client-uploaded host voices).
        /// </summary>
        public bool Add(TClip clip, string speakerKey, out TClip evictedClip)
        {
            evictedClip = null;
            if (clip == null)
            {
                return false;
            }

            string normalized = NormalizeSpeakerKey(speakerKey);
            if (!buckets.TryGetValue(normalized, out List<TClip> targetBucket))
            {
                // Cap distinct speaker buckets strictly to maxSpeakerBuckets (reserving 1 slot for
                // UnknownSpeakerKey overflow so forged or noisy speaker keys cannot cause bucket explosion).
                int namedBucketLimit = buckets.ContainsKey(UnknownSpeakerKey)
                    ? maxSpeakerBuckets
                    : Math.Max(1, maxSpeakerBuckets - 1);
                if (buckets.Count >= namedBucketLimit && !string.Equals(normalized, UnknownSpeakerKey, StringComparison.Ordinal))
                {
                    normalized = UnknownSpeakerKey;
                }

                if (!buckets.TryGetValue(normalized, out targetBucket))
                {
                    targetBucket = new List<TClip>();
                    buckets[normalized] = targetBucket;
                    bucketKeys.Add(normalized);
                }
            }

            if (totalCount >= maxTotalClips)
            {
                evictedClip = EvictFromLargestBucket(normalized);
            }

            targetBucket.Add(clip);
            totalCount++;
            return true;
        }

        /// <summary>
        /// Samples and removes one clip from the pool.
        /// 1) When preferredSpeakerKey is provided and non-empty, picks directly from that speaker's
        ///    bucket (Masked voice-identity matching).
        /// 2) Otherwise, when balancedBySpeaker is true, picks a uniform random speaker bucket first
        ///    (avoiding immediate repeat of the previous speaker when >= 2 speakers exist) and then
        ///    a random clip within that bucket.
        /// 3) When balancedBySpeaker is false, picks uniformly across all clips (classic flat behavior).
        /// </summary>
        public bool TryTake(
            string preferredSpeakerKey,
            bool balancedBySpeaker,
            Func<int, int> nextRandomInt,
            out TClip clip,
            out string pickedSpeakerKey)
        {
            clip = null;
            pickedSpeakerKey = null;

            if (totalCount <= 0 || nextRandomInt == null)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(preferredSpeakerKey))
            {
                string preferred = NormalizeSpeakerKey(preferredSpeakerKey);
                if (buckets.TryGetValue(preferred, out List<TClip> preferredList) && preferredList.Count > 0)
                {
                    clip = RemoveRandomFromBucket(preferred, preferredList, nextRandomInt);
                    pickedSpeakerKey = preferred;
                    lastPickedSpeakerKey = preferred;
                    return clip != null;
                }
            }

            if (!balancedBySpeaker)
            {
                return TryTakeFlatUniform(nextRandomInt, out clip, out pickedSpeakerKey);
            }

            candidateScratch.Clear();
            for (int i = 0; i < bucketKeys.Count; i++)
            {
                string key = bucketKeys[i];
                if (buckets.TryGetValue(key, out List<TClip> list) && list.Count > 0)
                {
                    candidateScratch.Add(key);
                }
            }

            if (candidateScratch.Count == 0)
            {
                totalCount = 0;
                return false;
            }

            string chosenKey;
            if (candidateScratch.Count >= 2 && !string.IsNullOrEmpty(lastPickedSpeakerKey))
            {
                int skipIdx = candidateScratch.IndexOf(lastPickedSpeakerKey);
                if (skipIdx >= 0)
                {
                    int pick = ClampIndex(nextRandomInt(candidateScratch.Count - 1), candidateScratch.Count - 1);
                    if (pick >= skipIdx)
                    {
                        pick++;
                    }
                    chosenKey = candidateScratch[pick];
                }
                else
                {
                    int pick = ClampIndex(nextRandomInt(candidateScratch.Count), candidateScratch.Count);
                    chosenKey = candidateScratch[pick];
                }
            }
            else
            {
                int pick = ClampIndex(nextRandomInt(candidateScratch.Count), candidateScratch.Count);
                chosenKey = candidateScratch[pick];
            }

            List<TClip> chosenList = buckets[chosenKey];
            clip = RemoveRandomFromBucket(chosenKey, chosenList, nextRandomInt);
            pickedSpeakerKey = chosenKey;
            lastPickedSpeakerKey = chosenKey;
            return clip != null;
        }

        /// <summary>
        /// Trims the pool down to targetMaxCount by repeatedly evicting the oldest clip from
        /// the largest speaker bucket.
        /// </summary>
        public void TrimTo(int targetMaxCount, Action<TClip> onEvicted)
        {
            int cap = Math.Max(0, targetMaxCount);
            while (totalCount > cap)
            {
                TClip evicted = EvictFromLargestBucket(null);
                if (evicted == null)
                {
                    break;
                }
                onEvicted?.Invoke(evicted);
            }
        }

        public void Clear(Action<TClip> onClipRemoved)
        {
            for (int i = 0; i < bucketKeys.Count; i++)
            {
                string key = bucketKeys[i];
                if (!buckets.TryGetValue(key, out List<TClip> list))
                {
                    continue;
                }

                for (int j = 0; j < list.Count; j++)
                {
                    if (list[j] != null)
                    {
                        onClipRemoved?.Invoke(list[j]);
                    }
                }
                list.Clear();
            }

            buckets.Clear();
            bucketKeys.Clear();
            candidateScratch.Clear();
            lastPickedSpeakerKey = null;
            totalCount = 0;
        }

        private bool TryTakeFlatUniform(Func<int, int> nextRandomInt, out TClip clip, out string pickedSpeakerKey)
        {
            clip = null;
            pickedSpeakerKey = null;

            int targetFlatIndex = ClampIndex(nextRandomInt(totalCount), totalCount);
            int running = 0;
            for (int i = 0; i < bucketKeys.Count; i++)
            {
                string key = bucketKeys[i];
                if (!buckets.TryGetValue(key, out List<TClip> list) || list.Count == 0)
                {
                    continue;
                }

                if (targetFlatIndex < running + list.Count)
                {
                    int localIdx = targetFlatIndex - running;
                    clip = list[localIdx];
                    list.RemoveAt(localIdx);
                    totalCount--;
                    if (list.Count == 0)
                    {
                        buckets.Remove(key);
                        bucketKeys.RemoveAt(i);
                    }
                    pickedSpeakerKey = key;
                    lastPickedSpeakerKey = key;
                    return clip != null;
                }

                running += list.Count;
            }

            return false;
        }

        private TClip RemoveRandomFromBucket(string key, List<TClip> list, Func<int, int> nextRandomInt)
        {
            if (list.Count == 0)
            {
                return null;
            }

            int idx = ClampIndex(nextRandomInt(list.Count), list.Count);
            TClip clip = list[idx];
            list.RemoveAt(idx);
            totalCount--;

            if (list.Count == 0)
            {
                buckets.Remove(key);
                bucketKeys.Remove(key);
            }

            return clip;
        }

        private TClip EvictFromLargestBucket(string incomingKey)
        {
            string victimKey = null;
            List<TClip> victimList = null;
            int maxCount = 0;

            for (int i = 0; i < bucketKeys.Count; i++)
            {
                string key = bucketKeys[i];
                if (!buckets.TryGetValue(key, out List<TClip> list) || list.Count == 0)
                {
                    continue;
                }

                // When tied for largest, prefer evicting a bucket other than the incoming speaker
                // unless the incoming speaker itself is strictly larger or the only bucket.
                if (list.Count > maxCount ||
                    (list.Count == maxCount &&
                     incomingKey != null &&
                     string.Equals(victimKey, incomingKey, StringComparison.Ordinal) &&
                     !string.Equals(key, incomingKey, StringComparison.Ordinal)))
                {
                    maxCount = list.Count;
                    victimKey = key;
                    victimList = list;
                }
            }

            if (victimList == null || victimList.Count == 0)
            {
                return null;
            }

            // FIFO inside the talkative speaker's bucket keeps their freshest speech in rotation.
            TClip oldest = victimList[0];
            victimList.RemoveAt(0);
            totalCount--;

            if (victimList.Count == 0)
            {
                buckets.Remove(victimKey);
                bucketKeys.Remove(victimKey);
            }

            return oldest;
        }

        private static int ClampIndex(int raw, int count)
        {
            if (count <= 1) return 0;
            if (raw < 0) return 0;
            if (raw >= count) return count - 1;
            return raw;
        }
    }
}
