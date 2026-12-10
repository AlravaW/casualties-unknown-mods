# 未知伤亡 · 通用拉栓（Casualties Marksman Keys）

一个**纯按键**小插件：让非射手角色也能使用游戏原生的「拉栓 / 退弹」快捷键。

- **不含任何作弊功能**，不改数值、不改伤害、不改物品
- **纯客户端**：装在谁的机器上就只影响谁，**不需要房主安装**
- **常驻生效**，没有开关，装了就一直是这个效果

## 为什么会有这个

游戏原版里，「拉栓（默认 E）/ 退弹（默认 G）」这两个按键被写死为只有**射手**角色（黑皮那位）能用：

```csharp
if (body.charType == 1) { ... GunRack() ... GunEjectMag() ... }
```

本插件在本地补上同样的调用，所以其他角色也能拉栓。因为用的是游戏自己的 `PlayerCamera.GunRack()` / `GunEjectMag()`，行为和射手完全一致。

## 安装

需要 **BepInEx 5.4.x（x64）** 已装好。

把压缩包里的 `BepInEx` 文件夹合并到游戏根目录：

```
...\steamapps\common\Casualties Unknown\BepInEx\plugins\CasualtiesMarksmanKeys\CasualtiesMarksmanKeys.dll
```

## 行为细节

| 情况 | 表现 |
|---|---|
| 你选的是射手（charType 1） | **自动禁用**，交给游戏原生处理，不会触发两次 |
| 你在聊天框 / 搜索框里打字按 E | 不响应 |
| 同时装了作弊菜单且开着它的「枪械快捷键」 | 自动让路给作弊菜单，避免同一次按键触发两遍（拉栓是切换，触发两次等于没拉） |
| 没拿枪 | 无效果 |

按键跟随游戏设置里的 `marksmanrack` / `marksmanunload` 绑定，改键后 2 秒内自动同步。

## 配置

`BepInEx\config\cu.marksmankeys.cfg`

```ini
[General]
EnableRack = true     # 允许非射手拉栓
EnableUnload = true   # 允许非射手退弹（不想要可以改 false）
ShowAmmo = true       # 非射手也显示枪械 HUD 的弹药数/按键提示
```

## 卸载

删掉 `BepInEx\plugins\CasualtiesMarksmanKeys` 文件夹即可。

## 版本

- **1.0.0** 初版
- **1.1.0** 非射手角色也能看到枪械 HUD 的弹药数与按键提示（`ShowAmmo` 可关）
