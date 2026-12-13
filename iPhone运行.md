# 曙光撤离 · iPhone 版

直接打开 [Unity-iPhone.xcodeproj](Builds/iPhone/Unity-iPhone.xcodeproj)，选择 `Unity-iPhone` scheme 和已连接的 iPhone，点击 Xcode 的运行按钮。工程支持 iOS 16 及以上的 iPhone。换一台 Mac 时，在 Xcode 的 Signing & Capabilities 中选择有权给目标设备签名的开发团队。

## 玩法

营地首页选择 **前往战场**，轻触开始。每关从一名手枪士兵出发，小队自动前进和射击。左右滑动决定队长穿过哪一侧数字门。两道门之间可以瞄准标有 **GUN +1** 的箱子提升火力。同一关的门、敌群和箱子位置固定，重试时可以针对上次失误改选路线。

每道门之后会遇到一波尸群，小队在前进中自动集火。每波有六轮齐射，来不及击倒的普通敌人各消耗一名队员，重装敌人各消耗两名。火箭和冰冻用来守住途中兵力，冰冻给当前尸群额外两轮齐射。到达撤离线后，小队停下对付首领。十二轮齐射内击败首领即可撤离。弹药耗尽或途中全队阵亡会进入失败结算。胜利后轻触结算面板推进，完成第 100 关后可以重玩战役。

**基地经营** 可以从营地首页、战前准备或结算画面进入。领取库存后可扩建补给站或建造回收工坊。补给站升到二、三、四级分别增加一个百分点的基础齐射伤害，工坊再增加一个百分点，同时提高行动回收。基地最多支援 4%。旧存档的关卡、补给及建筑等级沿用。

## 关卡难度

每关固定三至六组门，根据该段最优可达兵力配置尸群，提前确定首领血量。带入较少队员时，首领仍使用本关的固定生命。武器箱对途中尸群每级增加相当于基础伤害的 12%，对首领每级增加 2%。首领战会锁定目标，用实际存活人数结算每轮射击。

| 关卡 | 门数 | 最优路线终点人数 | 首领压力 |
| --- | ---: | ---: | --- |
| 第 1 关 | 3 | 8 | 基础火力的约 82%，允许部分选门失误 |
| 第 2 关 | 3 | 12 | 基础火力的约 87%，部分路线还需留意途中减员 |
| 第 3 关 | 4 | 19 | 首领生命 21,000。19 人基础伤害 22,800；次优最多 16 人，满基地并击破两个箱子，总伤害 20,736 |
| 第 4 至 100 关 | 4 至 6 | 随关卡变化 | 以最优与次优路线火力的中点设定首领生命，基地和武器箱可给接近达标的队伍提供余量 |

构建时会枚举全部 100 关共 5,088 条选门路线，检查最优路线在基础装备、零基地支援条件下有足够的弹数清理每波尸群并打败首领，同时检查门间留有转向时间。首领阈值、基地加成和关卡门表均为本项目设计。设计参考了《Last Z》公开介绍中的移动射击、对抗尸群与营地发展。[Last Z 官方商店介绍](https://apps.apple.com/us/app/last-z-survival-shooter/id6503272652)

## 从 Unity 源码重新导出

本机使用 Unity 6000.0.60f1、iOS Build Support 和 Xcode 27.1。用 Unity 打开本目录并切换到 iOS 平台，选择菜单 **ZombieRoad → Export Dawn Extraction for iPhone**。导出路径为 `Builds/iPhone`。本次适配修复了上游路面材质丢失的纹理引用，使用仓库内的 `Assets/Scenes/background_mega.png`。重新导出会更新该目录中的 Xcode 工程，请在 `Assets` 或 `ProjectSettings` 中维护持久修改。

本机也可以在本目录执行以下命令。

```sh
"$HOME/Applications/Unity/Hub/Editor/6000.0.60f1/Unity.app/Contents/MacOS/Unity" \
  -batchmode -nographics -quit -projectPath "$PWD" -buildTarget iOS \
  -executeMethod ZombieRoad.BuildScript.ExportIPhone -logFile /tmp/dawn-ios-export.log
```

战斗源自 [Zombie-Gun-Squad 的固定提交 0e99d4a](https://github.com/quanh1xycpn/Zombie-Gun-Squad/tree/0e99d4a27a496aaff1d6c65bfec86a7e37306373)。iOS 版使用原项目的编辑场景、模型、角色动画和战斗脚本，新增基地、中文界面、离线结算与 iPhone 窗口生命周期适配。上游许可证见 [LICENSE](LICENSE)，其仓库历史说明保留在 [README.md](README.md)。界面字体使用 Noto Sans SC 的子集，随应用附带字体许可证。

## 版本记录

之前基于上游随机生成器的版本曾在 iPhone 16 Pro Max 上复测胜负及基地经营。以下图片记录该旧版的界面与首门数值。[旧版真机画面](Docs/iPhone/首关复测.jpg)
