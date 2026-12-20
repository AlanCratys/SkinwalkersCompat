# 2.3.4 · 2026-12-20

- 拟真假人分为名字模拟和外观模拟。统一宇航服、饰品、面具与追逐抬手，支持对场上假人切换。
- Realistic Masked now separates name and appearance. Appearance controls the suit, accessories, mask visibility and chase pose together. Existing name and cosmetic preferences carry over.
- 联机回归修复了卸下饰品后失效的渲染器引用，并保护玩家名字免受自动汉化影响。
- Removed stale accessory renderers before visibility changes and preserved player names during localization.
- 从 2.3.2 升级时沿用名字和饰品偏好，原服装开关并入外观模拟。拟声协议不变。
- Upgrading from 2.3.2 keeps your name and accessory preferences. The suit setting moves into appearance. The voice protocol is unchanged.
- ALAN_TEAM 在随包文档中补充免费源码链接和语音采集、传输与清理说明。游戏界面不变。
- ALAN_TEAM updated the bundled source offer and voice privacy notes. The game UI is unchanged.

# 2.3.2

- 精简安装包，源码和构建工具移至 GitHub。游戏功能和配置保持不变。
- Smaller install. Source and build tools are on GitHub. Gameplay and settings are unchanged.

# Changelog

## 2.3.1
- **Realistic Masked Master Switch (`Enable Realistic Masked`, default `false`) & Three Sub-Switches (all default `true` when enabled)**:
  - Added `Enable Realistic Masked` as a single client-side master toggle (default `false` so fresh installs stay vanilla-safe). Turning it `true` automatically enables all three sub-features below, each individually toggleable:
    1. **Cosmetics & Suit Mimicry** (`Masked Mimic Player Cosmetics` & `Masked Match Player Suit`, default `true`): mirrors crewmates' `MoreCompany` / third-party bone-attached cosmetics and `More_Suits` outfits on both natural and converted Masked enemies.
    2. **Overhead Player Names** (`Show Player Name Above Masked`, default `true`): displays the mapped crewmate's name above each Masked enemy with `24m` range and line-of-sight occlusion, automatic clearance above tall hats/ears, and rich-text sanitization (local-only; never added to `masked.meshRenderers`).
    3. **Talking Heads Compatibility** (`Masked Voice Head Scale`, default `true`): activates **only when `BomBom-TalkingHeads` is installed** (automatically inactive when absent), mirroring its live `ScaleSpeed` and `AmplitudeMultiplier` via soft reflection to smoothly scale and restore the Masked `spine.004` head bone during mimicked voice playback while preserving Animator/other-mod baseline transforms.
  - 新增 **拟真假人总开关（`Enable Realistic Masked`，默认 `false`）** 与三级子开关（开启总开关后三项默认全开）：① 服饰与宇航服模仿（兼容 `MoreCompany`、`More_Suits` 及第三方挂件）、② 头顶玩家名字（仅本机可见，支持 24m 距离与视线遮挡防隔墙透视）、③ 兼容 `Talking Heads` 说话头部缩放（仅在安装 `BomBom-TalkingHeads` 时自动同步速率与倍率生效，未安装时静默不生效）。
- Updated `README.md` with a dedicated Realistic Masked showcase section, in-game screenshots, and refreshed bilingual configuration tables.

## 2.3.0
- **48 kHz Native Opus Synced Voice (Unified Protocol v3)**:
  - Upgraded synced voice transmission to leverage Lethal Company's built-in native `opus.dll` (`48 kHz`, default `48 kbps` VOIP), delivering crisp wideband mimicked voices at **5–11× smaller network payloads** than lossless PCM.
  - Automatically falls back to v3 lossless 16-bit Delta-PCM / μ-law if `Use Opus Sync Codec` is disabled or native `opus.dll` is unavailable, while maintaining full backward compatibility with v2.2.0 clients (`12 kHz` ADPCM).
  - 新增统一 v3 语音同步协议：默认调用游戏内置 `opus.dll` 以 48 kHz / 48 kbps 压缩同步人声（包体缩小约 5~11 倍、清晰不闷），关闭或缺少原生库时自动无损回退，并兼容 v2.2.0 队友。
- **Zero-Disk In-Memory Voice Capture (`In-Memory Voice Capture`, default `true`)**:
  - Hooks Dissonance `SamplePlaybackComponent.Filter` directly in memory using bounded audio-thread-safe buffers (16 concurrent speakers, 6.5s auto-segmenting for open mics, 3s idle flush, lobby-generation isolation), eliminating temporary `Dissonance_Diagnostics/*.wav` disk writes and file-lock churn.
  - Automatically falls back to legacy WAV capture + `DiagnosticWavGuard` if disabled or when `Keep Files Between Sessions = true`.
  - 新增内存直采队友语音：不再反复向硬盘读写/删除临时 `.wav`，告别卡顿与文件占用报错；关闭或开启跨局保留录音时自动回退旧模式。
- **Sample-Level Voice Clarity & Loudness Normalization (`Normalize Recorded Voices`, default `true`)**:
  - Applies lightweight 85 Hz high-pass DC/rumble removal, silence trimming, active-speech RMS loudness balancing, smooth `tanh` soft-clipping, and anti-click edge fades to recorded voices (leaves `Custom_Sounds` unmodified).
  - 新增录音样本去喷麦与响度平衡：自动压制低频轰鸣、统一音量并柔和防破音，让怪物模仿更自然清晰。
- **Masked Enemy Cosmetic & Suit Mimicry (`[Masked Mimicry]`)**:
  - Naturally spawned and player-converted Masked enemies now mimic connected crewmates' cosmetics (`MoreCompany`, `MoreCompanyCosmetics`, and generic bone-attached cosmetic mods) and suits (`More_Suits`), toggled via `Masked Mimic Player Cosmetics` and `Masked Match Player Suit`.
  - 新增假人模仿玩家妆容与宇航服：自然生成与玩家转化的假人均可偷穿真实队友的装扮与宇航服。
- **Client Sync Opt-Out (`Sync With Host`, default `true`) & Full Bilingual Configs**:
  - Clients can now opt out of host config/voice sync at any time without affecting other players in the lobby.
  - Completed native Simplified Chinese + English descriptions across all settings and all 32 V81 vanilla creatures.
  - 新增客机独立同步开关 `Sync With Host`，全量配置补齐简体中文与英文说明。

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
