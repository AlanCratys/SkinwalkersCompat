<h1 align="center">SkinwalkersCompat（拟声怪 V81 兼容重制版）</h1>

<p align="center">
  <img alt="Version 2.3.4" src="https://img.shields.io/badge/Version-2.3.4-E35B18?style=flat-square&labelColor=24282C">
  <img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C">
  <img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C">
  <img alt="Hybrid Sync / Client-Side" src="https://img.shields.io/badge/Sync-Hybrid%20%2F%20Client--Side-2F8F6B?style=flat-square&labelColor=24282C">
  <img alt="AI Assisted" src="https://img.shields.io/badge/AI-Assisted-7A5AF8?style=flat-square&labelColor=24282C">
  <a href="LICENSE"><img alt="AGPL-3.0" src="https://img.shields.io/badge/License-AGPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <strong>怪物会用队友的声音喊你。开启「拟真假人」后，假人还能穿上同一名队友的衣服，显示他的名字，藏起面具，追逐时也不再抬手。</strong><br>
  Monsters replay your crew’s voices. Enable Realistic Masked to copy a teammate’s name and outfit, hide the mask and keep the enemy’s arms down during a chase.
</p>

> **[2.3.4 免费源码和构建说明 · Corresponding source and build files](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.3.4)** · AGPL-3.0 · [ZIP](https://github.com/AlanCratys/SkinwalkersCompat/archive/refs/tags/v2.3.4.zip)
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

在 **Masked Mimicry** 中开启 **Enable Realistic Masked**。总开关默认关闭，下面两个板块默认开启，也可以单独选择。

1. **名字模拟**　显示被模仿玩家的名字，限 24 米内并受视线遮挡。自然生成的假人固定模仿一名队友，转化的假人优先使用原玩家。
2. **外观模拟**　使用同一名玩家的宇航服和饰品，隐藏面具与眼部发光，取消追逐时向前伸手的姿势。安装 Talking Heads 后可选说话头部缩放。

以上仅改变本机画面，不修改攻击判定或联机消息。升级保留旧名字与妆容开关，原宇航服开关并入外观模拟。下图为旧版效果。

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
| [Masked Mimicry] | Enable Realistic Masked | false | 拟真假人总开关，控制下方两个板块。 |
| [Masked Mimicry] | Name Simulation - 名字模拟 | true | 显示模仿对象的名字。 |
| [Masked Mimicry] | Appearance Simulation - 外观模拟 | true | 服装、饰品、隐藏面具和禁止追逐抬手一起生效。 |
| [Masked Mimicry] | Masked Voice Head Scale | true | 外观模拟下的 Talking Heads 联动，未安装时不生效。 |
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

Enable **Enable Realistic Masked** under **Masked Mimicry**. The master switch is off by default. With both groups on, a Masked enemy takes a single crewmate's identity. Changes are local and do not change attacks or networking.

1. **Name Simulation** displays that crewmate's name within 24 m and in line of sight.
2. **Appearance Simulation** matches the suit and accessories, hides the mask and eye glow, and suppresses the raised-arm chase pose. Talking Heads scaling is an optional effect within this group.

The name and cosmetic preferences carry over from earlier versions. The separate suit toggle is retired. Screenshots below show the previous build.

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
| [Masked Mimicry] | Enable Realistic Masked | false | Local master switch for both groups. |
| [Masked Mimicry] | Name Simulation - 名字模拟 | true | Copy the same crewmate's name. |
| [Masked Mimicry] | Appearance Simulation - 外观模拟 | true | Copy suit and cosmetics, hide the mask and suppress reaching. |
| [Masked Mimicry] | Masked Voice Head Scale | true | Optional Talking Heads integration under appearance. |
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

[完整对应源码与构建说明 · Corresponding source and build files · v2.3.4](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.3.4)
