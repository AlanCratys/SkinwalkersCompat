# SkinwalkersCompat（拟声怪 V81 兼容重制版）

**The monsters have learned how to mimic the voices of your friends** - rebuilt, fixed, and updated for **Lethal Company V81** (`Unity 2022.3.62f2`).

> **中文简介（拟声怪）**：怪物会录下队友在游戏内的语音并在设施内外随机模仿播放！本 Mod 基于 `OptimizedSkinwalkers` / 原版 `Skinwalkers` 针对 **致命公司 V81** 全面重制修复：支持全部 32 种原版怪物、**支持房主同步发声（主客机都装时全员同听同一句，纯客机进房自动回退本地播放）**、修复房主→客机配置同步、新增模组怪物黑白名单、修复音频内存泄漏与录音占用报错。**请勿**与旧版 `RugbugRedfern-Skinwalkers` 或 `LynxDev-OptimizedSkinwalkers` 同时安装。

Based on [LynxDev's OptimizedSkinwalkers](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/) (deprecated) and [RugbugRedfern's original Skinwalkers](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/).

> **WARNING:** Do **NOT** install alongside `RugbugRedfern-Skinwalkers` or `LynxDev-OptimizedSkinwalkers` - they will conflict.

---

## Information

Enemies will listen to your crew's in-game voices and play clips back at random moments, creating eerie and hilarious coincidences throughout the facility and outdoors.

Unlike the original scene-wide polling approach, this rebuild keeps `OptimizedSkinwalkers`' lightweight enemy-spawn tracking while fixing its broken networking, config loading, and audio caching for V81.

### What's Fixed & Improved in V81 Rebuild

- **Hybrid Host-Synced Voice Playback + Pure-Client Fallback (v2.2.0)**:
  - When both host and clients install `SkinwalkersCompat` (and `Sync Voice Playback = true`), the host broadcasts compact **12 kHz IMA ADPCM** clips (`<= 36 KB`) so everyone near a monster hears the exact same voice line at the exact same moment (with `DressGirlAI` haunt isolation and rate-limited client contribution so the host's own voice is included).
  - When joining a host **without** `SkinwalkersCompat`, clients automatically fall back to pure client-side local playback with zero Netcode/prefab errors.
- **Working Config & Host-to-Client Sync**: Replaced the unspawned runtime `NetworkObject` (which caused `SetupConfig` to never execute) with Unity Netcode `CustomMessagingManager` named messages.
  - Local config (`Voice Line Frequency`, per-enemy toggles, etc.) now applies immediately.
  - Host config automatically syncs to all clients running this mod, while remaining **100% safe for vanilla clients** (no disconnects or prefab errors).
- **Lethal Company V81 Compatibility**: Recompiled against V81 assemblies with readable config entries for V60-V81 vanilla creatures (`Maneater`, `Giant Sapsucker`, `Cadaver Bloom`, `Cadaver Growth`, `Puma`, `Stingray`, `Lasso Man`).
- **Manual Modded Enemy Whitelist & Blacklist**: Fine-tune individual modded enemies by name (`EnemyType.enemyName`, `EnemyAI` class name, or full type name) with host-to-client sync and one-time `LogOutput.log` name logging.
- **Audio & Stability Fixes**: Fixed `UnityWebRequest` disposal leaks, post-playback `AudioClip` memory leaks, `file:///` URI loading, locked-WAV `ProtocolError` warning spam while Dissonance is actively recording, dead-silent WAV filtering, duplicate locked-WAV loads, Windows file-lock exceptions when deleting cached WAVs, `DontDestroyOnLoad` object leaks on lobby rejoin, and round-reset enemy tracking. Added `DiagnosticWavGuard` (2.4 MB per-session open-mic WAV cap + OS I/O error protection) and frame-paced WAV decoding to prevent gameplay hitches.

---

## Configuration

All players who want to hear mimicked voices should install the mod. Make sure your **in-game microphone** is enabled.

Configure via your mod manager (Gale / r2modman) or manually edit `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg`:

### `[Voice Settings]`
- **`Voice Line Frequency`** (default `1`): Multiplier for how often each enemy speaks (base interval `15-40s`). Set to `2` for twice as often, `0.5` for half as often, or `0` to disable.
- **`Sync Voice Playback`** (default `true`): When enabled by the host, all clients running `SkinwalkersCompat` hear the exact same synchronized voice clip from the same monster at the same time. If the host does not have the mod (or sets this to `false`), clients automatically fall back to local playback.

### `[Monster Voices]`
- Individual `true`/`false` toggles for every vanilla enemy (automatically discovers new `EnemyAI` subclasses).
- Group toggles for modded enemies: `Inside`, `Outside`, `Day Time`, `Night Time`, `Unspecified`.
- **`Modded Enemies Whitelist`** (default empty): Comma-separated list of modded enemies to **always enable** (overrides the category toggles above).
- **`Modded Enemies Blacklist`** (default empty): Comma-separated list of enemies to **always disable** (takes priority over both Whitelist and category toggles).
  - Matches `EnemyType.enemyName`, `EnemyAI` class name, or full type name (case-insensitive), e.g. `Rolling Giant, RollingGiantAI, Shy Guy`.
  - Tip: When an unrecognized modded enemy spawns, its exact `enemyName` and `type` are logged once in `BepInEx/LogOutput.log`.

### `[Extra Settings]`
- **`Keep Files Between Sessions`** (default `false`): Keep remaining recordings in `Dissonance_Diagnostics` across launches.
- **`Time For File Caching`** (default `8`): Interval in seconds for scanning and caching recordings (minimum `8`).
- **`Add custom sounds`** (default `false`): Creates `<GameDir>/Custom_Sounds` where you can drop custom `.wav` files (not deleted automatically).
- **`Custom sounds frequency`** (default `50`, range `0-100`): Chance of playing custom sounds vs. recorded player voices (`0` = recordings only, `100` = custom sounds only).

---

## FAQ

- **Does this mod use AI?**
  No! There is no AI involved at all. It simply records in-game voice clips and plays them back from monsters.
- **Does it fill up my hard drive?**
  No. Recorded clips are moved into memory (capped at 200 clips) and automatically deleted from disk every few seconds. Memory cache is cleared when leaving a lobby or closing the game.
- **Does this mod upload or steal my voice recordings?**
  No external servers are ever contacted. When `Sync Voice Playback` is enabled in a multiplayer lobby, short compressed clips are only relayed peer-to-peer through Lethal Company's own Netcode lobby connection between players in your current session, and never stored externally. Set `Sync Voice Playback = false` if you want strictly local-only playback.
- **Can I play alone?**
  Voice mimicking needs friends talking in-game (unless you enable `Add custom sounds` with your own `.wav` files).

---

## Credits & License

- Original **Skinwalkers** mod by **RugbugRedfern** ([Thunderstore](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/))
- **OptimizedSkinwalkers** fork by **LynxDev** ([GitHub](https://github.com/lynxcool/OptimizedSkinwalkers) / [Thunderstore](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/))
- **SkinwalkersCompat** maintained by **AlanCratys** ([GitHub](https://github.com/AlanCratys/OptimizedSkinwalkers))
- Licensed under **GNU Affero General Public License v3.0 (AGPL-3.0)** - see `LICENSE`.
