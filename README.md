# 附魔台

适用于《杀戮尖塔2》的Minecraft风格附魔系统。

作者　然而问

## 功能特性

- 书本遗物作为书架
- 营火处附魔
- 先古之民处附魔
- 与原版附魔系统的集成
- 自定义附魔界面
- 基于配置的附魔生成
- 支持第三方角色和卡牌，按附魔自身的适用条件筛选目标
- 安装 MultiEnchantmentMod 等支持多重附魔的模组后，可为已有附魔的卡牌追加合法的原版或第三方附魔。附魔台自身不会增加卡牌的附魔槽位
- 可按全局、来源模组和单个附魔调整第三方候选
- 改进单人存档恢复、多人候选同步和中英文设置说明

第三方兼容功能目前仍处于测试阶段，可能与部分模组存在兼容性问题。如果遇到异常，请尝试关闭第三方附魔功能，并前往附魔台的创意工坊页面反馈。更改将在新开局时生效，多人游戏以房主的设置为准。

## 安装

适用于 Stable v0.111.1 和 Beta v0.115.0。先安装 BaseLib 3.4.9 或更高版本，再从下方版本页面下载安装 ZIP。退出游戏，将解压后的 `MCEnchantingTable` 文件夹放入游戏的 `mods` 目录。升级时先将旧文件夹移出该目录。已订阅[创意工坊版本](https://steamcommunity.com/sharedfiles/filedetails/?id=3789781705)的玩家请避免重复安装。

## 版本

[v0.1.8](https://github.com/Rewwwww/MCEnchantingTable/releases/tag/v0.1.8)

### 更新日志

- 修复 v0.1.7 中已有附魔的卡牌无法继续附魔的问题，恢复与 MultiEnchantmentMod 的兼容。安装支持多重附魔的模组后，可以为符合条件的卡牌追加原版或第三方附魔。附魔台自身不会增加卡牌的附魔槽位。
- 按原生规则检查附魔上限、冲突和同名叠加。改进多重附魔的结果校验、存档恢复和多人同步，支持一次附魔生成多个独立实例。
- 修复部分第三方附魔的参数识别问题，包括 YuWanCard 在 Beta 上的节肢杀手。
- 修复部分环境下使用 BaseLib 3.4.10 时多人大厅握手超时的问题。

## 开发环境

使用以下工具构建：

- Godot 4.5.1 Mono
- .NET 9
- BaseLib
- ChatGPT
- Codex



# Enchantment Table

Minecraft-style enchanting system for Slay the Spire 2.

Author · 然而问

## Features

- Strange Book relic as bookshelf
- Campfire enchanting
- Ancient enchanting
- Vanilla enchantment integration
- Custom enchantment UI
- Config based enchantment generation
- Support for modded characters and cards, with target eligibility checked by each enchantment
- With a mod such as MultiEnchantmentMod installed, eligible cards can receive additional vanilla or third-party enchantments. Enchantment Table adds no card enchantment slots of its own
- Third-party settings for all sources, individual mods and individual enchantments
- Improved single-player save restoration, multiplayer offer synchronization and bilingual settings

Third-party enchantment support is in testing. If you encounter a problem, try disabling third-party enchantments and report it on the Workshop page. Changes apply to new runs. The host controls multiplayer settings.

## Installation

Supports Stable v0.111.1 and Beta v0.115.0. Install BaseLib 3.4.9 or later and download the mod ZIP from the release below. Close the game and extract the `MCEnchantingTable` folder into the game's `mods` directory. Move any previous copy out first. Avoid installing a second copy alongside a Workshop subscription.

## Version

[v0.1.8](https://github.com/Rewwwww/MCEnchantingTable/releases/tag/v0.1.8)

### Changelog

- Fixes the v0.1.7 regression that prevented enchanting an already enchanted card and restores compatibility with MultiEnchantmentMod. With a multi-enchantment mod installed, eligible cards can receive additional vanilla or third-party enchantments. Enchantment Table adds no card enchantment slots of its own.
- Respects the installed mod’s limits, conflicts and stacking rules. Improves application checks, save restoration and multiplayer synchronization, including applications that create multiple instances.
- Fixes parameter detection for some third-party enchantments, including YuWanCard’s Arthropod Killer on Beta.
- Fixes a multiplayer lobby handshake timeout in some setups using BaseLib 3.4.10.

## Development

Built with:

- Godot 4.5.1 Mono
- .NET 9
- BaseLib
- ChatGPT
- Codex
