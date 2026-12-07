# 离线网页游戏与平台宿主的弹窗清单

五款游戏在 Android 和 iOS 共用离线网页。网页负责玩法设置和画布弹层。平台宿主负责读写、页面生命周期和错误恢复。同一故障可能先后到达两个层级，验收时应记录实际显示弹窗的一层。[共用规范](dialogs.md) · [网页样式](../ThirdParty/WebGameUI/dialogs.css) · [网页蒙层与动效](../ThirdParty/WebGameUI/dialogs.js)

## 网页层

| 游戏与入口 | 当前布局与返回目标 | 迁移判断 |
| --- | --- | --- |
| Q 版泡泡堂 · 设置 | 单张底部面板。声音、触感和手柄尺寸在本页调整，保存失败可就地重试。关闭回原菜单。 | 保持贴底，复验短横屏可以滚到最后一个手柄选项。[菜单与退出逻辑](../ThirdParty/BombItContent/adapter/host.js) |
| Q 版泡泡堂 · 玩法说明 | 独立阅读底部面板，同一正文区可滚到最后一个道具。关闭按钮和「知道了」留在面板内。 | 点蒙层回到原菜单或原本已暂停的对局。复验短横屏末段、竖屏左右边线与底部安全区。 |
| Q 版泡泡堂 · 继续闯关 | 菜单主动打开底部面板，依次显示关卡、玩家生命和累计分、恢复范围。外点回原菜单并保留同一存档。 | 只在主动点击「从本关开局继续」后恢复进度。复验两项操作同宽、贴底、双向动效和安全区。 |
| Q 版泡泡堂 · 返回大厅、切换模式并重开、存档失败 | 三种居中短确认。外点取消退出或切换。存档失败时留在游戏。 | 保留居中。仅点相应主按钮才执行动作。SWF 内的布雷、移动和对局 HUD 保留原布局。[网页回归](../scripts/bomb-it/check-feedback.cjs) |
| 只有一道门 · 设置 | 单张底部面板，声音和触感失败时在原行重试。外点返回关卡地图。 | 保持贴底，复验短横屏滚动及失焦后的恢复。[菜单逻辑](../ThirdParty/LevelDevil/adapter/menu.js) |
| 只有一道门 · 玩法说明 | 独立阅读底部面板，短横屏滚动到返回说明。点蒙层回到地图。 | 与泡泡堂复用贴底几何、蒙层、字号和双向动效。地图、角色及关卡内移动采用原作交互。[网页回归](../scripts/level-devil/check-menu-settings.cjs) |
| 赵云与阿斗 · 游戏设置、头像设置 | 两个独立入口，各自贴底。游戏设置使用网页控件，头像设置保留 Laya 的头像列表、滚动和解锁动作。外点关闭当前设置。 | 保持两种实现共用的面板几何、手势区和进出场时长。头像网格保留原作交互。[设置适配](../ThirdParty/ZhaoyunAdouContent/settings-ui.js) |
| 赵云与阿斗 · 存档管理 | 一张可滚动的底部面板，依次排列设置、段位、道具、武器、武将。选择器在当前面板展开。每个写入动作有自己的提交按钮。 | 保留单面板，复验每组入口、提交前关闭、写入失败和重试。[存档管理](../ThirdParty/ZhaoyunAdouContent/save-editor-ui.js) |
| 赵云与阿斗 · 暂停后继续、个人段位、战斗援将 | 后台恢复用底部面板，外点恢复进入后台前的状态。个人段位在底部展示，外点仅关闭，领奖需主动点击。战斗援将在独立底部面板内展开选择器、检查空位并发放。外点返回同一场战斗。成功提示为短暂文字。 | 三者都复用底部动画。返回前有援将面板时，关闭恢复面板后回到原援将选择，保持对局暂停。发放前后检查当前招募栏、角色资格和暂停恢复，空间不足时在原处说明。[生命周期](../ThirdParty/ZhaoyunAdouContent/host-bridge.js) · [段位与画布适配](../ThirdParty/ZhaoyunAdouContent/offline-adapter.js) · [战斗援将](../ThirdParty/ZhaoyunAdouContent/battle-aid-ui.js) |
| 割绳子 · 菜单、设置、重置 | 原作 Canvas 全屏场景。设置页可切换音效和音乐，重置单独确认，选 No 返回设置，返回菜单后存档仍保留。 | 保留原作场景。若以后接管设置，须先覆盖取消、长按确认与触摸命中，避免误清进度。[原作适配](../ThirdParty/CutTheRopeContent/README.md) · [桌面及手机视口回归](../scripts/cut-the-rope/verify-language.cjs) |

