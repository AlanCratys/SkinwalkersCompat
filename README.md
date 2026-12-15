<h1 align="center">SkinwalkersCompat（拟声怪 V81 兼容重制版）</h1>

<p align="center">
  <img alt="Version 2.3.0" src="https://img.shields.io/badge/Version-2.3.0-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Hybrid Sync / Client-Side" src="https://img.shields.io/badge/Sync-Hybrid%20%2F%20Client--Side-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="AGPL-3.0" src="https://img.shields.io/badge/License-AGPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>怪物学会了模仿你队友的声音——更清晰、全员同步听见、不伤硬盘，连面具人都会偷穿队友装扮。</strong><br>
  The monsters mimic your friends' voices — crisp 48kHz synced audio, zero-disk memory capture, loudness balancing, and Masked player cosmetic mimicry.
</p>

> **冲突提示 / Warning**：请勿与旧版 `RugbugRedfern-Skinwalkers` 或 `LynxDev-OptimizedSkinwalkers` 同时安装。Do **NOT** install alongside `RugbugRedfern-Skinwalkers` or `LynxDev-OptimizedSkinwalkers`.

---

<details open>
<summary><strong>中文介绍（拟声怪）</strong></summary>

### 为什么选 SkinwalkersCompat？

- **全员同步听到同一句，单人进房也能玩**
  房主和队友都装时，同一只怪物会在同一时刻对全队说出完全相同的队友语音，吓人效果翻倍；如果房主没装，或你想自己保留纯本地玩法（`Sync With Host = false`），会自动无缝回退为本地拟声，零报错、不挑房间。
- **48 kHz 高清 Opus 同步，音质清脆、带宽省 5 倍以上**
  全新 v3 同步协议直接复用游戏内置 Opus 语音编码，相比传统无损音频体积缩小约 **5~11 倍**，不仅声音清脆不糊不闷，联机也更流畅（原生库不可用时自动无损回退，并兼容 v2.2.0 队友）。
- **内存直采，告别临时录音写盘**
  默认直接从游戏语音内存截获队友声音，不再反复向硬盘写入和删除 `Dissonance_Diagnostics/*.wav`，彻底减少卡顿、文件占用告警和卡麦写爆磁盘风险。
- **自动去喷麦 + 响度平衡，更像真队友在叫你**
  录到的队友声音会自动去除低频喷麦与直流底噪，并做柔和的响度归一与防破音限幅，告别忽大忽小或突然炸麦（不影响 `Custom_Sounds` 自定义音效）。
- **假人（面具人）偷穿队友妆容与宇航服**
  自然生成与玩家转化的假人都会模仿真实队友的头饰妆容与宇航服（兼容 `MoreCompany`、`More_Suits` 及常见第三方骨骼挂件装饰 Mod），在昏暗走廊里更难分辨真假队友。
- **原生适配 V81 全 32 种怪物 + 模组怪黑白名单 + 中英双语配置**
  覆盖 V81 全部原版生物，支持按分类或手动黑白名单管理模组怪物；所有配置项自带简体中文与英文说明，打开 Gale / r2modman / LethalConfig 一眼看懂。

### 常用配置速览

配置文件路径：`BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg`（支持通过模组管理器直接修改）。

| 分类 | 配置项 | 默认值 | 作用说明 |
|---|---|---|---|
| `[Voice Settings]` | `Voice Line Frequency` | `1` | 怪物模仿频率倍率（`2` 翻倍，`0.5` 减半，`0` 关闭语音模仿） |
| `[Voice Settings]` | `Sync Voice Playback` | `true` | **房主开关**：开启后全员同步听见同一只怪物说同一句话 |
| `[Voice Settings]` | `Sync With Host` | `true` | **客机开关**：关闭后仅自己走纯本地配置与本地拟声，不影响他人 |
| `[Voice Settings]` | `Use Opus Sync Codec` | `true` | 优先用内置 48 kHz Opus 压缩同步语音（关闭则改用无损 Delta-PCM） |
| `[Voice Settings]` | `In-Memory Voice Capture` | `true` | 内存直采队友语音，零临时 `.wav` 写盘 |
| `[Voice Settings]` | `Normalize Recorded Voices` | `true` | 自动去喷麦、平衡响度并柔和防破音 |
| `[Masked Mimicry]` | `Masked Mimic Player Cosmetics` | `true` | 假人模仿真实队友的妆容装饰（兼容 MoreCompany 等） |
| `[Masked Mimicry]` | `Masked Match Player Suit` | `true` | 自然生成的假人同步模仿对应队友的宇航服 |
| `[Monster Voices]` | 原版怪物开关 / 模组怪黑白名单 | — | 单独开关 32 种 V81 原版怪，或用逗号指定模组怪白/黑名单 |
| `[Extra Settings]` | `Add custom sounds` | `false` | 开启后可在游戏目录 `Custom_Sounds` 放入自定义 `.wav` 音效 |

### 安装、兼容与常见问题

- **适用版本**：Lethal Company **V81** + **BepInExPack 5.4.2100**，所有想听到怪物拟声的玩家建议安装并开启游戏内麦克风。
- **生态搭配**：可与 **BetterVoice**（提升源头语音清晰度）、**MoreCompany**、**More_Suits**、**LethalChinese** 安心搭配使用。
- **会上传我的隐私录音或使用 AI 合成吗？**
  **不会。** 本模组不调用任何 AI 变声，也不连接任何外部服务器；联机同步仅通过游戏自带 Netcode 在当前房间队友之间临时转发短语音，离房或退出即清空。
- **会占满硬盘吗？**
  **不会。** 默认内存直采不向硬盘写临时 `.wav`，内存缓存上限 200 条且退出房间自动清空。

