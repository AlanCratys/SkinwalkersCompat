<h1 align="center">SkinwalkersCompat（拟声怪 V81 兼容重制版）</h1>

<p align="center">
  <img alt="Version 2.3.3" src="https://img.shields.io/badge/Version-2.3.3-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Hybrid Sync / Client-Side" src="https://img.shields.io/badge/Sync-Hybrid%20%2F%20Client--Side-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="AGPL-3.0" src="https://img.shields.io/badge/License-AGPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>怪物学会了模仿你队友的声音——更清晰、全员同步听见、不伤硬盘，还内置可选的「拟真假人」模式。</strong><br>
  The monsters mimic your friends' voices — crisp 48kHz synced audio, zero-disk capture, loudness balancing, and an optional Realistic Masked mode.
</p>

> **[免费获取 2.3.3 对应源码和构建说明 · Free source and build files](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.3.3)** · AGPL-3.0 · [ZIP](https://github.com/AlanCratys/SkinwalkersCompat/archive/refs/tags/v2.3.3.zip)
>
> 房主请在开局前将此链接和语音说明提供给所有参与者，包括未安装模组的队友。Hosts should share this link and the voice notice with everyone before play, including players without the mod.

> **冲突提示 / Warning**：请勿与旧版 `RugbugRedfern-Skinwalkers` 或 `LynxDev-OptimizedSkinwalkers` 同时安装。Do **NOT** install alongside `RugbugRedfern-Skinwalkers` or `LynxDev-OptimizedSkinwalkers`.

---

<details open>
<summary><strong>中文介绍（拟声怪）</strong></summary>

### 为什么选 SkinwalkersCompat？

- **全员同步听到同一句，单人进房也能玩**
  房主和队友都装时，同一只怪物会在同一时刻对全队说出完全相同的队友语音，吓人效果翻倍；如果房主没装，或你想自己保留纯本地玩法（`Sync With Host = false`），会自动无缝回退为本地拟声，具体表现取决于房间配置。
- **48 kHz 高清 Opus 同步，音质清脆、带宽省 5 倍以上**
  全新 v3 同步协议直接复用游戏内置 Opus 语音编码，相比传统无损音频体积缩小约 **5~11 倍**，不仅声音清脆不糊不闷，联机也更流畅（原生库不可用时自动无损回退，并兼容 v2.2.0 队友）。
- **内存直采，告别临时录音写盘**
  默认直接从游戏语音内存截获队友声音，不再反复向硬盘写入和删除 `Dissonance_Diagnostics/*.wav`，彻底减少卡顿、文件占用告警和卡麦写爆磁盘风险。
- **自动去喷麦 + 响度平衡，更像真队友在叫你**
  录到的队友声音会自动去除低频喷麦与直流底噪，并做柔和的响度归一与防破音限幅，告别忽大忽小或突然炸麦（不影响 `Custom_Sounds` 自定义音效）。
- **原生适配 V81 全 32 种怪物 + 模组怪黑白名单 + 中英双语配置**
  覆盖 V81 全部原版生物，支持按分类或手动黑白名单管理模组怪物；所有配置项自带简体中文与英文说明，打开 Gale / r2modman / LethalConfig 一眼看懂。

---

### 拟真假人（Realistic Masked）

觉得普通假人（面具人）一眼就能看穿？`[Masked Mimicry]` 提供了独立的 **拟真假人总开关（`Enable Realistic Masked`，默认关闭 `false`）**，仅影响本机视觉、零网络同步负担。开启总开关后，下方三项子开关默认全部开启，也可按需单独开关：

1. **服饰与宇航服模仿（`Masked Mimic Player Cosmetics` & `Masked Match Player Suit`，默认 `true`）**
   自然生成与玩家转化的假人都会偷穿真实队友的饰品与宇航服（兼容 `MoreCompany`、`More_Suits` 及第三方骨骼挂件装饰 Mod）。
2. **头顶显示玩家名字（`Show Player Name Above Masked`，默认 `true`）**
   假人头顶显示其模仿队友的名字，支持 24m 距离裁剪与墙体/门视线遮挡（防隔墙透视），并自动避开头饰与说话缩放。
3. **兼容 Talking Heads 说话头部缩放（`Masked Voice Head Scale`，默认 `true`；未安装 Talking Heads 时不生效）**
   仅在检测到 `BomBom-TalkingHeads` 时自动激活，同步其缩放速率与倍率；假人播放模仿语音时头部随真实语音振幅平滑放大，播完自动复原。未安装 Talking Heads 时保持静默不生效，也不会改动真人头部。

![拟真假人：宇航服 + MoreCompany 饰品 + 头顶玩家名](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png)
*开启总开关后，假人自动穿上队友的宇航服与 MoreCompany 头饰，并在头顶清晰显示对应玩家名。*

![Talking Heads 联动：假人模仿语音时头部平滑放大](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png)
*安装 Talking Heads 后，假人播放模仿队友语音时头部会按实时音量平滑放大（同步 Talking Heads 速率与倍率）。*

![Talking Heads 联动：语音播完后头部平滑复原](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png)
*语音播完后头部自然恢复原尺寸，头顶玩家名同步平滑复位。*

---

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
| `[Masked Mimicry]` | **`Enable Realistic Masked`** | **`false`** | **拟真假人总开关**：关闭时停用全部拟真假人效果；开启后下方三项子开关默认全部开启 |
| `[Masked Mimicry]` | `Masked Mimic Player Cosmetics` | `true` | **子开关 1 · 服饰**：模仿队友妆容装饰（兼容 `MoreCompany` 等，需总开关开启） |
| `[Masked Mimicry]` | `Masked Match Player Suit` | `true` | **子开关 1 · 宇航服**：自然假人同步穿对应队友宇航服（兼容 `More_Suits`） |
| `[Masked Mimicry]` | `Show Player Name Above Masked` | `true` | **子开关 2 · 名字**：假人头顶显示映射玩家名（24m + 视线遮挡，需总开关开启） |
| `[Masked Mimicry]` | `Masked Voice Head Scale` | `true` | **子开关 3 · Talking Heads**：假人说话头部缩放（需总开关开启且安装 Talking Heads 才生效） |
| `[Masked Mimicry]` | `Masked Voice Head Scale Strength` | `2.5` | 说话缩放强度系数（`0`~`10`，`2.5` 即与 Talking Heads 倍率 1:1 同步） |
| `[Masked Mimicry]` | `Masked Voice Head Scale Max` | `0.8` | 最大额外缩放量（`0`~`2`，`0.8` 即最多放大到 1.8 倍） |
| `[Monster Voices]` | 原版怪物开关 / 模组怪黑白名单 | — | 单独开关 32 种 V81 原版怪，或用逗号指定模组怪白/黑名单 |
| `[Extra Settings]` | `Add custom sounds` | `false` | 开启后可在游戏目录 `Custom_Sounds` 放入自定义 `.wav` 音效 |

### 安装、兼容与常见问题

- **适用版本**：Lethal Company **V81** + **BepInExPack 5.4.2100**，所有想听到怪物拟声的玩家建议安装并开启游戏内麦克风。
- **生态搭配**：可与 **BetterVoice**、**Talking Heads**、**MoreCompany**、**More_Suits**、**LethalChinese** 安心搭配使用；检测到 Talking Heads 且开启拟真假人后，真人语音由 Talking Heads 缩放、假人拟声由本 Mod 同步缩放，未安装 Talking Heads 时缩放自动静默不生效。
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
- **Full Lethal Company V81 Support & Bilingual Configs**
  Supports all 32 V81 vanilla creatures, modded enemy category toggles plus manual Whitelist/Blacklist, and clear English + Simplified Chinese descriptions in Gale / r2modman / LethalConfig.

---

### Realistic Masked

Want Masked enemies to blend right in with your crew? `[Masked Mimicry]` provides a client-side **Master Switch (`Enable Realistic Masked`, default `false`)** with zero network overhead. Turning it ON automatically enables three default-`true` sub-switches, each individually toggleable:

1. **Cosmetics & Suit Mimicry (`Masked Mimic Player Cosmetics` & `Masked Match Player Suit`, default `true`)**
   Both naturally spawned and player-converted Masked enemies mimic connected crewmates' cosmetics (`MoreCompany` & 3rd-party bone-attached mods) and suits (`More_Suits`).
2. **Overhead Player Name (`Show Player Name Above Masked`, default `true`)**
   Displays the mapped crewmate's name above each Masked enemy with 24m range & line-of-sight occlusion (no wallhacks), automatically clearing tall hats and head scaling.
3. **Talking Heads Compatibility (`Masked Voice Head Scale`, default `true`; inactive if Talking Heads is absent)**
   Activates **only when `BomBom-TalkingHeads` is installed**, mirroring its live `ScaleSpeed` and `AmplitudeMultiplier` so mimicked speech smoothly scales the Masked's head bone and restores it afterward. Automatically does nothing when Talking Heads is not installed.

![Realistic Masked: Suit + MoreCompany Cosmetics + Overhead Name](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png)
*With the master switch ON, Masked enemies wear mimicked suits and MoreCompany cosmetics with the mapped player's name floating cleanly above.*

![Talking Heads Sync: Masked Head Scaling While Speaking](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png)
*With BomBom-TalkingHeads installed, mimicked voice playback smoothly scales the Masked head using Talking Heads' speed and multiplier.*

![Talking Heads Sync: Restored After Speech](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png)
*Once the mimicked voice clip ends, the Masked head and overhead label smoothly return to normal.*

---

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
| `[Masked Mimicry]` | **`Enable Realistic Masked`** | **`false`** | **Master switch**: OFF disables all Realistic Masked visuals; ON enables all 3 sub-switches below by default |
| `[Masked Mimicry]` | `Masked Mimic Player Cosmetics` | `true` | **Sub-option 1 (Cosmetics)**: mimic crewmates' cosmetics (`MoreCompany` & 3rd-party; requires Master ON) |
| `[Masked Mimicry]` | `Masked Match Player Suit` | `true` | **Sub-option 1 (Suit)**: naturally spawned Masked enemies match the mimicked player's suit (`More_Suits`) |
| `[Masked Mimicry]` | `Show Player Name Above Masked` | `true` | **Sub-option 2 (Name)**: show the mapped player's name above each Masked (24m + LOS; requires Master ON) |
| `[Masked Mimicry]` | `Masked Voice Head Scale` | `true` | **Sub-option 3 (Talking Heads)**: scale Masked head on mimicked speech (requires Master ON + Talking Heads installed) |
| `[Masked Mimicry]` | `Masked Voice Head Scale Strength` | `2.5` | Relative speech-scaling strength (`0`–`10`; `2.5` = 1:1 with Talking Heads' `AmplitudeMultiplier`) |
| `[Masked Mimicry]` | `Masked Voice Head Scale Max` | `0.8` | Maximum extra scale (`0`–`2`; `0.8` means at most 1.8x original size) |
| `[Monster Voices]` | Vanilla toggles / Whitelist & Blacklist | — | Toggle any of the 32 V81 vanilla enemies or filter modded enemies by name |
| `[Extra Settings]` | `Add custom sounds` | `false` | Load custom `.wav` files from `<GameDir>/Custom_Sounds` |

### FAQ

- **Does this mod use AI voice cloning or external servers?**
  No. It only replays short in-game voice clips recorded during your session. Synced clips are relayed solely through Lethal Company's own lobby Netcode and cleared when leaving the lobby.
- **Does it fill up my hard drive?**
  No. In-memory capture avoids writing temporary `.wav` files altogether, and the in-memory pool is capped at 200 clips and cleared on disconnect/exit.
- **Does it work with BetterVoice / Talking Heads / MoreCompany / LethalChinese?**
  Yes. `BetterVoice` improves source clarity, `MoreCompany` & `More_Suits` cosmetics/suits can be mirrored when `Enable Realistic Masked` is enabled, and `BomBom-TalkingHeads`'s `ScaleSpeed` & `AmplitudeMultiplier` are automatically synced for Masked speech (inactive when Talking Heads is not installed).

### Inspiration & Credits

- Original **Skinwalkers** by **RugbugRedfern** ([Thunderstore](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/))
- **OptimizedSkinwalkers** fork by **LynxDev** ([GitHub](https://github.com/lynxcool/OptimizedSkinwalkers) / [Thunderstore](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/))
- **SkinwalkersCompat** maintained by **AlanCratys (ALAN_TEAM)** ([GitHub](https://github.com/AlanCratys/SkinwalkersCompat)), licensed under **AGPL-3.0** (`LICENSE`, `NOTICE.md`).

> **AI Disclosure**: ALAN_TEAM used AI assistance for code, documentation, and testing. Tagged `AI Generated` on Thunderstore.

</details>

## 语音与隐私 / Voice and privacy

启用前请告知房间内所有玩家并取得同意。默认从本机 Dissonance 播放流截取队友的声音，缓存在内存中供怪物模仿。未安装此模组的队友的声音也可能被采集。开启同步后，客机可向房主上传语音片段，房主可把片段发给兼容客机重放。接收方可能保留副本。

- 客机关闭 `Sync With Host`，房主关闭 `Sync Voice Playback` 可关闭相应同步。本地拟声仍可能采集声音。如不同意采集，请所有参与者停用模组并重启游戏。
- 关闭 `In-Memory Voice Capture` 可能启用 Dissonance 诊断 WAV 文件。模组会尝试删除已处理的文件，异常退出或文件占用可能留下副本。请在退出后检查 `Dissonance_Diagnostics`。返回主菜单或组件销毁时清理本机模组缓存，无法撤回已传出的片段。
- 整合包请保留 LICENSE、NOTICE.md、本说明及页首的免费源码链接。

Get everyone's consent before enabling this mod. Local playback may include unmodded teammates. Clips are normally buffered in memory for mimicry. With sync enabled, clients can upload clips to the host, which can relay them to compatible clients. Recipients can retain copies. Disable `Sync With Host` on clients or `Sync Voice Playback` on hosts to stop the respective sync. Local capture may continue. To prevent capture by this mod, everyone should disable it and restart. Returning to the main menu or destroying the component clears the local mod cache. With memory capture off, diagnostic WAV files may remain in `Dissonance_Diagnostics` after a crash or failed deletion. Check after quitting. Keep LICENSE, NOTICE.md and this README with the free source link when repackaging.

[完整对应源码与构建说明 · Corresponding source and build files · v2.3.3](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.3.3)