### 四川麻将原版画面

入桌定缺、牌背、语音、语言、玩法说明和结算均由包内 Mojiang 网页绘制。短横屏由宿主调整视口，保留原版交互。

| 窗口 | 表现与验收 |
| --- | --- |
| 原版定缺与结算 | 由原网页绘制。断网完成定缺、实际出牌并验证牌桌到结算。 |
| 原版玩法说明 | 由原网页绘制。打开说明并关闭，核对原牌桌仍可操作。 |
| 宿主返回确认 | 中央强提醒，确认会结束当前牌桌。继续游戏和点击蒙层均保留牌局，确认回到大厅后销毁网页视图。 |
| 宿主加载或渲染失败 | 复用宿主错误卡。收起蒙层不会误触重试或退出，保留重新打开和返回大厅入口。 |
| 大厅无法启动 | 公共底部面板，关闭后恢复大厅输入。 |

[四川麻将接入与验证](mojiang.md)

### 赵云与阿斗的原作画布

下表列出已接入原作场景登记且各有截图断言的 13 个弹层。网页组件呈现阅读、结果和操作，原作场景继续负责数据、购买、领奖与退出。牌库与图鉴保留可触摸的原作卡牌网格。验收分别打开真实 Laya 节点，外点后比较金币、道具、星数、领奖标志、设置及装备等进度。[原作适配与弹层登记](../ThirdParty/ZhaoyunAdouContent/offline-adapter.js) · [逐个画布断言](../scripts/zhaoyun-adou/test-save-editor.cjs)

| 内容 | 原作节点 | 处理与验收 |
| --- | --- | --- |
| 阅读 | NoticeDialog、WeaponIntroDialog、WeaponResetTipDialog | 底部面板分别展示玩法、武器介绍与属性、赛季重置规则。标题和首段同一左边线，蒙层返回打开前的页面。 |
| 查看和选择 | DeckDialog、RecycleWeaponDialog | 牌库与图鉴沿用同一张可滚动的底部面板，两个页签响应真实触摸。回收面板显示品级、数量和金币，外点不执行回收。 |
| 暂停与可选设置 | PauseDialog、SmoothModeTipDialog | 底部面板分别展示战利品、继续或投降，以及流畅模式建议。暂停外点走继续，建议外点保持原设置。 |
| 结果与奖励 | NewSeasonDialog、NewWeaponDialog、RankRewardDialog | 底部面板展示赛季段位及星数、武器名称及数量、昨日段位与金币。同级数据按标签和值两列展示。手动点操作按钮才能进入下一步或领取，外点关闭。 |
| 即时决策 | BossTipDialog、DeletePropsTipDialog、ReplacePropsTipDialog | Boss 出现在当前战场时保留应战提示；删除道具和满格替换保留当前选择的确认。外点结束战场提示或取消道具操作。 |

离线适配明确停用 GM、体力获取、授权、隐私、侧栏、桌面和分享弹层。这些入口与上表的可复现画布应分别统计。UnitInfoDialog 在场上定位单位属性卡，预制体关闭了弹窗居中；TipDialog 是短暂的游戏提示。[上游资源清单](../ThirdParty/ZhaoyunAdouContent/upstream-lock.json)

## 原生宿主

| 平台与游戏 | 故障与蒙层动作 | 迁移判断及边界 |
| --- | --- | --- |
| Android · Q 版泡泡堂、只有一道门 | 退出失败弹居中卡，外点取消退出并停留在 Activity。致命载入错误可收起，点错误摘要重新展开。 | 保留原生居中恢复入口。验收纸色背景、16 dp 圆角、40% 蒙层、48 dp 操作和取消后的 Activity 状态。[共用组件](../Assets/Plugins/Android/WebGameAlertDialog.java) · [Android 回归](../Tests/AndroidDialogs/Runner.java) |
| Android · 赵云与阿斗 | 使用自己的居中错误卡。根据错误可重试保存、重新载入或明确选择返回。收起后仍可打开详情，已开始结算的对局不得复活。 | 保留原生恢复路径。后续统一卡片样式时需保留这套状态机。[宿主](../ThirdParty/ZhaoyunAdouRuntime/src/com/xanaduyonder/zhaoyunadou/ZhaoyunAdouActivity.java) |
| Android · 割绳子 | 后台、普通写入或退出保存失败时共享居中卡保留当前 WebView，外点收起后可重新查看。后台的重试成功后恢复原局，退出的重试成功后返回大厅。 | 不可读取的原生存储类型、页面加载及渲染故障仍走致命错误路径。保护不可读旧存档，维持原作对不支持版本及无效 JSON 的处理。[宿主](../ThirdParty/CutTheRopeRuntime/src/com/xanaduyonder/cuttherope/CutTheRopeActivity.java) |
| iOS · 四款共用 | 居中 UIKit 错误卡负责载入与存档错误，可收起详情。页面已就绪时保留存档重试，未就绪时可重新载入。退出中的恢复操作依据当前页面状态决定。 | 维持原生居中布局，逐款覆盖载入和保存两条路径。背景点击不能隐式提交、重试或退出。[宿主](../Assets/Plugins/iOS/XanaduWebGames.mm) · [UIKit 八种状态](../Tests/IosDialogs/DialogChecks.mm) |

