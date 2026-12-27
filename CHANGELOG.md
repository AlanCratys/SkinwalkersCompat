# 2.4.2 · 2026-12-27

## 中文

- **新增各星球假人生成概率配置（默认关闭）**：在 `[Masked Spawn Rate]` 中开启后，房主可分别调节全局默认、全部 11 颗可玩原版星球及任意模组星球的假人自然生成概率（`-1` 保持原版、`0` 禁用、`1~100` 为生成百分比），自动避开公司星、守恒室内刷怪算力与数量上限，且完全兼容纯原版队友。
- **精简配置文件**：移除多余的底层编码、缓存与缩放细节项（统一内置最优默认策略自动运行），精简全部选项说明并在升级时自动清理旧冗余配置、保留原有偏好。
- **联机防爆破与防卡顿保护**：为房主与客机的语音和配置同步加入流量限制与异常包拦截，防止恶意或损坏的数据包造成房主卡顿、日志刷屏或客机音频内存暴涨。
- **防炸麦与无效语音过滤**：自动拦截损坏、纯静音或过短的上传片段，并将异常高响度/破音的炸麦内容柔和压低至安全音量，不影响正常队友语音的清晰度。
- **保护全队拟声池公平性**：房主端会校验上传语音对应的真实房内队友，避免伪造身份刷爆拟声池或挤掉其他队友的声音。
- **完全向下兼容**：继续无缝兼容 `2.4.1`、`2.3.x`、`2.2.0` 与纯原版队友同房游玩，无需全员强制同步升级。

## English

- **Optional per-moon Masked spawn rate (default off)**: Hosts can enable `[Masked Spawn Rate]` to set a global default or per-moon natural Masked spawn chance (`-1` vanilla, `0` off, `1–100%`) across all 11 playable vanilla moons and custom modded moons, respecting indoor power/max-count limits, skipping the Company moon, and staying 100% vanilla-client safe.
- **Streamlined configuration**: Removed redundant low-level codec, caching, and tuning knobs (handled automatically with optimal built-in defaults), tightened option descriptions, and automatically pruned retired keys on upgrade while preserving existing preferences.
- **Multiplayer anti-flood & stability protection**: Added rate limits and malformed-packet protection on both host and client sync channels so abusive or corrupted traffic cannot freeze the lobby, spam logs, or exhaust audio memory.
- **Anti-earrape & bad-clip filtering**: Automatically drops corrupted, silent, or ultra-short uploaded clips and safely tames excessively loud or clipped audio while keeping normal crewmate speech crisp and untouched.
- **Fair voice pool protection**: Verifies uploaded voice attribution against real crewmates in the lobby so spoofed entries cannot flood the voice pool or crowd out teammates.
- **Full backward compatibility**: Remains 100% compatible with `2.4.1`, `2.3.x`, `2.2.0`, and unmodded players in the same lobby.

# 2.4.1 · 2026-12-26

## 中文

- **说话人均衡抽样（默认开启）**：按说话人均衡轮换抽样，避免话痨或开麦队友霸占拟声池与连续复读同一人；满 200 条上限时优先淘汰最话痨队友的旧片段，不再丢弃客机上传。
- **房主语音优先收录与假人声皮一致**：客机优先上传房主本人的语音，确保房主与安静队友的声音都能稳定出现；面具人（假人）开口时优先播当前伪装队友本人的录音，独立使用或搭配 `RealisticMasked` 均生效。
- **杂音过滤、动态广播距离与局内热改配置**：自动滤除咳嗽、敲键盘、开关麦等极短杂音（默认最短 `0.65s`，可调 `0.35~2.5s`）；按每只怪物实际声音范围收敛联机广播（观战者按所看队友位置判距）；房主局内修改频率、同步开关或怪物名单即时生效并同步给队友。
- **生态兼容与性能优化**：支持 `BMX.LobbyCompatibility` 大厅绿标兼容显示（`ClientOptional / None`）；修复与 `LethalPerformance` 同装导致配置文件不保存的问题；兼容 `OpusDotNet` 整合包与 `Mirage` 假人视觉礼让；大幅降低联机语音编码、假人名牌与高频日志开销，升级为 `V81.00` 系列图标。

## English

