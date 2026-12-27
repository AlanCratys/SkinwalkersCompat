## 2.4.2 · 2026-12-27

ALAN_TEAM added optional host-only per-moon Masked spawn rate controls (default off, vanilla-client safe), streamlined the configuration file by retiring redundant low-level knobs with automatic orphan cleanup, and hardened multiplayer voice and config synchronization against flooding, malformed payloads, spoofed voice attribution, and excessively loud/corrupted clip uploads while preserving full backward compatibility with 2.4.1, 2.3.x, 2.2.0, and unmodded players. Modified under AGPL-3.0. Original authors retain their rights. The matching source and build instructions are freely available at the link below.
本次更新新增默认关闭的房主端各星球假人生成概率配置（完全兼容纯原版队友），精简配置文件并自动清理冗余底层项，同时为联机语音与配置同步加入防洪、异常包拦截、防炸麦清洗与拟声池公平性保护，保持与 2.4.1 / 2.3.x / 2.2.0 及纯原版队友完全向下兼容，保留原作署名和许可。下方提供本版免费源码和构建说明。

## 2.4.1 · 2026-12-26

ALAN_TEAM introduced per-speaker balanced voice pooling, host-voice upload prioritization with per-client rate limiting, Masked voice-identity matching, configurable short-noise filtering, dynamic audio broadcast range, live host config re-sync, zero-hard-dependency `BMX.LobbyCompatibility` soft registration (`ClientOptional / VersionStrictness.None`), reusable native Opus handles with standard libopus fallback for `OpusDotNet` coexistence, `qwbarch.Mirage` visual/nameplate soft-yielding, LethalPerformance-safe config migration, O(1) mod reflection probes, default-off verbose voice logging, an offline regression test suite, and the `V81.00` series icon while preserving backward compatibility with v2.3.x, v2.2.0, and unmodded players. Modified under AGPL-3.0. Original authors retain their rights. The matching source and build instructions are freely available at the link below.
本次更新新增按说话人分桶均衡抽样、客机优先上传房主语音与分客户端限流、假人声皮一致、极短杂音过滤、动态广播半径、房主局内热改配置同步、`BMX.LobbyCompatibility` 零硬依赖软注册（`ClientOptional / None`）、原生 Opus 句柄复用与标准 libopus 回退（兼容 `OpusDotNet` 整合包）、`qwbarch.Mirage` 视觉与名牌软礼让、修复与 LethalPerformance 同装时的配置文件保存冲突、O(1) 兼容探测、默认关闭的高频语音详细日志、离线单测及 `V81.00` 系列图标，保持与旧版及纯原版队友向下兼容，并保留原作署名和许可。下方提供本版免费源码和构建说明。

## 2.3.4 · 2026-12-20

ALAN_TEAM updated local Masked name selection, suit and cosmetic handling, mask rendering and animation for V81. Modified under AGPL-3.0. Original authors retain their rights. The matching source and build instructions are freely available at the link below.
本次修改仅影响拟真假人的本机呈现，保留原作署名和许可。下方提供本版免费源码和构建说明。

SkinwalkersCompat is an AGPL-3.0 fork of OptimizedSkinwalkers by LynxDev, derived from Skinwalkers by RugbugRedfern. See README.md and LICENSE. Build OptimizedSkinwalkers.csproj with the local game and BepInEx references specified in the project file.

ALAN_TEAM modified the upstream mod for V81, including voice capture, host/client clip synchronization, audio encoding, Masked presentation, and optional per-moon Masked spawn rate controls. On 2026-12-27 ALAN_TEAM updated the protocol security guards, streamlined configuration, optional per-moon Masked spawn rate, bundled source links, and voice privacy information. The modified program is distributed under GNU AGPL version 3 without warranty. See LICENSE for the full terms.

Copyright (c) 2026 ALAN_TEAM for the V81 changes. Original rights remain with the upstream authors.
请保留上游署名、AGPL-3.0 全文和本版源码链接。开局前请向所有参与者提供下方免费源码地址及 README 中的语音说明，包括没有安装模组的参与者。
Share the free source link below and the voice notice with all participants before play, including those who do not receive the package.

AI 辅助开发声明 / AI disclosure — ALAN_TEAM 使用 AI 辅助编写代码、文档和离线测试，并绘制 V81.00 系列图标。

Corresponding source for 2.4.2
https://github.com/AlanCratys/SkinwalkersCompat/tree/v2.4.2