## 如何复核

- 网页执行 `python3 scripts/check-dialog-styles.py --only web --output artifacts/validation/web-dialog-inventory`，查阅该目录的 `index.html`、按游戏分组的 PNG 和断言日志。泡泡堂覆盖竖屏与多档短横屏，只有一道门覆盖短横屏滚动，赵云与阿斗分别覆盖 DOM 面板与 13 个原作窗口，割绳子覆盖桌面与手机视口。
- iOS 在指定模拟器运行 `python3 scripts/check-dialog-styles.py --only ios --simulator <UDID>`，四款各有载入、保存两张错误卡截图。Android 的四款错误卡入口及运行参数见 [Android 校验入口](../Tests/AndroidDialogs/run.py)。分别保留宿主截图和操作断言，网页视口截图无法验证系统手势区或原生读写错误。
- 修改可滚动阅读卡时，在手机竖屏和短横屏确认首段与末段可读、可以外点返回。在带奖励、重开、清档或退出的分支，对照取消前后的真实进度。记录本轮复核的平台、设备和未覆盖状态。

## 本轮实测 · 2026-12-02

网页验收在无界面 Chromium 158 完成，四款共 79 帧。Q 版泡泡堂 22 帧、只有一道门 9 帧、赵云与阿斗 42 帧、割绳子 6 帧。完整图库在 `artifacts/validation/reading-sheets-20261202/release-web/index.html`。赵云的 13 个原作窗口逐一外点，比较关闭前后的金币、道具、星数、领奖标志、设置和装备，并核对当前场景。10 个底部窗口复查竖屏和 568 × 280 短横屏。需要滚动的面板另存到达末项后的画面。

- 泡泡堂从原作主菜单打开「继续闯关」。在 320 × 568、740 × 328 和 844 × 390 三个视口核对贴底、正文左边线、同组操作的尺寸与文字居中。外点后原闯关进度相同，明确点继续才回到对应关卡。
- 从赵云主菜单实际点「玩法说明」进入。在短横屏划至本机存档说明后外点，回到主菜单。个人段位外点保持奖励未领取；随后主动领取只增加一次金币。
- 从真实战斗打开牌库，分别触摸牌库和图鉴两个原作页签，再划到最后一行。除底角像素外，还检查纸面标题区，避免战斗金币数字透到文字上。战斗暂停面板外点回到同一战场；从后台恢复时若此前正在选援将，外点后回到原来的援将面板。
- iPhone 17 Pro 模拟器保存了四款宿主的 8 张错误状态及割绳子 2 张实际写入失败画面。Android API 36 独立模拟器另验四款原生宿主，包含割绳子 1-1 关的真实保存故障。Android 宿主通过 64 个断言，7 次实际坐标外点，保留 12 张截图。iOS 的 8 种卡片通过 UIKit 命中测试触发蒙层控件并核对关闭结果。模拟器测试包使用隔离数据。原生宿主的截图分别在同批次的 `ios/` 和 `android-delivered/`。

签名 APK 的 SHA-256 为 `fbc699d229d1b75b42a4a45cd34ab1cb29dfdd61f03b7b6e7450e24e8557e191`。安装包内 551 个游戏载荷文件和 1 个宿主清单与本轮 AAR 的路径、内容散列逐项一致。完整清单位于同批次的 `android-delivered-assets.json`。

复核输入与触摸断言见[组件实帧检查](../Tests/WebDialogs/metrics.cjs)、[赵云原作窗口与存档回归](../scripts/zhaoyun-adou/test-save-editor.cjs)和[交付包宿主回归](../Tests/AndroidDialogs/run.py)。

## 历史批次的帮助、援将与存档恢复验收

