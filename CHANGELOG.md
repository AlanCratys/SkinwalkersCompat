# Changelog

## 2.2.0
- Added **Hybrid Host-Synced Voice Playback with Pure-Client Fallback** (`Sync Voice Playback`, default `true`):
  - When both host and clients have `SkinwalkersCompat` (and host keeps `Sync Voice Playback = true`), the host drives monster voice mimic timing and broadcasts compressed **12 kHz mono 4-bit IMA ADPCM** clips (`<= 36 KB`, silence-trimmed, 6s cap) via Netcode `CustomMessagingManager` so all nearby players hear the exact same mimicked voice from the same monster at the exact same moment.
  - Added rate-limited client-to-host clip contribution (`SkinwalkersCompat_UploadClip`) so the host's synchronized pool includes the host's own voice as well as all teammates' voices.
  - Preserved `DressGirlAI` (Ghost Girl) haunt isolation so only the haunted player hears her synchronized mimicry.
  - If the host does **not** have `SkinwalkersCompat` (or disables `Sync Voice Playback`), clients seamlessly fall back to 100% local client-side playback with zero errors or `NetworkPrefab` requirements.
  - Maintained backward compatibility with v2.1.5 clients/hosts via protocol-versioned handshake (`PROTOCOL_VERSION = 2`) and trailing config flag.
- Added `DiagnosticWavGuard` (Harmony guard on `Dissonance.Audio.AudioFileWriter.WriteSamples`) capping per-session diagnostic WAV writes at 2.4 MB (~12.5s @ 48 kHz) and suppressing OS I/O write errors (e.g. Win32 error 1450) so open-mic teammates cannot cause 100+ MB WAVs or audio-thread error spam.
- Added `MAX_VALID_WAV_BYTES` (2.6 MB) pre-check before `UnityWebRequest` loading, frame-paced multi-file WAV decoding (`yield return null`), 8-second `AudioClip` read cap in `VoiceAudioCodec`, and `pendingUploadClip` retry for reliable 2-player host-voice capture.

## 2.1.5
- Fixed `ProtocolError` warning spam when scanning WAV files still being actively written/locked by Dissonance (`IsWavFileReadyForRead` checks `FileShare.Read` and WAV header length before requesting via `UnityWebRequest`, and tracks unreadable files in `failedAudioPaths` to avoid repeated warnings).
- Fixed native Unity `AudioClip` memory leak after recorded voice clips finish playing (`ScheduleDestroyAfterPlayback` safely destroys one-shot recorded clips after playback completes, while keeping custom sounds pooled).
- Added lightweight silence/noise-floor filtering (`HasAudibleSignal`) so enemies do not waste mimic cooldowns playing dead-silent Dissonance WAV captures.
- Added deferred `DebugSettings.Instance` retry in `Update()` in case Dissonance initializes after `Awake()`.
- Prevented duplicate loading of WAV files whose deletion was transiently locked by Windows (`loadedRecordedPaths`) and pruned stale path tracking entries across long sessions.
- Added bilingual English + Chinese descriptions to all BepInEx / LethalConfig settings and all 32 vanilla V81 enemy toggles (including `CaveDwellerAI` 食人虫/宝宝, `DoublewingAI` 鳐鱼, `PumaAI` 菲奥帕兽, `StingrayAI` 死水黏鱼) while preserving original English config keys verbatim for full backward compatibility.
- Added Chinese ("拟声怪") summary to `README.md`.

## 2.1.4
- Removed `Assembly.Load("Assembly-CSharp")` reflection scan in `SkinwalkerConfig`; all 32 vanilla V81 `EnemyAI` types are now referenced directly via `typeof(...)`.
- Removed unused `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` from `.csproj`.
- Fixed native `AudioClip` memory leaks when discarding short clips, trimming cache, or clearing cache on return to menu.
- Fixed potential duplicate WAV loading by tracking in-flight file paths during async `UnityWebRequest` reads.
- Hardened enemy scanning (`HandleSkinwalkerBehaviour`) so newly spawned enemies are not missed when an enemy despawns in the same tick.
- Added fallback between recorded and custom audio lists in `TryGetSample` when one pool is temporarily empty.
- Hardened `SkinwalkerNetworkManager` (`ServerClientId` validation, `enemyCount` bounds check, `try/catch` on client request), `SkinwalkerBehaviour` (`spectateCamera` null check scoped to dead players), `DebugSettings.Instance` null checks, and `SkinwalkerLogger` null-safe calls.

## 2.1.3
- Rebranded assembly, BepInEx GUID, namespace, and Netcode message channels to `ALAN_TEAM.SkinwalkersCompat` (`ALAN_TEAM.SkinwalkersCompat.dll`).
- Added `[BepInIncompatibility]` attributes against `lynxdev.OptimizedSkinwalkers` and `RugbugRedfern.SkinwalkerMod` to prevent duplicate loading.
- Restored classic Skinwalkers icon.

## 2.1.1
- Fixed non-ASCII punctuation in `manifest.json` description for clean Thunderstore rendering.
- Packaged cleanly for Thunderstore submission with full category metadata (`Mods`, `Audio`, `BepInEx`, `Client-side`, `Monsters`).

## 2.1.0 (Initial SkinwalkersCompat Release)
- Rebuilt and recompiled from `OptimizedSkinwalkers` (`58da055`) for **Lethal Company V81** (`Unity 2022.3.62f2`, `BepInEx 5.4.23+`).
- Fixed config settings and host-to-client synchronization by replacing the unspawned `NetworkObject` with Netcode `CustomMessagingManager` named messages (vanilla-client safe).
- Fixed `DontDestroyOnLoad` object leak when repeatedly entering and leaving lobbies.
- Added `Modded Enemies Whitelist` and `Modded Enemies Blacklist` config options (with host sync and one-time `LogOutput.log` modded enemy name logging).
- Added readable config names for V60-V81 vanilla enemies (`Maneater`, `Giant Sapsucker`, `Cadaver Bloom`, `Cadaver Growth`, `Puma`, `Stingray`, `Lasso Man`).
- Fixed `UnityWebRequest` disposal leaks, `file:///` URI handling, Windows WAV deletion lock exceptions, divide-by-zero guard on `VoiceLineFrequency`, and round-reset enemy counter.
- Updated mod icon to Lethal Company Masked (Comedy Mask) style and removed unused dead code / outdated prebuilt binaries.
