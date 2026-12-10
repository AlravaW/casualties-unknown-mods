# Casualties: Unknown 模组源码

《Casualties: Unknown》的几个 BepInEx 插件源码，自用分享。

> 本模组代码由 AI 生成。

| 目录 | 模组 | 说明 |
|---|---|---|
| `cheat-menu` | 未知伤亡作弊菜单 | F8 中文作弊面板：生成物品、状态/技能、肢体控制、传送、透视预警、地图编辑、过层、液体配方等 |
| `cracked-chip` | 未知伤亡自制破解芯片 | 无芯片模式下也能看到芯片信息，不影响结局判定 （破坏平衡，谨慎使用）|
| `marksman-keys` | 未知伤亡通用拉栓 | 非射手角色也能用拉栓键 / 看到剩余弹药 （和作弊菜单中的、角色自带的可拉栓不冲突）|
| `dimensional-storage` | 未知伤亡 · 次元仓库 | F10 打开无限容量容器，不占负重，独立存盘 |（没测试过几次，出bug记得告诉我）

## 编译

需要：

- .NET SDK（能 `dotnet build`）
- 游戏本体：`Casualties: Unknown`（Unity 2022.3 Mono x64）
- BepInEx 5.4.23.6 x64（仅运行需要，编译只引用它的 `BepInEx.dll` / `0Harmony.dll`）

每个目录下：

```powershell
cd cheat-menu\src
dotnet build -c Release
```

`csproj` 里的游戏路径默认是：

```
D:\SteamLibrary\steamapps\common\Casualties Unknown
```

如果你装在别处，两种改法：

1. 直接改 `csproj` 里的 `<GameDir>` 默认值
2. 命令行覆盖：`dotnet build -c Release -p:GameDir="E:\Your\Path\Casualties Unknown"`

编译产物会自动复制到 `<游戏目录>\BepInEx\plugins\<模组名>\`。

## 说明

- 仓库里**不含**游戏本体文件、反编译的游戏代码、BepInEx 二进制。编译时需要你自己准备上面这些。
- 插件只通过反射调用联机模组（Together / CasualtiesMP）的接口，**不硬依赖**它；没装联机模组也能正常单机使用。
- 发布用的整合包见 Releases。

## 许可

MIT License，见 [LICENSE](LICENSE)。
