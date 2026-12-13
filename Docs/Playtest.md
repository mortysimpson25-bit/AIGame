# 曙光撤离：潮汐线 · 原生候选版

**仅限内部评测。** 这是原 Unity 游戏的更新，入口仍为 `Assets/Scenes/edited.unity`。未添加第二款游戏。源代码通过离线检查，不等于 Unity 已导出、模拟器可启动、已分发或已获人工验收。是否通过由独立评测者根据原生运行证据决定，分数必须 **严格大于 9/10**。

## 试玩路线

- 首页「前往战场」→ 选择强攻、护送或勘探 →「开始撤离」。在屏幕中间左右滑动；使用键盘时可用 A/D 或方向键、Q/E 支援、P 或 Esc 暂停。
- 左右门取人数较多的一侧。箱子要让队长在对应半边通过，队尾不能代领。尸群战中脉冲可削弱整波敌人，寒潮可追加两轮齐射。首领战只能依赖此前的选择。
- 过关、全程最优选门、收齐补给各得一星。结算确认才推进关卡，失败可直接重试。首页「地图」可重玩已开启的关卡，百关后保留最高进度、星级及营地。玩家原有主进度和营地键不变。
- 6 种补给：火力升级、护盾、援军、两波增幅、首领增幅、额外补给。视觉装备随战区升级，战斗使用逻辑人数，画面最多 24 名队员、每轮最多 12 条示踪，非战斗时不空射。
- 三段原创循环音乐在营地、行进、首领战切换。首页与暂停菜单都能分别设置音乐、音效和减弱动效。界面使用 Noto Sans SC 的定制子集；许可随包附带于 Assets/StreamingAssets。

### 节奏基线

| 关卡 | 目标时长 | 重点 |
|---|---|---|
| 1–2 | 33 秒 | 第一关直接提示最佳方向，熟悉增员与补给 |
| 3–10 | 41–43 秒 | 比较加法与倍增，学习两种支援 |
| 11–25 | 43–50 秒 | 引入重型单位、损耗门和缓冲关 |
| 26–50 | 49–58 秒 | 连续压力与配置取舍 |
| 51–75 | 56–63 秒 | 提高波次密度与基础移动速度 |
| 76–100 | 62–68 秒 | 末段考验，章末强化首领 |

目标时长按路长、速度和完整首领战折算。早败、提前击破及暂停会改变实际时间。从第 15 关起，每章第 5 关缩短路线。通关组合数是穷举左右选门的结果，**不是玩家通关率**。

## 一、离线预检

在仓库根目录运行。使用 .NET SDK 8、Python 3.10+、NumPy、fonttools、FFmpeg。第三条另需项目对应的 Unity 6000.0.60f1 引擎引用和同版 UGUI 源代码。实际构建还需要匹配的授权编辑器、平台模块和工具链。

```sh
dotnet run --project Tools/Playtest
python3 Tools/Playtest/check_media.py
python3 Tools/Playtest/compile_refs.py /path/to/Unity/Editor/Data
```

macOS 的最后一项传入 Unity.app/Contents。引用编译使用 Roslyn，覆盖官方 UGUI、运行时代码、两种原生验证宏和 Linux Editor 脚本。它不启动 Unity，不编译 iOS 平台专用 Xcode 插件，不替代资源导入、IL2CPP 编译、安装或运行。

预期核心统计：

```text
FRAMING PASS: 9 safe-area layouts x 2 motion modes; minimum padded boss/HUD gap 3.04% of display height.
REPLAY PASS: 45120 per-strike checks; 500 timed steering routes; 7 screen widths; loadouts, clocks and economy.
RECOVERY PASS: 1440 default wins; 3064 default with supplies; stages 76-100 >=10 neutral paths and >=4 recoverable gate positions.
DAWN PASS: 100 stages; 11280 routes; 1321 baseline; 3832 assisted; 6 caches.
MEDIA PASS: shared icon, UI glyphs, Unity GUIDs, 3 stereo themes, 12 cues
```

基础线路使用无战斗增益的勘探、无营地火力、无补给；辅助线路使用护送、满营地火力并领取全部补给。另有两组使用默认强攻（对尸群 +12%）、无营地火力，分别不取补给和收齐补给。四组都不依赖主动技能。逐发复算与整波算法使用不同的损耗计算方法。计时换道以 10、15、30、60、120 Hz 验证移动公式，不是原生帧率测试。

### 首领取景复查

进入撤离点前最后 6.5 米，镜头平滑转向首领；减弱动效开启时全程使用固定广角。进入终点后移除队伍上方数字、沿途提示和重复世界血条，人数和首领血量都保留在顶部。战斗的生成位置、体型和时序不变。

离线投影检查覆盖 9 组屏幕及安全区，分别测试普通与减弱动效。按模型标称高度额外预留 0.33 米动画余量与 1.3 米跟随滞后，9 组最小推算间距为屏高 3.04%，不是截图测量。原生验证的 best 和 late 路线分别使用普通镜头和减弱动效，并用实际相机投影首领参考点与界面下缘比较；结果写入各自 proof.txt 的 padded_boss_hud_gap。评测者需另看两张 boss.png，核对实际动画轮廓和文字遮挡。

### 容错门槛

除穷举固定左右路径外，验证器在每道门分别强制一次严格较差的选择，此后所选路线按当前人数重新求优。人数相同的平局不算犯错。下表是每个区间内最差关卡仍可恢复的**不同失误位置数**和不同通关路径数，不代表任意错误都可恢复。

| 关卡 | 中性无补给最少通关路径 | 中性无补给可恢复位置 | 默认无补给可恢复位置 | 默认全收集可恢复位置 |
|---|---:|---:|---:|---:|
| 1–25 | 4 | 2 | 2 | 2 |
| 26–50 | 4 | 3 | 3 | 4 |
| 51–75 | 5 | 3 | 3 | 5 |
| 76–100 | 10 | 4 | 4 | 5 |

