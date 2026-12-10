# 未知伤亡 · 自制破解芯片（Cracked Chip）

给**无芯片（Unchipped）开局**用的小模组：让医疗面板和状态提示按「有芯片」的方式显示，但**不影响无芯片的反抗结局判定**。

## 它做什么

无芯片开局时，游戏会隐藏一部分医疗信息、深度计和芯片专属状态。装上本模组后：

- 医疗面板里被隐藏的元素重新显示（`WoundView.disableWhenUnchipped` 那一组）
- 深度计恢复显示
- 芯片专属状态提示（心跳过速/过缓等）照常出现
- **取消视野遮罩**：无芯片时方块外的黑影/视野限制被清掉，可以像有芯片一样看穿地形（配置 `SeeThroughWalls`）
- **补齐其余芯片表现**（配置 `FullChipExperience`）：枪械 HUD 的膛内余弹图标、脱臼小游戏的进度读数、辐射心跳音效

## 它不改什么

- **不改变局内真实的无芯片状态**：只在 UI 刷新的那一瞬间临时切换，函数返回后立刻还原
- 结局判定（EndLabScript）看到的一直是「无芯片」，所以反抗结局不受影响
- 不做任何数值修改、不刷物品、不是作弊工具

## 原理

```
PlayerCamera.SetUnchippedUI       → postfix：把被隐藏的 UI 重新打开
MoodleManager.UpdateMoodles       → prefix：临时把 world.unchippedMode 置 false
                                     postfix：立刻还原
WorldGeneration.lineOfSightEnabled → prefix：无芯片时返回 false（不生成视野遮罩）
CrackedChipBehaviour.Update       → 每秒清一次 VisionMask 网格，避免残留黑影
```

带看门狗：如果补丁中途出现异常没还原，0.5 秒后强制恢复成「无芯片」，避免把无芯片局变成有芯片局。

## 安装

需要 **BepInEx 5.4.x（x64）**。

```
...\Casualties Unknown\BepInEx\plugins\CasualtiesCrackedChip\CasualtiesCrackedChip.dll
```

## 配置

`BepInEx\config\cu.crackedchip.cfg`

```ini
[General]
ShowChipUi = true        # 显示被隐藏的医疗面板内容
ShowChipMoodles = true   # 显示芯片专属状态提示
SeeThroughWalls = true   # 取消无芯片的视野遮罩（看穿方块）
FullChipExperience = true  # 补齐枪膛图标/脱臼读数/辐射心跳等其余芯片表现
```

## 限制

- 只在 `unchippedMode` 为真时生效；正常带芯片开局不受影响
- 如果游戏后续版本改了 `disableWhenUnchipped` 的组成，可能需要更新列表来源
- 与作弊菜单、通用拉栓互不冲突，可同时安装

## 版本

- **1.0.0** 初版
- **1.1.0** 新增「取消视野遮罩」（看穿方块黑影），可单独关闭
- **1.2.0** 补齐其余芯片表现：枪膛余弹图标、脱臼读数、辐射心跳音
