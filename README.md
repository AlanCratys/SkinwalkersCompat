<h1 align="center">SkinwalkersCompat</h1>

<p align="center">
  <a href="https://github.com/AlanCratys/SkinwalkersCompat/releases"><img alt="Version 2.4.2" src="https://img.shields.io/badge/Version-2.4.2-E35B18?style=flat-square&labelColor=24282C"></a>
  <a href="https://store.steampowered.com/app/1966720/Lethal_Company/"><img alt="Lethal Company V81" src="https://img.shields.io/badge/Lethal%20Company-V81-E35B18?style=flat-square&labelColor=24282C"></a>
  <a href="https://bepinex.org/"><img alt="BepInEx 5" src="https://img.shields.io/badge/BepInEx-5-526D82?style=flat-square&labelColor=24282C"></a>
  <a href="https://github.com/AlanCratys/SkinwalkersCompat/blob/main/LICENSE"><img alt="AGPL-3.0" src="https://img.shields.io/badge/License-AGPL--3.0-E35B18?style=flat-square&labelColor=24282C"></a>
</p>

<p align="center">
  <a href="#中文">中文介绍</a> ·
  <a href="#english">English</a> ·
  <a href="https://github.com/AlanCratys/SkinwalkersCompat/blob/main/CHANGELOG.md">更新日志 / Changelog</a> ·
  <a href="https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.2">源码 / Source (v2.4.2)</a>
</p>