- **Per-speaker balanced voice sampling (default on)**: Samples every crewmate evenly without immediate back-to-back repeats and evicts the oldest clip from the most talkative player at capacity instead of dropping client uploads.
- **Host-voice priority & voice-matched Masked**: Clients prioritize uploading the host's own voice so every teammate is represented, and Masked enemies prefer clips from the exact crewmate they mimic (standalone or alongside `RealisticMasked`).
- **Short-noise filtering, dynamic broadcast range & live config updates**: Filters brief coughs and mic clicks (`0.65s` default, adjustable `0.35–2.5s`), scales broadcast range to each monster's audible radius (using the spectated teammate for dead players), and live-syncs mid-lobby host setting changes.
- **Ecosystem compatibility & performance**: Added `BMX.LobbyCompatibility` soft registration (`ClientOptional / None`), fixed `.cfg` saving alongside `LethalPerformance`, added seamless coexistence with `OpusDotNet` and `Mirage`, reduced audio/nameplate/logging overhead, and updated to the `V81.00` series icon.

# 2.3.4 · 2026-12-20

## 中文

- 拟真假人拆分为名字模拟与外观模拟，统一宇航服、饰品、面具与追逐抬手，支持局内即时切换。
- 修复卸下饰品后残留失效外观引用的问题，并保护假人头顶玩家名字免受自动汉化干扰。
- 从 `2.3.2` 升级自动沿用原有名字与饰品偏好，随包补充免费源码链接与语音隐私说明。

## English

- Split Realistic Masked into Name Simulation and Appearance Simulation (suit, cosmetics, hidden masks, and chase pose unified with live toggling).
- Fixed stale cosmetic references after removing accessories and protected Masked overhead player names from localization overrides.
- Preserved `2.3.2` preferences on upgrade and updated bundled AGPL source links and voice privacy notices.

# 2.3.2

## 中文

- 精简安装包体积，游戏功能和配置保持不变。

## English

- Smaller download size with zero gameplay or config changes.

# 2.3.1

## 中文

- 新增 **拟真假人总开关（默认关闭）** 与三项子功能：宇航服与 `MoreCompany` 饰品模仿、24 米视线遮挡头顶玩家名，以及 `BomBom-TalkingHeads` 说话头部平滑缩放联动（未安装时自动不生效）。

## English

- Added the local **Realistic Masked** master switch (default off) with suit/`MoreCompany` cosmetic mimicry, 24 m line-of-sight overhead player names, and optional `BomBom-TalkingHeads` speech head scaling.

# 2.3.0

## 中文

- 同步语音升级为 48 kHz 高清 Opus 压缩传输，音质更清晰、流量缩小 5～11 倍，并自动兼容 `v2.2.0` 队友。
- 新增内存直采队友语音（不再反复读写临时 `.wav`）、去喷麦与响度平衡、假人妆容/宇航服模仿、客机独立同步开关（`Sync With Host`）及全量中英双语配置说明。

## English

- Upgraded synced voices to crisp 48 kHz Opus compression (5–11× smaller network traffic) with automatic lossless fallback and `v2.2.0` compatibility.
- Added zero-disk in-memory voice capture, rumble removal and loudness balancing, Masked cosmetic/suit mimicry, client `Sync With Host` opt-out, and bilingual config descriptions.

<details>
<summary><strong>早期版本记录（2.2.0 – 2.1.0） / Earlier Releases</strong></summary>

### 中文

- **2.2.0**：新增房主-客机混合同步语音播报（支持纯本地回退与鬼女孩定向隔离）、客机录音上传，以及防止开麦队友把临时录音写爆硬盘的上限保护。
- **2.1.5**：修复扫描未写完录音时的报错刷屏与音频内存泄漏，新增静音过滤与全部 32 种 V81 原版怪物双语配置说明。
- **2.1.4**：优化资源清理与联机边界稳定性。
- **2.1.3 – 2.1.0**：面向 Lethal Company V81 从 `OptimizedSkinwalkers` 重制为 `ALAN_TEAM.SkinwalkersCompat`，支持原版队友安全同房、模组怪黑白名单及多项 V81 兼容性修复。

### English

- **2.2.0**: Added hybrid host-synced voice playback (with pure-client fallback and Ghost Girl isolation), client clip uploads, and open-mic temp recording size protection.
- **2.1.5**: Fixed locked-file warning spam and audio memory leaks; added silence filtering and bilingual descriptions for all 32 V81 vanilla creatures.
- **2.1.4**: Improved audio resource cleanup and multiplayer stability.
- **2.1.3 – 2.1.0**: Rebuilt from `OptimizedSkinwalkers` for Lethal Company V81 as `ALAN_TEAM.SkinwalkersCompat` with vanilla-safe syncing, modded enemy whitelist/blacklist filters, and V81 fixes.

</details>