四款网页的本轮实帧共 63 张，包括泡泡堂 20 张、只有一道门 9 张、赵云与阿斗 28 张（含 13 个原作窗口）和割绳子 6 张。帮助和援将三个新面板分别测量竖屏及短横屏的外框、标题字号和正文左边线。对旋转后的截图检查底部两角的实际像素。快点关闭、缺少招募栏空间、后台恢复、滚到帮助末段后关闭的检查均走原有入口。[网页回归入口](../scripts/check-dialog-styles.py) · [实帧几何与像素断言](../Tests/WebDialogs/metrics.cjs)

Android API 36 模拟器从四款游戏的 Activity 入口验证宿主。割绳子通过 Play 进入 1-1，再令存档目录不可写，确认外点收起、重新打开、重复写入失败后原存档完好。恢复写入后，后台失败的关卡在同一 WebView 继续，退出失败的关卡才返回大厅。测试还覆盖横竖屏和原生存储类型错误。签名版本 0.9.8（APK SHA-256 `8d469b986992416b0b64518b1178700f065273e80905c914bf09e891b41ff602`）通过 57 个断言，12 张截图和运行日志在 `artifacts/validation/web-recovery/android-production/`。仪器运行时为安装包的临时副本和测试包使用同一测试证书。对原签名 APK 和四个离线 AAR 的 551 个文件逐项核对路径及 SHA-256：割绳子 195 个、只有一道门 30 个、赵云 309 个、泡泡堂 17 个，均一致。哈希清单在 `artifacts/validation/web-recovery/mobile-assets-production.json`，三端图库在 `artifacts/validation/web-recovery/platforms/index.html`。

iPhone 17 Pro 模拟器覆盖四款宿主的 8 张 UIKit 载入与保存错误卡。割绳子在 WKWebView 中运行本次完整离线网页，实际让辅助键和进度文件分别写入失败。初始化阶段重试保留当前页面，辅助键重新写入磁盘后重新加载。后台重试恢复原页，退出重试成功后返回大厅。测试把计数器放在原游戏注册的序列化函数外层。载入完成前退出保留旧存档，完成后连续点两次退出只序列化一次，移除 WebView 触发的页面隐藏也包含在计数中。另向宿主发送 WebKit 的进程终止委托回调，验证进行中的重试会转为从磁盘重新加载，并在真实替换页面确认恢复。日志及两张实际写入失败截图位于 `artifacts/validation/web-recovery/ios-release/`。本轮使用模拟器。

本次交付包还包含 Unity 弹窗、菜单和排版修正。Android 宿主使用这份新包重新验收，网页沿用同一份离线载荷的 63 帧，iOS 沿用本轮同一宿主实现的 10 帧。

可从仓库根目录复核。先为 Android 模拟器准备本次生成的 APK，为 iOS 模拟器生成带当前网页及宿主指纹的割绳子内容。

```sh
python3 scripts/check-dialog-styles.py --only web --output artifacts/validation/web-recovery/final-release-web
python3 Tests/AndroidDialogs/run.py --serial "$ANDROID_EMULATOR" --apk "$CURRENT_APK" --output artifacts/validation/web-recovery/android-production
bash Tests/IosDialogs/check.sh "$IOS_SIMULATOR_UDID" artifacts/validation/web-recovery/ios-release --cut-web
python3 scripts/verify-cut-the-rope-input.py
```

## 本轮迁移前的 2026-12-01 基线

本轮网页使用无界面 Chromium 158。按 PNG 计，泡泡堂 19 张、只有一道门 7 张、赵云与阿斗 27 张（其中原作画布 13 张）、割绳子 6 张，共 59 个视图。通过 [网页验收入口](../scripts/check-dialog-styles.py) 可重建。本轮最终报告位于 `artifacts/validation/project-optimization-20261201/final/web/index.html`。

