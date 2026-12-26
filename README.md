<h1 align="center">SkinwalkersCompat（拟声怪 V81 兼容重制版）</h1>

<p align="center">
  <img alt="Version 2.4.1" src="https://img.shields.io/badge/Version-2.4.1-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Hybrid Sync / Client-Side" src="https://img.shields.io/badge/Sync-Hybrid%20%2F%20Client--Side-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="AGPL-3.0" src="https://img.shields.io/badge/License-AGPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>怪物会均衡地用每一位队友的声音喊你。开启「拟真假人」后，假人会穿上同一名队友的衣服、显示他的名字、藏起面具、放下追逐抬手，并优先用他本人的声音开口说话。</strong><br>
  Monsters mimic every crewmate evenly. Enable Realistic Masked to copy a teammate’s outfit, name, hidden mask, lowered chase arms, and prioritize that exact teammate’s voice.
</p>

> **[2.4.1 免费源码和构建说明 · Corresponding source and build files](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.1)** · AGPL-3.0 · [ZIP](https://github.com/AlanCratys/SkinwalkersCompat/archive/refs/tags/v2.4.1.zip)
>
> 房主请在开局前将此链接和语音说明提供给所有参与者，包括未安装模组的队友。Hosts should share this link and the voice notice with everyone before play, including players without the mod.

> **冲突提示 / Warning**：请勿与旧版 `RugbugRedfern-Skinwalkers` 或 `LynxDev-OptimizedSkinwalkers` 同时安装。Do **NOT** install alongside `RugbugRedfern-Skinwalkers` or `LynxDev-OptimizedSkinwalkers`.

---

<details open>
<summary><strong>中文介绍（拟声怪）</strong></summary>

### 2.4.1 亮点与核心特色

- **均衡模仿全队声音，告别话痨霸榜**
  按说话人分桶存储并均衡抽样，避免一个开麦最勤的队友独占绝大多数怪物语音，同时避免连续两句复读同一人。装有本模组的队友还会优先上传房主本人的语音，满池时只淘汰话痨的旧片段，房主和安静队友的声音都能稳定出现。
- **假人“声皮一致”**
  面具人（假人）模仿队友说话时，会优先使用它当前伪装的那名队友本人的录音（该队友暂未开口时自动回退到均衡全队池）。穿谁的衣服、顶谁的名字，就说谁的话；独立使用或搭配 `RealisticMasked` 均生效。
- **全员同步听见同一句，老版本与纯原版房间也能玩**
  房主和队友都装时，同一只怪物在同一时刻向附近队友播放完全相同的语音；支持与 `v2.3.x`、`v2.2.0` 队友混装同玩。进纯原版房主的房间，或自己关闭 `Sync With Host`，会自动静默回退为纯本地拟声。
- **48 kHz 高清 Opus 同步 + 动态距离省带宽**
  复用游戏内置 Opus 语音编码压缩同步语音，音质清脆、带宽省 5 倍以上，并按每只怪物实际听觉范围收敛联机广播（阵亡观战者按当前观战队友的位置判距），省去远距离听不到的无效流量。
- **过滤杂音碎片 + 自动去喷麦平衡响度 + 零磁盘写盘**
  默认从内存直接截取队友语音（告别 `Dissonance_Diagnostics/*.wav` 反复写盘和报错），自动滤除咳嗽、敲键盘、开关麦等过短杂音，并做去喷麦、响度平衡与柔和防破音（不影响 `Custom_Sounds` 自定义音效）。
- **原生覆盖 V81 全部 32 种原版怪 + 局内改配置实时生效**
  支持按怪物逐一开关，或通过分类与黑白名单管理模组怪；房主在局内（如通过 `LethalConfig`）修改频率或怪物开关会自动实时生效并同步给已连接队友。已修复与 `LethalPerformance` 同装时配置文件不落盘的问题。

---

### 组队安装与混装表现

| 房间组合 | 实际效果 |
|---|---|
| **房主 + 队友都装 2.4.x** | 全员同步听到同一只怪说同一句；均衡全队声线、房主声音稳定入池、假人优先声皮一致、房主局内改配置即时同步。 |
| **2.4.x 与 2.3.x / 2.2.0 混装** | 完全向下兼容：2.3.x 仍走 48 kHz Opus，2.2.0 自动兼容 12 kHz ADPCM，无报错断连。 |
| **仅自己安装（进原版房主房间）** | 自动回退为纯本地拟声，照常享受说话人均衡、短杂音过滤、假人声皮一致与拟真假人外观；原版房主和其他队友不受影响。 |
| **房主装、部分队友纯原版** | 装了模组的队友享受同步拟声；纯原版队友正常进房无报错，且不会收到多余同步消息。 |

---

### 拟真假人（Realistic Masked）

在 **Masked Mimicry** 中开启 **Enable Realistic Masked**（总开关默认关闭，打开后下方选项默认生效，均可单独微调）：

1. **名字模拟（`Name Simulation - 名字模拟`）**：显示被模仿队友的名字，限 24 米内并受视线遮挡。自然生成的假人稳定锁定一名队友，转化的假人优先使用原玩家。
2. **外观模拟（`Appearance Simulation - 外观模拟`）**：同步同一名队友的宇航服与饰品，隐藏面具与眼部发光，取消追逐时向前伸手的姿势；装有 Talking Heads 时支持说话头部平滑缩放。
3. **声皮一致（`Match Mimicked Player Voice`）**：假人开口时优先播它当前模仿的那名队友本人的录音（与总开关独立，开启总开关或搭配 `RealisticMasked` 时效果最佳）。

外观与名字均为本机画面效果，不改变攻击判定或联机同步机制。

![拟真假人：宇航服 + MoreCompany 饰品 + 头顶玩家名](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png)
*开启总开关后，假人自动穿上队友的宇航服与 MoreCompany 头饰，并在头顶清晰显示对应玩家名。*

![Talking Heads 联动：假人模仿语音时头部平滑放大](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png)
*安装 Talking Heads 后，假人播放模仿队友语音时头部会按实时音量平滑放大（同步 Talking Heads 速率与倍率）。*

![Talking Heads 联动：语音播完后头部平滑复原](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png)
*语音播完后头部自然恢复原尺寸，头顶玩家名同步平滑复位。*

---

### 常用配置速览

配置文件路径：`BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg`（支持在模组管理器或游戏内 `LethalConfig` 修改，升级时自动保留旧偏好）。

| 分类 | 配置项 | 默认值 | 作用说明 |
|---|---|---|---|
| `[Voice Settings]` | `Voice Line Frequency` | `1` | 怪物模仿频率倍率（`2` 翻倍，`0.5` 减半，`0` 关闭语音模仿） |
| `[Voice Settings]` | `Sync Voice Playback` | `true` | **房主开关**：开启后全员同步听见同一只怪物说同一句话 |
| `[Voice Settings]` | `Sync With Host` | `true` | **客机开关**：关闭后仅本机走纯本地配置与本地拟声，不影响他人 |
| `[Voice Settings]` | `Balanced Speaker Sampling` | `true` | 按说话人分桶均衡抽样防话痨霸榜，并让客机优先上传房主语音 |
| `[Voice Settings]` | `Min Voice Clip Duration` | `0.65` | 录音最短有效时长（`0.35`~`2.5` 秒），过滤咳嗽与敲键盘等极短杂音 |
| `[Voice Settings]` | `Dynamic Voice Broadcast Range` | `true` | 按怪物实际声音半径收敛广播距离，观战者按所看队友位置判距 |
| `[Voice Settings]` | `Use Opus Sync Codec` | `true` | 优先用内置 48 kHz Opus 压缩同步语音（关闭则改用无损 Delta-PCM） |
| `[Voice Settings]` | `In-Memory Voice Capture` | `true` | 内存直采队友语音，零临时 `.wav` 写盘 |
| `[Voice Settings]` | `Normalize Recorded Voices` | `true` | 自动去喷麦、平衡响度并柔和防破音 |
| `[Masked Mimicry]` | `Enable Realistic Masked` | `false` | 拟真假人总开关（仅本机画面），控制下方名字与外观模拟 |
| `[Masked Mimicry]` | `Name Simulation - 名字模拟` | `true` | 显示所模仿队友的名字（24 米与视线遮挡） |
| `[Masked Mimicry]` | `Appearance Simulation - 外观模拟` | `true` | 同步宇航服与饰品、隐藏面具和眼光、取消追逐抬手 |
| `[Masked Mimicry]` | `Match Mimicked Player Voice` | `true` | 假人优先播放其当前模仿队友本人的语音（未录到时自动回退） |
| `[Masked Mimicry]` | `Masked Voice Head Scale` | `true` | 外观模拟下的 Talking Heads 说话头部缩放联动（未安装时不生效） |
| `[Monster Voices]` | 原版怪物开关 / 模组怪黑白名单 | — | 单独开关 32 种 V81 原版怪，或用逗号指定模组怪白/黑名单 |
| `[Extra Settings]` | `Add custom sounds` | `false` | 开启后可在游戏目录 `Custom_Sounds` 放入自定义 `.wav` 音效 |
| `[Extra Settings]` | `Verbose Voice Logging` | `false` | 详细语音流日志，日常关闭减少写盘，仅排错时开启 |

### 安装、兼容与常见问题

- **适用版本**：Lethal Company **V81** + **BepInExPack 5.4.2100**；建议想听同步拟声的玩家一起安装并开启游戏内语音。
- **生态搭配**：可与 **RealisticMasked**、**HostRandomSize**（支持怪物体型变调同步拟声且双装无二次变调）、**LethalPerformance**、**LobbyCompatibility**（自动软注册为 `ClientOptional / None`）、**Mirage / OpusDotNet**（视觉/名牌自动礼让并内置标准 `libopus` 回退）、**BetterVoice**、**Talking Heads**、**MoreCompany**、**More_Suits**、**StayLobby**、**LethalChinese** 安心搭配使用。
- **会上传我的隐私录音或使用 AI 合成吗？**
  **不会。** 本模组不调用任何 AI 变声，也不连接任何外部服务器；联机同步仅通过游戏自带 Netcode 在当前房间队友之间临时转发短语音，离房或退出即清空。
- **会占满硬盘吗？**
  **不会。** 默认内存直采不向硬盘写临时 `.wav`，内存语音池上限 200 条且退出房间自动清空。

### 灵感来源与致谢

- 原版 **[Skinwalkers](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/)**（作者 `RugbugRedfern`）
- **[OptimizedSkinwalkers](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/)**（作者 `LynxDev`，[GitHub](https://github.com/lynxcool/OptimizedSkinwalkers)）
- **SkinwalkersCompat** 由 **AlanCratys（ALAN_TEAM）** 面向 V81 持续维护（[GitHub](https://github.com/AlanCratys/SkinwalkersCompat)），采用 **AGPL-3.0** 开源协议（详见 `LICENSE` 与 `NOTICE.md`）。

> **AI 辅助开发声明**：本模组由 ALAN_TEAM 在 AI 辅助下编写代码、文档、离线测试并绘制 `V81.00` 系列图标，已按社区规则勾选 Thunderstore `AI Generated` 标签。

</details>

<details>
<summary><strong>English</strong></summary>

### What's New & Key Features (2.4.1)

- **Balanced Crew-Wide Voice Pool (No Single-Speaker Monopoly)**
  Groups recorded clips by speaker so monsters sample every teammate evenly without immediate repeats. Synced clients prioritize uploading the host’s own voice, and at the 200-clip cap the oldest clip from the most talkative speaker is evicted—so quiet crewmates and the host are never drowned out.
- **Voice-Matched Masked Enemies**
  When a Masked enemy speaks, it prioritizes clips recorded from the exact teammate it is mimicking (falling back to the balanced crew pool if that player hasn't spoken yet). Works standalone and alongside `RealisticMasked`.
- **Synchronized Crew Playback + Seamless Mixed/Legacy Compatibility**
  When host and clients run `SkinwalkersCompat`, everyone nearby hears the exact same mimicked voice from the same monster at the same time. Fully backward compatible with `v2.3.x` (48 kHz Opus), `v2.2.0` (12 kHz ADPCM), and unmodded players; joining a vanilla host or setting `Sync With Host = false` automatically falls back to local-only mimicry.
- **48 kHz Native Opus Sync & Dynamic Broadcast Range**
  Uses Lethal Company's bundled Opus codec (5–11× smaller than lossless PCM, now with reusable native handles) and scales each monster's broadcast radius to its actual `creatureVoice.maxDistance` (+15 m margin, clamped 25–100 m), checking dead spectators against their spectated teammate's position.
- **Zero-Disk In-Memory Capture, Short-Noise Filtering & Loudness Balancing**
  Captures decoded teammate voices directly in memory (no `Dissonance_Diagnostics/*.wav` churn), filters out brief coughs/clicks (`Min Voice Clip Duration`, default `0.65s`), and applies 85 Hz rumble removal, active-speech RMS normalization, and soft-clip limiting (leaves `Custom_Sounds` untouched).
- **All 32 V81 Vanilla Creatures + Live Config Hot-Reload**
  Includes individual toggles for all 32 V81 vanilla creatures, modded enemy category/whitelist/blacklist filters, live mid-lobby host config re-sync (works with `LethalConfig`), and fixed `.cfg` saving alongside `LethalPerformance`.

---

### Multiplayer Compatibility

| Lobby Setup | Behavior |
|---|---|
| **Host + Clients on 2.4.x** | Full synced playback, balanced speaker pool, host-voice upload priority, voice-matched Masked, and live host config re-sync. |
| **Mixed 2.4.x + 2.3.x / 2.2.0** | Backward compatible: 2.3.x peers stay on 48 kHz Opus, 2.2.0 peers stay on 12 kHz ADPCM with zero errors. |
| **Client-only (Vanilla Host)** | Automatic local-only fallback with balanced speaker sampling, short-noise filtering, and Realistic Masked visuals. |
| **2.4.x Host + Unmodded Clients** | Unmodded players join normally without errors or wasted config packets; modded peers still sync. |

---

### Realistic Masked

Enable **Enable Realistic Masked** under **Masked Mimicry** (off by default). Visual options are local-only and do not alter attacks or hitboxes:

1. **Name Simulation (`Name Simulation - 名字模拟`)**: Displays the mimicked crewmate's name within 24 m and line of sight.
2. **Appearance Simulation (`Appearance Simulation - 外观模拟`)**: Mirrors suit and cosmetics, hides both masks and eye glow, suppresses the raised-arm chase pose, and optionally syncs Talking Heads head scaling.
3. **Voice Matching (`Match Mimicked Player Voice`)**: Prefers voice clips from the exact crewmate the Masked enemy is copying.

![Realistic Masked: Suit + MoreCompany Cosmetics + Overhead Name](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png)
*With the master switch ON, Masked enemies wear mimicked suits and MoreCompany cosmetics with the mapped player's name floating cleanly above.*

![Talking Heads Sync: Masked Head Scaling While Speaking](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png)
*With BomBom-TalkingHeads installed, mimicked voice playback smoothly scales the Masked head using Talking Heads' speed and multiplier.*

![Talking Heads Sync: Restored After Speech](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png)
*Once the mimicked voice clip ends, the Masked head and overhead label smoothly return to normal.*

---

### Key Settings

Edit via your mod manager, `LethalConfig`, or `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg` (existing settings carry over cleanly):

| Section | Key | Default | Description |
|---|---|---|---|
| `[Voice Settings]` | `Voice Line Frequency` | `1` | Mimic frequency multiplier (`2` = twice as often, `0.5` = half, `0` = disable) |
| `[Voice Settings]` | `Sync Voice Playback` | `true` | **Host toggle**: broadcast synced monster voices to opted-in clients |
| `[Voice Settings]` | `Sync With Host` | `true` | **Client toggle**: set `false` to stay strictly local without affecting others |
| `[Voice Settings]` | `Balanced Speaker Sampling` | `true` | Per-speaker balanced pool + host-voice upload prioritization |
| `[Voice Settings]` | `Min Voice Clip Duration` | `0.65` | Minimum trimmed voice clip length in seconds (`0.35`–`2.5`) to filter mic clicks/coughs |
| `[Voice Settings]` | `Dynamic Voice Broadcast Range` | `true` | Scales broadcast range to each monster's `creatureVoice.maxDistance` (+15 m, 25–100 m) |
| `[Voice Settings]` | `Use Opus Sync Codec` | `true` | Use built-in 48 kHz Opus compression for synced voice (falls back to lossless Delta-PCM if off) |
| `[Voice Settings]` | `In-Memory Voice Capture` | `true` | Capture teammate voices in memory without writing temp `.wav` files |
| `[Voice Settings]` | `Normalize Recorded Voices` | `true` | High-pass rumble removal, RMS loudness balancing, and soft-clip limiting |
| `[Masked Mimicry]` | `Enable Realistic Masked` | `false` | Local master switch for Realistic Masked name and appearance |
| `[Masked Mimicry]` | `Name Simulation - 名字模拟` | `true` | Copy the mimicked crewmate's name (24 m, line of sight) |
| `[Masked Mimicry]` | `Appearance Simulation - 外观模拟` | `true` | Copy suit and cosmetics, hide masks, and suppress reaching pose |
| `[Masked Mimicry]` | `Match Mimicked Player Voice` | `true` | Prefer voice clips from the exact crewmate a Masked enemy mimics |
| `[Masked Mimicry]` | `Masked Voice Head Scale` | `true` | Optional Talking Heads integration under appearance (inactive if absent) |
| `[Monster Voices]` | Vanilla toggles / Whitelist & Blacklist | — | Toggle any of the 32 V81 vanilla enemies or filter modded enemies by name |
| `[Extra Settings]` | `Add custom sounds` | `false` | Load custom `.wav` files from `<GameDir>/Custom_Sounds` |
| `[Extra Settings]` | `Verbose Voice Logging` | `false` | Emit per-clip capture/sync logs at Debug level by default to reduce disk I/O |

### FAQ

- **Does this mod use AI voice cloning or external servers?**
  No. It only replays short in-game voice clips recorded during your session. Synced clips are relayed solely through Lethal Company's own lobby Netcode and cleared when leaving the lobby.
- **Does it fill up my hard drive?**
  No. In-memory capture avoids writing temporary `.wav` files altogether, and the in-memory pool is capped at 200 clips and cleared on disconnect/exit.
- **Does it work with RealisticMasked / HostRandomSize / LethalPerformance / LobbyCompatibility / Mirage / OpusDotNet / BetterVoice / Talking Heads / MoreCompany?**
  Yes. All bridges (including `BMX.LobbyCompatibility` soft registration as `ClientOptional / None`, standard `libopus` fallback alongside `OpusDotNet`, and Masked visual/nameplate soft-yielding when `Mirage` is active) are soft-compatible with zero extra hard dependencies.

### Inspiration & Credits

- Original **Skinwalkers** by **RugbugRedfern** ([Thunderstore](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/))
- **OptimizedSkinwalkers** fork by **LynxDev** ([GitHub](https://github.com/lynxcool/OptimizedSkinwalkers) / [Thunderstore](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/))
- **SkinwalkersCompat** maintained by **AlanCratys (ALAN_TEAM)** ([GitHub](https://github.com/AlanCratys/SkinwalkersCompat)), licensed under **AGPL-3.0** (`LICENSE`, `NOTICE.md`).

> **AI Disclosure**: ALAN_TEAM used AI assistance for code, documentation, offline testing, and the `V81.00` series icon. Tagged `AI Generated` on Thunderstore.

</details>

## 语音与隐私 / Voice and privacy

启用前请告知房间内所有玩家并取得同意。默认从本机 Dissonance 播放流截取队友的声音，缓存在内存中供怪物模仿。未安装此模组的队友的声音也可能被采集。开启同步后，客机可向房主上传语音片段，房主可把片段发给兼容客机重放。接收方可能保留副本。

- 客机关闭 `Sync With Host`，房主关闭 `Sync Voice Playback` 可关闭相应同步。本地拟声仍可能采集声音。如不同意采集，请所有参与者停用模组并重启游戏。
- 关闭 `In-Memory Voice Capture` 可能启用 Dissonance 诊断 WAV 文件。模组会尝试删除已处理的文件，异常退出或文件占用可能留下副本。请在退出后检查 `Dissonance_Diagnostics`。返回主菜单或组件销毁时清理本机模组缓存，无法撤回已传出的片段。
- 整合包请保留 LICENSE、NOTICE.md、本说明及页首的免费源码链接。

Get everyone's consent before enabling this mod. Local playback may include unmodded teammates. Clips are normally buffered in memory for mimicry. With sync enabled, clients can upload clips to the host, which can relay them to compatible clients. Recipients can retain copies. Disable `Sync With Host` on clients or `Sync Voice Playback` on hosts to stop the respective sync. Local capture may continue. To prevent capture by this mod, everyone should disable it and restart. Returning to the main menu or destroying the component clears the local mod cache. With memory capture off, diagnostic WAV files may remain in `Dissonance_Diagnostics` after a crash or failed deletion. Check after quitting. Keep LICENSE, NOTICE.md and this README with the free source link when repackaging.

[完整对应源码与构建说明 · Corresponding source and build files · v2.4.1](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.1)