### 灵感来源与致谢

- 原版 **[Skinwalkers](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/)**（作者 `RugbugRedfern`）
- **[OptimizedSkinwalkers](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/)**（作者 `LynxDev`，[GitHub](https://github.com/lynxcool/OptimizedSkinwalkers)）
- **SkinwalkersCompat** 由 **AlanCratys（ALAN_TEAM）** 面向 V81 持续维护（[GitHub](https://github.com/AlanCratys/SkinwalkersCompat)），采用 **AGPL-3.0** 开源协议（详见 `LICENSE` 与 `NOTICE.md`）。

> **AI 辅助开发声明**：本模组由 ALAN_TEAM 在 AI 辅助下编写代码、文档与测试，并已按社区规则勾选 Thunderstore `AI Generated` 标签。

</details>

<details>
<summary><strong>English</strong></summary>

### Why SkinwalkersCompat?

- **Synchronized Crew-Wide Mimicry + Automatic Local Fallback**
  When host and clients both install `SkinwalkersCompat`, every nearby player hears the **exact same mimicked voice from the exact same monster at the exact same moment**. Joining a vanilla host (or setting `Sync With Host = false` on your own client) seamlessly falls back to pure client-side local playback with zero errors.
- **Crisp 48 kHz Native Opus Sync (5–11× Smaller Packets)**
  Unified v3 sync protocol leverages Lethal Company's built-in Opus voice codec at 48 kHz (default 48 kbps) for clear wideband speech at tiny network bandwidth, with automatic lossless Delta-PCM fallback and backward compatibility for v2.2.0 peers.
- **Zero-Disk In-Memory Voice Capture**
  Captures decoded teammate speech directly from Dissonance playback in memory—no more writing, polling, and deleting temporary `Dissonance_Diagnostics/*.wav` files on your drive.
- **Automatic Rumble Removal & Loudness Balancing**
  Recorded clips get lightweight 85 Hz high-pass filtering, active-speech RMS loudness normalization, and soft-clip limiting so monsters sound consistently clear and natural without ear-piercing clipping (leaves `Custom_Sounds` untouched).
- **Masked Enemy Cosmetic & Suit Mimicry**
  Both naturally spawned and player-converted Masked enemies mimic real crewmates' hats/cosmetics (compatible with `MoreCompany` and third-party bone-attached cosmetic mods) and suits (`More_Suits`).
- **Full Lethal Company V81 Support & Bilingual Configs**
  Supports all 32 V81 vanilla creatures, modded enemy category toggles plus manual Whitelist/Blacklist, and clear English + Simplified Chinese descriptions in Gale / r2modman / LethalConfig.

### Key Settings

Edit via your mod manager or `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg`:

| Section | Key | Default | Description |
|---|---|---|---|
| `[Voice Settings]` | `Voice Line Frequency` | `1` | Mimic frequency multiplier (`2` = twice as often, `0.5` = half, `0` = disable) |
| `[Voice Settings]` | `Sync Voice Playback` | `true` | **Host toggle**: broadcast synced monster voices to all opted-in clients |
| `[Voice Settings]` | `Sync With Host` | `true` | **Client toggle**: set `false` to stay strictly local without affecting others |
| `[Voice Settings]` | `Use Opus Sync Codec` | `true` | Use built-in 48 kHz Opus compression for v3 sync (falls back to lossless Delta-PCM if off) |
| `[Voice Settings]` | `In-Memory Voice Capture` | `true` | Capture teammate voices in memory without writing temp `.wav` files |
| `[Voice Settings]` | `Normalize Recorded Voices` | `true` | High-pass rumble removal, RMS loudness balancing, and soft-clip limiting |
| `[Masked Mimicry]` | `Masked Mimic Player Cosmetics` | `true` | Masked enemies wear mimicked crewmates' cosmetics (`MoreCompany` & 3rd-party) |
| `[Masked Mimicry]` | `Masked Match Player Suit` | `true` | Naturally spawned Masked enemies also match the mimicked crewmate's suit |
| `[Monster Voices]` | Vanilla toggles / Whitelist & Blacklist | — | Toggle any of the 32 V81 vanilla enemies or filter modded enemies by name |
| `[Extra Settings]` | `Add custom sounds` | `false` | Load custom `.wav` files from `<GameDir>/Custom_Sounds` |

### FAQ

- **Does this mod use AI voice cloning or external servers?**
  No. It only replays short in-game voice clips recorded during your session. Synced clips are relayed solely through Lethal Company's own lobby Netcode and cleared when leaving the lobby.
- **Does it fill up my hard drive?**
  No. In-memory capture avoids writing temporary `.wav` files altogether, and the in-memory pool is capped at 200 clips and cleared on disconnect/exit.
- **Does it work with BetterVoice / MoreCompany / LethalChinese?**
  Yes! `BetterVoice` improves source voice clarity, `MoreCompany` cosmetics are mirrored onto Masked enemies, and all settings include native Chinese + English hints.

### Inspiration & Credits

- Original **Skinwalkers** by **RugbugRedfern** ([Thunderstore](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/))
- **OptimizedSkinwalkers** fork by **LynxDev** ([GitHub](https://github.com/lynxcool/OptimizedSkinwalkers) / [Thunderstore](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/))
- **SkinwalkersCompat** maintained by **AlanCratys (ALAN_TEAM)** ([GitHub](https://github.com/AlanCratys/SkinwalkersCompat)), licensed under **AGPL-3.0** (`LICENSE`, `NOTICE.md`).

> **AI Disclosure**: ALAN_TEAM used AI assistance for code, documentation, and testing. Tagged `AI Generated` on Thunderstore.

</details>