| 实际查看的画面 | 观察结果与边界 |
| --- | --- |
| 泡泡堂、只有一道门 | 设置贴齐底边，两款均能看到上方露出的游戏画面被全屏蒙层压暗。短横屏滚动后操作按钮仍可见。泡泡堂五档尺寸分别查看设置首屏及手柄区域，玩法说明另查首末段。只有一道门的地图按钮在关闭后恢复。 |
| 赵云与阿斗 | 竖屏查看三个设置入口、五组存档设置、段位、暂停与援将，短横屏查看滚动后的设置及段位输入。原作公告与武器介绍的标题、正文左边线一致。原作牌面以自己的配色遮挡背景。Boss 警告是沿战场展开的横幅效果。初版截图只显示主菜单，原测试没有进入战斗，节点已自行关闭。修订后的用例先触摸「开始游戏」，使用本局生成的敌将名单，指定第一名敌将触发原作警告，等技能文本和确认按钮实际出现再截图。13 个画布均在截图前检查节点仍在场景中且可见。最终 13 张图与日志分别位于同一批次的 `final/web-canvas/canvas-dialogs/` 和 `final/web-canvas.log`。最终警告帧可见张梁、摄魂说明及「应战」按钮；此分支由测试在战场主动触发，本轮没有自然打到 Boss 波次。[画布回归](../scripts/zhaoyun-adou/test-save-editor.cjs) |
| 割绳子 | 桌面和手机视口均看到菜单、设置和重置完整的全屏原作画面，重置页写明需要长按 Yes 三秒。用例点 No 后比对存档。此次未执行破坏性清档。 |
| Android 宿主 | 独立模拟器的 8 帧及 25 个断言，覆盖泡泡堂与只有一道门的失败弹窗、致命错误收起与重开，以及赵云的保存失败与收起。首轮赵云两帧被 Android 系统首次全屏提示遮挡。复拍的详情和收起入口清晰可见，位于 `artifacts/validation/project-optimization-20261201/final/android-verified/`。黑色加载背景下，蒙层面积不能仅凭截图判断，另由窗口 dimAmount 和实际外点断言核验。 |
| iOS 宿主 | 在模拟器看到 8 张载入和保存错误帧。泡泡堂、只有一道门为横屏。赵云、割绳子为竖屏。灰色蒙层覆盖所测试容器的四角，纸色居中卡的标题、说明和操作完整可见。截图和日志在 `artifacts/validation/project-optimization-20261201/native-ios/`。测试注入原生错误状态，本次未在物理设备制造真实磁盘故障。 |

### 离线包的发布检查

这次使用现有 Android arm64 APK 验证包扫描耗时。APK 共 243,531,142 B，SHA-256 为 `be0ee01c79678cecc2ac0eba5c50f6ca3b9e0d9224c80368ab1a9d7616e4cd6d`。ZIP 内四款网页载荷分别占用割绳子 88,197,166 B、泡泡堂 12,355,168 B、赵云 10,101,658 B、只有一道门 2,074,817 B（按对应 assets 目录求压缩大小之和）。如需继续缩减包体，优先对割绳子各文件的实际用途和压缩方式盘点。替换素材前需校验原作、音频和离线缓存。

[退役内容检查](../scripts/verify-removed-games.py) 会读取包内所有普通文件和嵌套归档，同时核对 Unity packed-assets 清单。调整二进制匹配方式后，同一台机器顺序测同一个包，旧版为 97.00 秒，新版为 22.82 秒。两次都返回 1,375 个制品文件、1,184 条资源记录且无残留。峰值常驻内存由 31.0 MB 变为 39.0 MB。此为一次真实 APK 的对照，iOS 制品未单独计时。

从仓库根目录可复核这组结果。下列命令在临时目录写出优化前的历史脚本，仓库及签名包保持原样。

```sh
apk=artifacts/builds/XanaduYonder-0.9.8-android-arm64.apk
baseline=$(mktemp -d)
git show 0d25dad:scripts/verify-removed-games.py > "$baseline/verify-removed-games.py"
shasum -a 256 "$apk"
/usr/bin/time -l python3 "$baseline/verify-removed-games.py" --artifact "$apk" --packed-assets "$apk.packed-assets.txt"
/usr/bin/time -l python3 scripts/verify-removed-games.py --artifact "$apk" --packed-assets "$apk.packed-assets.txt"
python3 scripts/test-retired-symbol-scan.py
python3 scripts/verify-removed-games.py --source-root .
```

[符号边界回归](../scripts/test-retired-symbol-scan.py) 覆盖 14 个混合大小写符号的 ASCII、UTF-16LE 和 UTF-16BE 写法、跨 1 MiB 分块、同块普通文本与含 NUL 文本同时命中时的报错优先级，以及正常黄金矿工名称的放行。源码检查本次扫描 3,434 个文件。这些检查仅验证产物结构和资源残留。游戏运行与错误恢复由上述平台用例分别验证。

本轮公共操作组复验增加了 Android 恢复按钮的边界、圆角、标签居中和点击状态检查。网页按钮使用随内容包分发的公共样式。新版 APK 的签名、包内资源核对及 Android、iOS 实测记录见[本轮弹窗复验](verification-dialog-actions.md)。