> **AGPL-3.0 免费源码 / Free Source**：[v2.4.2](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.2) · [ZIP](https://github.com/AlanCratys/SkinwalkersCompat/archive/refs/tags/v2.4.2.zip)（开局前请告知所有参与者本链接与下方语音说明 / Please share this link and the voice notice below with everyone before play）。请勿与旧版 `RugbugRedfern-Skinwalkers` 或 `LynxDev-OptimizedSkinwalkers` 同时安装 / Do **NOT** install alongside legacy `Skinwalkers` or `OptimizedSkinwalkers`.

---

## 中文

**致命公司 V81 拟声怪兼容重制版**　怪物会均衡地用每一位队友的声音喊你。房主与队友同装时，附近玩家会在同一时刻听到同一只怪物说出完全相同的语音；只自己安装或进纯原版房间时，会自动静默回退为纯本地拟声，不拦原版队友进房。

**全队均衡抽样 · 48kHz Opus 同步 · 假人声皮一致 · 分星球假人概率 · 联机防爆破保护**

### 拟真假人与声皮一致

在配置项 **Masked Mimicry** 中开启 **Enable Realistic Masked**（默认关闭，仅影响本机画面，不改变攻击判定）后，自然生成与玩家转化的假人都会稳定模仿同一名队友的宇航服、饰品与头顶名字，隐藏面具和眼光并放下追逐抬手；开口说话时还会优先播放这名队友本人的录音，穿谁的衣服、顶谁的名字，就说谁的话。

![拟真假人：宇航服 + MoreCompany 饰品 + 头顶玩家名](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png)

如果同时安装了 **BomBom-TalkingHeads**，假人模仿语音时头部还会随实时音量平滑放大，播完后自然复原（未安装时自动不生效）；头顶名字仅在 24 米内且无墙体遮挡时显示，不会隔墙透视。

![Talking Heads 联动：假人模仿语音时头部平滑放大](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png)

![Talking Heads 联动：语音播完后头部平滑复原](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png)

### 安装与混装

1. 在 Gale、r2modman 或 Thunderstore Mod Manager 中安装 **ALAN_TEAM / SkinwalkersCompat**，管理器会自动安装 BepInExPack。请停用同一配置档中的旧版 `Skinwalkers` 或 `OptimizedSkinwalkers`。
2. 建议想同步听到同一句拟声的房主与队友一起安装并开启游戏内语音；房主在局内通过 **LethalConfig** 调整频率、怪物开关或黑白名单会即时生效并同步给已连接队友。
3. 不使用 LethalConfig 时，退出游戏后编辑 `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg` 即可，升级会自动保留原有偏好。

| 房间组合 | 实际表现 |
| --- | --- |
| 房主 + 队友都装 `2.4.x` | 全员同步听到同一只怪说同一句；全队声音均衡、房主声音稳定入池、假人优先声皮一致、局内热改配置即时生效 |
| `2.4.x` 与 `2.3.x / 2.2.0` 混装 | 完全向下兼容：`2.3.x` 继续走 48 kHz Opus，`2.2.0` 自动兼容 12 kHz ADPCM，无报错断连 |
| 仅自己安装（进原版房主房间） | 自动切换纯本地拟声，照常享受说话人均衡、短杂音过滤、假人声皮一致与拟真假人外观，不影响原版队友 |
| 房主安装、部分队友纯原版 | 装了模组的队友同步收听；纯原版队友正常进房无报错，且不会收到多余同步消息 |

<details>
<summary><strong>常用配置与自定义音效</strong></summary>

配置文件路径：`BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg`（所有选项均带中英双语说明）。

| 分组 | 配置项 | 默认值 | 说明 |
| --- | --- | --- | --- |
| 语音设置 | `Voice Line Frequency` | `1` | 怪物模仿频率倍率（`2` 翻倍、`0.5` 减半、`0` 关闭模仿） |
| 语音设置 | `Sync Voice Playback` | `true` | **房主开关**：向已安装模组的队友同步广播同一句怪物拟声 |
| 语音设置 | `Sync With Host` | `true` | **客机开关**：关闭后仅本机走纯本地配置与本地拟声，不影响他人 |
| 语音设置 | `Balanced Speaker Sampling` | `true` | 按说话人均衡抽样防话痨霸榜，并优先收录房主语音 |
| 语音设置 | `Min Voice Clip Duration` | `0.65` | 录音最短有效时长（`0.35~2.5` 秒），过滤咳嗽、敲键盘与开关麦杂音 |
| 语音设置 | `Normalize Recorded Voices` | `true` | 自动去喷麦、平衡响度与柔和防破音（不影响 `Custom_Sounds`） |
| 拟真假人 | `Enable Realistic Masked` | `false` | 拟真假人总开关（仅本机画面），开启后控制下方名字与外观模拟 |
| 拟真假人 | `Name Simulation - 名字模拟` | `true` | 显示所模仿队友的名字（限 24 米与视线遮挡） |
| 拟真假人 | `Appearance Simulation - 外观模拟` | `true` | 同步宇航服与饰品、隐藏面具和眼光、放下追逐抬手 |
| 拟真假人 | `Match Mimicked Player Voice` | `true` | 假人开口时优先播放它当前模仿队友本人的语音（未录到时回退全队池） |
| 拟真假人 | `Masked Voice Head Scale` | `true` | 外观模拟下的 Talking Heads 说话头部缩放联动（未安装时不生效） |
| 假人生成概率 | `Enable Custom Masked Spawn Rate` | `false` | **房主开关（默认关闭）**：开启后可按星球自定义假人自然生成概率，兼容纯原版队友 |
| 假人生成概率 | `Default Masked Spawn Chance` / 各原版星球 | `-1` | `-1` 保持原版、`0` 禁用自然刷假人、`1~100` 为生成概率（%），覆盖全部 11 颗可玩原版星球 |
| 假人生成概率 | `Modded Moons Spawn Chance` | 留空 | 模组星球单独概率（逗号分隔，如 `Aquatis:20, modded:10`），自动避开公司星 |
| 怪物开关 | 原版 32 种怪物 / 模组怪黑白名单 | — | 逐一开关 V81 全部 32 种原版怪，或按分类与逗号名单筛选模组怪 |
| 额外设置 | `Add custom sounds` / `Custom sounds frequency` | `false` / `50` | 开启后从 `Custom_Sounds` 加载自定义 `.wav` 音效并调节占比（仅本机可听） |
| 额外设置 | `Keep Files Between Sessions` | `false` | 默认关闭（零写盘内存直采）；开启后回退磁盘录音并跨局保留 `.wav` |
| 额外设置 | `Verbose Voice Logging` | `false` | 详细语音排错日志，日常保持关闭减少写盘 |

</details>

### 核心特色与生态兼容

| 体验 | 说明 |
| --- | --- |
| 全队声线均衡与声皮一致 | 按说话人均衡抽样，避免话痨或开麦队友霸占拟声池与连续复读同一人；客机优先回传房主本人语音，房主与安静队友的声音都能稳定出现；假人优先使用当前伪装队友本人的语音，独立使用或搭配 `RealisticMasked` 均生效 |
| 清晰省流与零写盘 | 内存直采队友语音，免去 `Dissonance_Diagnostics/*.wav` 反复写盘与报错；内置 48 kHz Opus 压缩同步（包体缩小 5～11 倍）与动态距离广播，自动过滤极短杂音、去喷麦并平衡音量 |
| 联机安全与防炸麦 | 主客双端内置流量保护与异常包过滤，防止恶意发包导致房间卡顿或音频内存暴涨；自动拦截无效静音与损坏语音，柔和压限过响炸麦片段，正常人声原样清晰播放 |
| 可选分星球假人生成概率 | 在 `[Masked Spawn Rate]` 中默认关闭；房主开启后可按星球单独调节 11 颗原版星球或任意模组星球的假人自然生成概率（`0~100%`，`-1` 保持原版），守恒原版室内算力与上限且完全兼容纯原版队友 |
| 常见大整合包原生兼容 | 完整支持 V81 全部 32 种原版怪与模组怪黑白名单；自动向 `BMX.LobbyCompatibility` 标绿注册（`ClientOptional / None`）；兼容 `LethalPerformance`、`OpusDotNet`、`Mirage`、`RealisticMasked`、`HostRandomSize`、`Talking Heads`、`MoreCompany`、`More_Suits`、`BetterVoice`、`StayLobby` 与 `LethalChinese` |

### 语音与隐私说明

启用前请告知房间内所有玩家并取得同意。本模组**不使用任何 AI 变声，也不连接任何外部服务器**；联机同步仅通过游戏自带联机通道在当前房间队友之间临时转发短语音，离房或退出即清空本地缓存。

- 客机关闭 `Sync With Host` 或房主关闭 `Sync Voice Playback` 可关闭联机同步；本地拟声仍可能采集队友声音（含未安装模组的队友）。如不同意采集，请所有参与者停用模组并重启游戏。
- 开启 `Keep Files Between Sessions` 时会回退使用 Dissonance 诊断 `.wav` 文件并跨局保留；异常退出或文件占用也可能留下临时文件，请在退出后检查游戏目录下的 `Dissonance_Diagnostics`。
- 整合包二次分发请保留 `LICENSE`、`NOTICE.md`、本说明及对应版本免费源码链接。

<details>
<summary><strong>常见问题</strong></summary>

- **会占满硬盘或越玩越卡吗？** 不会。默认内存直采不写临时 `.wav`，内存池上限 200 条、退回主菜单自动清空，并默认关闭高频语音日志写盘。
- **装了 `Mirage` 或 `OpusDotNet` 会冲突吗？** 不会。同装 `OpusDotNet` 时会自动兼容标准 Opus 接口；同装 `Mirage` 且开启其假人视觉或名牌时会自动礼让，避免画面重叠。
- **升级后旧配置会丢吗？** 不会。升级时会自动保留并迁移旧配置，且与 `LethalPerformance` 和 `LethalConfig` 正常兼容保存。

</details>

---

## English

**Lethal Company V81 Voice-Mimicking Overhaul**　Monsters mimic every crewmate evenly so one talkative mic never dominates. When both host and clients install `SkinwalkersCompat`, nearby players hear the exact same mimicked voice from the same monster at the same time; when joining an unmodded host (or disabling `Sync With Host`), it seamlessly falls back to pure client-side mimicry without blocking vanilla players.

**Balanced Crew Pool · 48 kHz Opus Sync · Voice-Matched Realistic Masked · Per-Moon Masked Spawn Rate · Hardened Sync**

### Realistic Masked & Voice Matching

Enable **Enable Realistic Masked** under **Masked Mimicry** (off by default, client-side visual only—does not alter attacks or hitboxes). Both naturally spawned and converted Masked enemies copy a crewmate's suit, `MoreCompany`/bone cosmetics, and overhead player name (24 m range with line-of-sight occlusion), hide both masks and glowing eyes, lower the raised-arm chase pose, and prioritize voice clips from that exact crewmate.

With **BomBom-TalkingHeads** installed, mimicked Masked speech also smoothly scales the Masked head in sync with live voice volume and restores it afterward (automatically inactive if Talking Heads is not installed).

| Outfit, Cosmetics & Nameplate | Talking Heads: Speaking | Talking Heads: Idle |
| :---: | :---: | :---: |
| ![Realistic Masked suit, cosmetics, and overhead name](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-cosmetics-name.png) | ![Talking Heads head scale while speaking](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-speaking.png) | ![Talking Heads restored after speech](https://raw.githubusercontent.com/AlanCratys/SkinwalkersCompat/main/docs/images/masked-talkingheads-idle.png) |

### Installation & Multiplayer

1. Install **ALAN_TEAM / SkinwalkersCompat** in Gale, r2modman, or Thunderstore Mod Manager (`BepInExPack` installs automatically). Disable legacy `Skinwalkers` or `OptimizedSkinwalkers` in the same profile.
2. Have the host and any crewmates who want synchronized voices install the mod with in-game voice enabled. Host changes made mid-lobby via **LethalConfig** (frequency, sync toggle, enemy toggles, or whitelist/blacklist) apply live and re-sync automatically.
3. Without LethalConfig, edit `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg` while the game is closed; existing preferences carry over on upgrade.

| Lobby Setup | Behavior |
| --- | --- |
| Host + Clients on `2.4.x` | Synchronized playback for nearby players, balanced crew sampling, host voice included reliably, voice-matched Masked, and live config re-sync |
| Mixed `2.4.x` + `2.3.x / 2.2.0` | Full backward compatibility: `2.3.x` stays on 48 kHz Opus and `2.2.0` stays on 12 kHz ADPCM with zero errors |
| Client-only (Vanilla Host) | Automatic local-only fallback with balanced speaker sampling, short-noise filtering, and Realistic Masked visuals; vanilla peers unaffected |
| `2.4.x` Host + Unmodded Clients | Modded peers hear synced voices; unmodded players join normally without errors or unnecessary sync packets |

<details>
<summary><strong>Key Settings & Custom Sounds</strong></summary>

Config path: `BepInEx/config/ALAN_TEAM.SkinwalkersCompat.cfg` (every option includes English and Chinese descriptions).

| Section | Key | Default | Description |
| --- | --- | --- | --- |
| Voice Settings | `Voice Line Frequency` | `1` | Mimic frequency multiplier (`2` = twice as often, `0.5` = half, `0` = off) |
| Voice Settings | `Sync Voice Playback` | `true` | **Host toggle**: broadcast synced monster voices to opted-in clients |
| Voice Settings | `Sync With Host` | `true` | **Client toggle**: set `false` to stay strictly local without affecting others |
| Voice Settings | `Balanced Speaker Sampling` | `true` | Group clips by speaker for even sampling and prioritize uploading the host's voice |
| Voice Settings | `Min Voice Clip Duration` | `0.65` | Minimum trimmed voice clip length (`0.35–2.5s`) to filter coughs, key taps, and mic clicks |
| Voice Settings | `Normalize Recorded Voices` | `true` | High-pass rumble removal, RMS loudness balancing, and soft-clip limiting (leaves `Custom_Sounds` untouched) |
| Masked Mimicry | `Enable Realistic Masked` | `false` | Local master switch for Realistic Masked name and appearance |
| Masked Mimicry | `Name Simulation - 名字模拟` | `true` | Show the mimicked crewmate's name (24 m + line of sight) |
| Masked Mimicry | `Appearance Simulation - 外观模拟` | `true` | Copy suit & cosmetics, hide masks/eye glow, and lower the reaching chase pose |
| Masked Mimicry | `Match Mimicked Player Voice` | `true` | Prefer voice clips from the exact crewmate a Masked enemy mimics (falls back to crew pool) |
| Masked Mimicry | `Masked Voice Head Scale` | `true` | Optional Talking Heads head scaling during mimicked Masked speech (inactive if absent) |
| Masked Spawn Rate | `Enable Custom Masked Spawn Rate` | `false` | **Host-only toggle (default off)**: customize natural Masked spawn chance (%) per moon without breaking vanilla clients |
| Masked Spawn Rate | `Default Masked Spawn Chance` / Vanilla Moons | `-1` | `-1` keeps vanilla, `0` disables natural Masked, `1–100` sets spawn chance % across all 11 playable vanilla moons |
| Masked Spawn Rate | `Modded Moons Spawn Chance` | empty | Optional per-moon overrides for modded moons (e.g. `Aquatis:20, modded:10`), safely skips Company moon |
| Monster Voices | 32 Vanilla Toggles / Whitelist & Blacklist | — | Toggle any of the 32 V81 vanilla creatures or filter modded enemies by name |
| Extra Settings | `Add custom sounds` / `Custom sounds frequency` | `false` / `50` | Load local custom `.wav` clips from `<GameDir>/Custom_Sounds` and adjust mix ratio |
| Extra Settings | `Keep Files Between Sessions` | `false` | Keep off for zero-disk in-memory capture; enable to fall back to persistent disk `.wav` recordings |
| Extra Settings | `Verbose Voice Logging` | `false` | Keep detailed voice logs off during normal play to avoid disk I/O |

</details>

### Highlights & Mod Compatibility

| Area | Details |
| --- | --- |
| Balanced Crew Voices & Voice-Matched Masked | Samples every teammate evenly without immediate repeats, prioritizes uploading the host's voice, and matches Masked enemies to the exact crewmate they mimic (standalone or alongside `RealisticMasked`) |
| Crisp Audio, Low Bandwidth & Zero Temp Disk Churn | Captures decoded voices in memory with zero temporary `.wav` writes, compresses synced clips with built-in 48 kHz Opus (5–11× smaller), scales range per enemy, filters mic clicks/coughs, and balances volume |
| Multiplayer Stability & Anti-Earrape Protection | Built-in rate limiting and malformed-packet filtering on both host and client prevent lag spikes, audio memory exhaustion, and spoofed voice-pool flooding while taming excessively loud/clipped uploads |
| Optional Per-Moon Masked Spawn Rate | Off by default under `[Masked Spawn Rate]`; hosts can enable per-moon natural Masked spawn percentages (`0–100%`, `-1` for vanilla) for all 11 playable vanilla moons and modded moons while preserving indoor power balance and full vanilla-client compatibility |
| Modpack-Friendly Compatibility | Covers all 32 V81 vanilla creatures plus modded enemy filters; soft-registers with `BMX.LobbyCompatibility` as `ClientOptional / None`; compatible with `LethalPerformance`, `OpusDotNet`, `Mirage`, `RealisticMasked`, `HostRandomSize`, `Talking Heads`, `MoreCompany`, `More_Suits`, `BetterVoice`, `StayLobby`, and `LethalChinese` |

### Voice & Privacy Notice

Get everyone's consent before enabling this mod. **No AI voice cloning or external servers are used**—synced clips are relayed solely through Lethal Company's lobby Netcode and cleared on disconnect or exit.

- Disable `Sync With Host` (client) or `Sync Voice Playback` (host) to stop network sync; local mimicry may still record teammates (including unmodded players). To stop all local capture, everyone should disable the mod and restart.
- If `Keep Files Between Sessions` is enabled, diagnostic `.wav` files are saved in `Dissonance_Diagnostics` (and crashes or file locks may also leave temporary files); check that folder after quitting.
- Keep `LICENSE`, `NOTICE.md`, this README, and the versioned source link when repackaging.

<details>
<summary><strong>FAQ</strong></summary>

- **Will this fill my disk or degrade FPS over long sessions?** No. In-memory capture avoids temp `.wav` writes, the pool caps at 200 clips and clears on disconnect/menu return, and verbose voice logging is off by default.
- **Does it conflict with `Mirage` or `OpusDotNet`?** No. Standard `opus.dll` exports work automatically alongside `OpusDotNet`, and Masked visuals/nameplates automatically yield when `Mirage` has its own enabled.
- **Are my existing settings preserved on upgrade?** Yes. Legacy settings migrate automatically and save cleanly alongside `LethalPerformance` and `LethalConfig`.

</details>

---

## 灵感来源与致谢 / Inspiration & Credits

[GitHub](https://github.com/AlanCratys/SkinwalkersCompat) · [Issues](https://github.com/AlanCratys/SkinwalkersCompat/issues) · [Changelog](https://github.com/AlanCratys/SkinwalkersCompat/blob/main/CHANGELOG.md) · [AGPL-3.0 License](https://github.com/AlanCratys/SkinwalkersCompat/blob/main/LICENSE)

- 感谢 **RugbugRedfern** 创作原版 [Skinwalkers](https://thunderstore.io/c/lethal-company/p/RugbugRedfern/Skinwalkers/) / Original **Skinwalkers** by **RugbugRedfern**.
- 感谢 **LynxDev** 维护上游分支 [OptimizedSkinwalkers](https://thunderstore.io/c/lethal-company/p/LynxDev/OptimizedSkinwalkers/)（[GitHub](https://github.com/lynxcool/OptimizedSkinwalkers)） / **OptimizedSkinwalkers** fork by **LynxDev**.
- **SkinwalkersCompat** 由 **AlanCratys（ALAN_TEAM）** 面向 Lethal Company V81 持续维护，遵循 **GNU AGPL-3.0** 协议（见 `LICENSE` 与 `NOTICE.md`）。
- **AI 辅助开发声明 / AI Disclosure**：`ALAN_TEAM` 使用 AI 辅助编写代码、文档、测试并绘制 `V81.00` 系列图标，已按社区规范标注 `AI Generated` 标签。

[完整对应源码与构建说明 · Corresponding source and build files · v2.4.2](https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.2)