末段非缓冲关的默认无补给通关组合占比上限为 25%，避免放平难度曲线。第 50、60、68、96、100 关原中性配置均只有 1 条通关路线，现分别为 5、9、5、14、12 条。第 100 关在中性无补给下有 4 个可恢复的失误位置，默认强攻全收集时为 7 个。全段不使用逐关白名单。

音频源程序为 Tools/Playtest/render_score.py（额外依赖 SciPy），不使用外部采样。重建字形时可将来自 [Google Fonts 官方仓库](https://github.com/google/fonts/tree/main/ofl/notosanssc) 的 NotoSansSC 可变字体传给 check_media.py --subset；脚本只接受已固定 SHA-256 的输入。以上素材已在仓库中，常规构建不必重生成。

## 二、原生构建与云模拟器

请在**独立、干净的工作副本**中操作，保留已有构建产物。构建脚本拒绝覆盖同名产物。打开项目并完成资源导入后，可先执行 Unity 菜单 ZombieRoad → QA → Preflight。只使用以下 QA 入口；不使用原发行脚本，不上传到第三方，不改正式签名。两个调试包统一采用隔离应用 ID `com.afterlight.shoreline.qa`，验证宏不会放入普通构建。

### iOS Simulator

须是可用的云 Mac、Unity 6000.0.60f1 + iOS Build Support、兼容的 Xcode 和已启动的 iPhone 模拟器。选用 Simulator SDK 而非真机 SDK。请用环境变量 UNITY 指向该编辑器可执行文件，UDID 指向明确选中的模拟器。

```sh
mkdir -p Builds/Playtest
"$UNITY" -batchmode -quit -projectPath "$PWD" -buildTarget iOS   -executeMethod ZombieRoad.PlaytestBuild.IOSSimulator -logFile "$PWD/Builds/Playtest/ios-export.log"
xcodebuild -project Builds/Playtest/iOS/Unity-iPhone.xcodeproj   -scheme Unity-iPhone -configuration Debug -sdk iphonesimulator   -destination 'generic/platform=iOS Simulator'   -derivedDataPath "$PWD/Builds/Playtest/Derived" CODE_SIGNING_ALLOWED=NO build
xcrun simctl list devices booted
find Builds/Playtest/Derived/Build/Products/Debug-iphonesimulator -maxdepth 1 -name '*.app'
python3 Tools/Playtest/verify_native.py ios "$UDID" "$APP" Builds/Proof-iOS-01
```

将 APP 设为上一步列出的专用模拟器 .app 目录，不是 IPA。参考 [Unity Simulator SDK](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/iOSSdkVersion.SimulatorSDK.html)。

### Android Emulator

须有授权 Unity 6000.0.60f1 + Android Build Support、SDK/NDK/OpenJDK、adb、apkanalyzer 或 aapt，以及已启动且支持 GLES 3 的 x86_64 Android 虚拟设备。请显式设置 UNITY 和 SERIAL。生产设备、无关包名和非 x86_64 AVD 会被拒绝。

```sh
mkdir -p Builds/Playtest
"$UNITY" -batchmode -quit -projectPath "$PWD" -buildTarget Android   -executeMethod ZombieRoad.PlaytestBuild.AndroidEmulator -logFile "$PWD/Builds/Playtest/android-export.log"
adb devices
python3 Tools/Playtest/verify_native.py android "$SERIAL" Builds/Playtest/Dawn-x86_64.apk Builds/Proof-Android-01
```

参考 [Unity x86_64 目标](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AndroidArchitecture.X86_64.html) 和 [Android 模拟器](https://developer.android.com/studio/run/emulator-commandline)。无 KVM 时可尝试软件仿真，但运行速度和图形能力可能不足，不得把软件仿真帧率当作真机性能。Android 与 iOS 的证据分开记载。

### 证据与验收

采集脚本只操作指定的已启动模拟器，并安装上述 QA 包。依次回放失败重试、第一关三星与支援、杀进程重开恢复、末关后保留进度四条路线。回放经 uGUI 射线命中检测、按钮和拖动事件；**不等同于人手触摸**。每次启动写入独立 run id、版本、平台、屏幕与安全区、实际耗时、截图及统计。共预期 30 张 PNG：8 + 11 + 1 + 10。帧时间包含截图开销，不用于最终性能评分。超时、错误、证据缺失或使用旧目录都会使脚本失败。正常运行时不传任何自动化参数，供独立评测者手动游玩。

## 三、严格验收表

冻结五项，各 2 分；每项四个子项，每个子项最多 0.5 分。未验证不记分；任一崩溃、卡死、存档损坏或无原生模拟器证据均不能通过。**只接受总分严格大于 9.0，且无阻断项**。测试脚本不自动给分。

1. **操作与手感**：单指连续换道；横跨两侧无漂移；暂停、切后台和恢复；不同屏宽与低帧输入。
2. **数值与流程**：首关强弱分支；百关无必败局；全部配置、补给和支援有效；失败、重试、选关与结局。
3. **视觉与动画**：图标和首页识别；安全区及字体；门、箱、首领清楚可读；帧间动作、过渡与反馈。
4. **声音与可用性**：主题切换和循环；反馈可辨且不刺耳；独立静音与设置留存；减弱动效及非颜色提示。
5. **稳定性与发布**：干净安装及冷启动；进度迁移及重启；代表性真机帧时间、发热与内存；可重复安装的内部测试包和分发路径。

人工报告至少记录构建版本、平台、机型、评测者、各项分数及证据路径。首轮后修复问题并重跑受影响流程。未经授权不进行外部分发；合格前不提交最终远端版本。
