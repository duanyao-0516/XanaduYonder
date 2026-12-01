# 架构与存档契约

Android 与 iOS 共用 Unity 工程。源码版本为 **0.9.8 / build 17**，大厅有 25 个 Unity 原生入口与 4 个离线网页入口，共 29 个。大厅管理设置、路由和生命周期。每款游戏拥有自身规则、表现与存档。版本号取自 [ProjectBuild](../Assets/Editor/ProjectBuild.cs)，平台宿主与打包边界见[构建说明](building.md)。

仓库记录的正式附件分别为 [Android v0.9.8-r2](releases/v0.9.8-r2.md) 和 [iOS v0.9.6](releases/v0.9.6.md)。各版本源码、实测设备及发布内容见[历史验证与发布](README.md#历史验证与发布)。

## 源码与构建目录

接入大厅、菜单、反馈、存档或网页宿主可参照[共用组件与接入示例](shared-components.md)。每个入口附有现有调用方和对应回归命令。

| 目录 | 职责 |
| --- | --- |
| `Assets/Scripts/Core/` | 平台无关规则、状态与存档契约 |
| [Runtime/AppController.cs](../Assets/Scripts/Runtime/AppController.cs)、[Runtime/App](../Assets/Scripts/Runtime/App/) | Unity 主组件、游戏接入与[共享页面显隐](../Assets/Scripts/Runtime/App/AppController.Navigation.cs)。[系统返回](../Assets/Scripts/Runtime/App/AppController.SystemBack.cs)处理当前窗口和二次退出，[存档调度](../Assets/Scripts/Runtime/App/AppController.Persistence.cs)区分宿主写入与跨页检查点。玩法管理自己的页面、进度和暂停状态 |
| [Runtime/Lobby](../Assets/Scripts/Runtime/Lobby/) | [大厅入口和顺序](../Assets/Scripts/Runtime/Lobby/AppController.Lobby.cs)、卡片预览、视图和展示偏好 |
| [Runtime/Navigation](../Assets/Scripts/Runtime/Navigation/) | 小游戏顶栏的按钮尺寸和位置，以及[菜单按钮、开关和弹窗样式](dialogs.md)。按钮动作和可用时机由各页面决定 |
| [Runtime/Platform](../Assets/Scripts/Runtime/Platform/) | [平台触感派发](../Assets/Scripts/Runtime/Platform/PlatformHaptics.cs)与平台专属桥接 |
| `Assets/Scripts/Runtime/Platform/iOS/` | iOS 托管触感桥与首次启动音频输出恢复 |
| `Assets/Plugins/iOS/` | iOS 原生音频／触感接口，仅 iOS 导入 |
| `Assets/Plugins/Android/`、`ThirdParty/` | Android 容器与固定来源内容，各模块保留独立构建和许可 |
| [Assets/Resources](../Assets/Resources/) | Unity 运行时加载的字体、图集、离线词库等资源 |
| [Data](../Data/) | 成语、飞花令与推箱子的原始数据、来源清单和导入校验输入 |
| [Tests](../Tests/) | 各玩法的纯规则、持久化和内容契约检查 |
| [Assets/Editor](../Assets/Editor/) | Unity 构建、资源准备与编辑器验证入口 |
| `scripts/build.sh`、`scripts/build/` | 统一公共构建入口、平台后端及共用工具定位 |
| `docs/` | 当前使用文档与按版本／阶段保留的验证证据，见[导航](README.md) |

iOS 资源过滤在副本内完成，源码保留 Android 的全部内容。C# 文件按 Unity 目标宏编译；目录整理保留现有 `.meta` GUID，不改变脚本类型或存档协议。

## 宿主路由、纪录与检查点

大厅入口先检查当前页面、前台状态、蒙层和外部宿主。游戏的构建、进入和大厅纪录回调位于各玩法目录中的 `AppController.<玩法>.cs`。已有独立宿主和外部容器位于 `Runtime/App`。增加入口时同步检查大厅绑定、系统返回、离页和后台路径。[大厅入口](../Assets/Scripts/Runtime/Lobby/AppController.Lobby.cs) · [页面交接](../Assets/Scripts/Runtime/App/AppController.Navigation.cs)

首次进大厅只加载纪录所需的数据。预览数独与连连看旧存档时只计算迁移结果，进入玩法后由原存储类提交迁移。推箱子和数字华容道也在实际进入时处理损坏文件。进入某款游戏才创建它的画布、输入对象和表现资源。[大厅纪录投影](../Assets/Scripts/Runtime/Lobby/AppController.LobbyRecords.cs)

离页调用当前玩法自己的保存和清理。宿主记录尚未成功的写入，随后在导航或生命周期检查点重试。公共偏好和 2048 同用一个文件，偏好变化和有效移动直接保存。后台时先取消当前玩法的输入。文字游戏的软键盘失焦与应用真正进入后台分别处理。[生命周期](../Assets/Scripts/Runtime/App/AppController.Lifecycle.cs) · [保存和重试](../Assets/Scripts/Runtime/App/AppController.Persistence.cs)

点击游戏卡片时，大厅保存入口和视口内的位置。Unity 页面返回和 Android 网页宿主返回各走自己的生命周期回调，最终都由大厅恢复卡片、滚动与读屏焦点；展示方式改变时，以同一游戏的新卡片恢复。本地记录仍由对应玩法刷新。[大厅来源恢复](../Assets/Scripts/Runtime/Lobby/LobbyView.cs)

## 弹窗的公共布局

玩法拥有复活、重开、继续、存档和取消的判断与回调，操作组负责整组按钮的宽高、排列、间距和居中文字。成绩与目标的行内布局由共享表格按同一组的最长标签和数值计算。Unity 实帧随截图记录按钮组与表格的运行时来源。网页使用离线打入内容包的公共 CSS；Android 原生恢复窗口和 iOS 宿主用各自平台控件按相同的几何规则验收。[组件接口和示例](dialogs.md#组件与业务分工)

## 玩法模块与存储

| 模块 | 规则 / 表现 | 独立文件 | 记录 |
| --- | --- | --- | --- |
| 2048 | `Game2048` / `BoardView` | `xanaduyonder-v1.json` | 对局、最高分、最高数字及共用声音/触感设置 |
| 跳一跳 | `Core/Jump` / `JumpPage`、`JumpSceneView` | `jump-v1.json` | 对局、最高分 |
| 旸了个旸 | `Core/Sheep` / `SheepPage`、`SheepBoardView` | `sheep-v2.json` | 三种模式独立对局、四档难度、固定配额、新局偏好、累计通关与标准无尽最高分 |
| 成语接龙 | `Core/Idiom` / `IdiomPage`、虚拟列表 | `idiom-learning-v1.json` | 四组对局、草稿、最佳数量、生词本、个人学习与跨局近期回复 |
| 数独 | `Core/Sudoku` / `SudokuSession`、`SudokuProfile`、`SudokuPage`、`SudokuBoardView` | `sudoku-v2.json` | 每难度一局、撤回、计时、提示、模式、全局通关记录 |
| 合成大西瓜 | `Core/Watermelon` / `WatermelonPage`、`WatermelonPhysicsWorld` | `watermelon-v1.json` | 对局、物体运动状态、最高分、主题 |
| 扫雷 | `Core/Minesweeper` / `MinesweeperSession`、`MinesweeperPage`、`MinesweeperBoardView` | `minesweeper-v1.json` | 三档独立对局、模式、正常视口、累计胜负和最佳毫秒数 |
| Zuma | `Core/Zuma` / `ZumaPage`、`ZumaView` | `zuma-v1.json` | 18×4 最佳成绩、完整对局、结果提交/确认标记 |
| Dino | `Core/Dino` / `DinoPage`、`DinoViewport`、`DinoTrackView` | `dino-v1.json` | 横／竖屏最高纪录和上次成功进入方向；不保存跑酷局面 |
| 五子棋 | `Core/Gomoku` / `GomokuSession`、`GomokuPage`、`GomokuBoardView` | `gomoku-v1.json` | 人机／双人各一局、完整棋谱与新局偏好；预选和 AI 任务不落盘 |
| 欢乐球球 | `Core/HappyBall`、`HappyBallPage`、`HappyBallSceneView` | `happy-ball-v1.json` | 完整塔/球/重击/RNG 状态、本局与最高分、开始与结算标记 |
| 推箱子 | `Core/Sokoban` / `SokobanSession`、`SokobanProfile`、`SokobanPage` | `sokoban-v1.json` | 关卡进度、当前对局、完整动作历史、最少步数和最少推动元组 |
| 黄金矿工 | `Core/GoldMiner`、`GoldMinerSession`、`GoldMinerPage` | `gold-miner-v1.json` | 单人/合作两局、钩与动物、商店、检查点与纪录 |
| 数字华容道 | `Core/SlidingPuzzle` / `SlidingPuzzleSession`、`SlidingPuzzleProfile`、`SlidingPuzzlePage` | `sliding-puzzle-v1.json` | 三个自由槽与一个闯关槽、完整当前移动历史、撤回计数、计时、连续解锁进度和两项成绩元组 |
| 俄罗斯方块 | `Core/Tetris`、`TetrisSession`、`TetrisPage`、`TetrisView` | `tetris-v1.json` | 完整棋盘/活动块、七袋/RNG、Next/Hold、规则计时、分数与最高分、结果标记；`game: null` 表示未开始 |
| 贪吃蛇 | `Core/Snake` / `SnakeSession`、`SnakePage`、`SnakeBoardView` | `snake-v1.json` | 经典六槽与闯关槽、输入和棋盘状态、纪录与吃食物停一帧偏好；瞬时冻结不写盘 |
| Flappy Bird | `Core/FlappyBird` / `FlappySession`、`FlappyBirdPage` | `flappy-bird-v1.json` | 最高纪录；不跨进程保存对局 |
| 连连看 | `Core/LinkMatch` / `LinkMatchSession`、`LinkMatchProfile`、`LinkMatchPage`、`LinkMatchBoardView` | `link-match-v2.json` | 轻松／挑战 × 五关共十槽、真实牌阵与计时、道具、随机状态、终局及同局最佳成绩；严格迁移 v1 六槽 |
| 飞机大战 | `Core/AircraftFire` / `AircraftFirePage`、`AircraftScene` | `aircraft-fire-v1.json` | 经典普通／疯狂／闯关最高分、最高到达关卡；不跨进程保存战场 |
| 四款棋类 | `Core/BoardGames`、`Runtime/BoardGames` | `army-chess-v1.json`、`xiangqi-v1.json`、`chess-v1.json`、`chinese-checkers-v1.json` | 各棋种分别保存对局，详见 [BoardSaveStore](../Assets/Scripts/Runtime/BoardGames/BoardSaveStore.cs) |
| 抓大鹅 | `Core/BakeryBasket`、`Runtime/BakeryBasket` | PlayerPrefs 的 `xanadu.bakery.v1.` 前缀 | 主题选择、随机主题与显示偏好见 [BakeryPreferences](../Assets/Scripts/Runtime/BakeryBasket/BakeryPreferences.cs) |
| 飞花令 | `Core/Feihualing`、`Runtime/Feihualing` | `feihualing-v4.json`、`feihualing-notebook-v1.json` | 24 个续局槽和单独收藏的完整原诗，见[玩法与存档](feihualing-research.md) |
| 割绳子 | 原 HTML5 游戏 / 平台 WebView | 平台宿主持久化 | [网页适配器](../ThirdParty/CutTheRopeContent/offline-interface.js)通过宿主同步读写关卡进度和设置 |
| 只有一道门 | 原 Stencyl 游戏 / 平台 WebView | 网页本地存储与备份 | 关卡和死亡计数由[存档协议](../ThirdParty/LevelDevil/adapter/save-schema.json)校验 |
| Q版泡泡堂 | 原 SWF / Ruffle / 平台 WebView | 游戏本地续关资料和操作偏好 | 保留关数、角色、剩余生命和累计分，新开本关地图见[接入记录](bomb-it.md) |
| 赵云与阿斗 | 原 Laya 游戏 / 平台 WebView | 独立 origin 的 localStorage：`xanadu.zhaoyun-adou.player.v1` | 金币、段位、武器/武将与设置；不跨进程保存战场 |

[跳一跳模块](jump-game.md)、[旸了个旸模块](sheep-game.md)、[成语接龙模块](idiom-game.md)、[数独模块](sudoku-game.md)、[Dino 模块](dino-game.md)与[数字华容道模块](sliding-puzzle-game.md)分别说明各自规则和存档；合成大西瓜的独立边界见下文；扫雷的规则、整帧输入、只读总览和存档边界见[完整设计](superpowers/specs/2026-10-27-minesweeper-design.md)。新增游戏不修改以下 2048 和公共设置的旧协议。

Zuma 模块见[原版 UI、横屏与独立续局设计](superpowers/specs/2026-10-27-zuma-design.md)、[完整开发记录](zuma-development-record.md)和[验证记录](verification-zuma.md)，保持以下旧存档协议不变。独立横屏画布采用 1280×720 设计尺寸，退出后恢复大厅方向；原竖屏布局常量保持不变。

## 职责

- `Assets/Scripts/Core` 不引用 Unity。`Game2048` 是棋盘状态的唯一来源，输入方向后返回移动轨迹、合并得分和新方块位置。快照采用防御复制，外部不能修改进行中的对局。
- `AppController` 管理大厅、游戏、设置和弹窗。大厅用 `ScrollRect` 和 `RectMask2D` 承载页头、卡片和页尾，返回时保留滚动位置。单列模式的卡片高 143、间距 13，大厅逻辑坐标与普通游戏页的 720 宽坐标分别计算。游戏内继续使用各自的底部状态区域。
- 普通游戏页顶部导航在居中 720 单位列中使用统一几何：返回图标 `(56,34,58,58)`，右侧辅助图标 x536、设置 x606，顶部均为 34。带文字的返回入口可保留自身宽度，但左上位置一致。同排标题应对齐导航中心；标题字号、下方棋盘与操作区由各游戏自行布局。输入页继续保持键盘避让策略；扫雷专注布局的工具栏按其触控尺寸要求单独布局。
- `BoardView`、`JumpSceneView` 和 `SheepBoardView` 显示对应规则模型，不计算胜负。各页面在暂停、失焦、离开时终止尚未提交的输入或结束动画，并按最终模型重绘。shell 切换时使其他游戏页面离开，跳一跳同时关闭独立相机。
- `SwipeGesture` 保存一次触摸的所有权。只有从棋盘开始、超过阈值、由原手指正常结束的操作可以提交。UGUI 会把取消触摸派发为 pointerUp，适配层因此还会核对 `TouchPhase.Canceled`。
- `GameFeedback` 合成短音效，通过 `PlatformHaptics` 派发到 Android 触感接口或 iOS `IOSHaptics`；开关由公共存档保存，不申请网络服务。iOS 首次启动的音频输出恢复由 `Platform/iOS/IOSAudioOutputBootstrap` 负责，后续生命周期仍交由 Unity 管理；已验证效果和未证明的底层根因分开记录在 [iOS 验证文档](verification-ios-native.md)。
- `JsonSaveCodec` 使用 Unity 官方 Newtonsoft JSON 包的实际解析器，逐项校验 token 类型；`LocalSaveStore` 负责临时文件、原子替换和备份恢复。
- Dino由独立安全区根节点承载横／竖屏布局，公共竖屏框架不承载其横屏场景。`AppController` 负责方向请求、路由和公共设置数据；`DinoPage` 自己展示设置、暂停和结算，使用注入的委托读写共用开关，不向公共 UI 基类添加Dino业务分支。

## 2048 规则

棋盘以左上角为索引 0，按行存储 16 格。每条线从移动目标边缘处理，合并双方消耗后不会在本次移动再次合并。初始生成两个方块；每次有效移动后随机选择一个空位，并以 90% / 10% 的概率生成 2 / 4。无效移动既不生成方块，也不消耗随机数。

总分使用 64 位整数，达到 `long.MaxValue` 后饱和。最大方块为 2^30，此值不再合并，避免整数溢出。达到 2048 后可继续，胜利提示的已确认状态随对局保存。

## 2048 与公共设置文件

存放于 `Application.persistentDataPath/xanaduyonder-v1.json`。Android 正常路径为应用独占的外部文件目录；不读取其他应用的数据。`.bak` 为上一份合法存档，`.tmp` 为待提交文件。

```json
{
  "schemaVersion": 1,
  "saveKind": "xanaduyonder",
  "game": {
    "schemaVersion": 1,
    "gameId": "2048",
    "cells": [2, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    "score": "0",
    "winState": 1
  },
  "bestScore": "0",
  "bestTile": 4,
  "soundState": 1,
  "hapticsState": 1
}
```

- 根版本、游戏版本与标识必须准确匹配。未知版本不迁移。
- 格子必须是 16 个整数，每格为 0 或 2..2^30 之间的二次幂；已保存的正常对局至少有两个非空格。
- 分数使用非负十进制字符串，避免跨工具处理时丢失大整数精度。缺失、null、数值类型、负值、溢出均拒绝。最高分不能低于当前分数。
- `bestTile` 为 2..2^30 之间的二次幂整数，不能小于当前盘面最大值；用于跨重开保存最高数字。兼容旧 schema 1 缺少该字段的文件，从当前保存盘面的最大值初始化；显式 null、错误类型及非法数字拒绝。升级前已经结束对局的最高数字无法从旧档恢复。编码时内存默认值 0 或尚未刷新的合法记录会与当前盘面取最大值后写出。
- `winState` 仅允许 1（未确认）/2（已确认）；已确认时必须有至少一个 >=2048 的方块。
- 声音与触感状态仅允许 1（开启）/2（关闭），不把缺失字段静默解释为关闭。
- 重复键、非法类型、过深或超过 64 KiB 的文件被拒绝；不向调用方暴露部分解码结果。

每次有效移动、设置变化以及应用暂停/失焦/退出前同步保存当前模型。写入先 flush 临时文件，再替换正式文件；只有正式文件合法时才用其更新备份，避免损坏文件覆盖最后一份可恢复数据。读取优先正式文件，其次备份，均不可用时启动新对局并显示提示。写入失败继续允许游玩并提示当前未保存，后续写入成功会清除该错误。

## 旸了个旸的独立边界

`SheepGame` 拥有棋盘、7 格卡槽、移出区、三消与道具状态；`SheepBoardLayout` 根据关卡和布局编号派生几何位置；`SheepLevelGenerator` 构造初始局和一条可解取牌顺序。`SheepSession` 管理模式切换、开局固定规则、换波及记录；`SheepPage` 在取牌或使用道具后先保存模型，再播放表现；连续快速点击可接续已提交的新状态。完整挑战获胜时先更新 `CompletedRuns/WinRecorded` 再写盘，避免恢复终局后重复计数。

`SheepSaveCodec` 严格校验 schemaVersion 2、gameId `sheep`、固定字段、JSON token 类型、模式/难度/波次、牌数与位置列表、固定上限及余量、撤回状态与记录一致性，文件限制 128 KiB、深度 8。三个模式槽可以为 null；已有对局必须完整合法。`SheepSaveStore` 仅访问 `sheep-v2.json` 及对应 `.bak/.tmp`，不迁移或续接 `sheep-v1.json`；损坏主档尝试合法备份，写入失败不清空旧档。详见[字段契约](sheep-game.md#独立存档)。

## 成语接龙的独立边界

`IdiomGame` 拥有完整回合、双方已用集合、按人计次的提示、当前回合辅助来源、结束原因与分别用于 APP/提示的随机状态；`IdiomLexicon` 拥有首字/首音索引。人机有效提交先完成用户词、学习记录与 APP 回复的规则更新，再保存、呈现；双人每次只提交当前方的词，不积累机主熟悉词。

`IdiomPage` 负责字/音 × 人机/本地双人的四组对局、对话列表、草稿与弹窗。四局共享一个 `IdiomLearningProfile`，记录熟悉词、生词、独立/辅助使用及近期 APP 展示；生产入口注入时钟。只进入成语页时加载压缩目录，详情按分片读取并保留最多 4 个缓存分片。Android 键盘通过独立桥接计算可见区域；IME 抢焦与应用切后台分别处理，暂停前保留草稿并结束原生编辑会话。

`IdiomSaveStore` 原子保存 `idiom-learning-v1.json` 及对应备份/临时文件，将四局、生词本和个人学习资料作为同一事务，整体上限 64 MiB，生词本最多 50,000 项/32 MiB。严格检查版本、字段类型、完整状态与生词条目/学习标记的一致性；失败的生词编辑同时回滚内存中的生词与学习状态。坏档不会直接覆盖，恢复前先归档原文件。当前入口不再使用独立 `IdiomNotebookStore`，不迁移旧成语文件，也不修改其他小游戏协议。推荐质量、权重和恢复见证见[选词设计](idiom-selection.md)。

## 04 合成大西瓜的独立边界

`WatermelonGame` 拥有球身份、等级、队列/RNG、得分、冷却与越线计时。`WatermelonPhysicsWorld` 为此对局创建独立 `LocalPhysicsMode.Physics2D` 场景，每步先由原生求解器模拟、再完整回传运动、按球 ID 顺序原子合并、最后推进失败判定。碰撞回调只收集接触；被消耗球在延迟销毁前立即停止模拟和碰撞。创建刚体前同步 Transform，启用后恢复保存的位置/旋转/速度。

`WatermelonPage` 负责单指瞄准、主题、图鉴、反馈和生命周期。主题只替换球体图片，不触碰物理尺寸与规则。暂停/弹窗/失焦不推进模拟；投放立即保存，运动中的快照每 0.8 秒保存，进入设置、离开、后台与结果弹窗前同步保存。所有视图、音频和局部物理场景由页面或其对象独占；销毁成对释放。

`WatermelonSaveCodec` 只接受 schemaVersion 1、gameId `watermelon`、固定字段、精确类型和合法完整快照，限制 128 KiB、深度 8。保存球的位置、速度、旋转、角速度、接触历史和年龄，以及当前/下一颗、RNG、下一个 ID、冷却、危险计时、终局、主题、最高分和目标确认状态。`WatermelonSaveStore` 仅操作 `watermelon-v1.json/.bak/.tmp`，原子替换时只备份有效主档。恢复不默认填补缺失字段；新对局保留主题与最高分。

核心和存储分别运行独立 C# 检查，碰撞行为由 `scripts/test-watermelon-physics.sh` 在 Unity Play Mode 内验证；[Android 验证记录](verification-watermelon.md) 分开记录真机、模拟器和未人工验收项。

## 推箱子的独立边界

`SokobanLevel` 和 `SokobanCatalog` 校验固定关卡、来源及解法；`SokobanGame` 是四向移动、单箱推动、归位、完整动作历史与撤回的唯一规则所有者。静态目标与动态人箱分离，阻挡不计步。`SokobanSession` 管理尝试身份与输入门禁；`SokobanProfile` 按关卡去重完成记录，并保存最少步数和最少推动对应的两个真实成绩元组。

`SokobanPage` 使用原型测量后的安全区布局：入口展示真实续局与分组关卡，游戏页使用统一导航和标题、单行信息、圆角棋盘和集中操作区。`SokobanViewport` 只做完整居中适配；`SokobanInput` 仲裁方向控件，忽略棋盘滑动、缩放与平移，不修改地形。多指、弹窗、离页和后台取消未提交输入。预览与正式活动局分离，浏览入口不产生假存档；旧缩放存档恢复历史后归一到完整适配。AppController 负责大厅路由、共享设置及生命周期。可复用方法见[开发复盘与 UI 参考规范](sokoban-development-guide.md)。

`SokobanSaveCodec` 与 `SokobanSaveStore` 独立保存 `sokoban-v1.json`。严格校验 JSON 类型、必要字段、版本、有限视口数值及动作重放后的盘面一致性，限制 2 MiB、深度 12、50,000 步；临时文件刷盘后原子替换，只有合法主档可更新备份。内容版本变更时重新开始尝试并保留仍可对应的完成记录。损坏文件归档，写入失败不阻断内存游玩，并持续显示未保存提示。

入包内容从已归档许可资源导入，8 关原创与 100 关 Boxoban 都通过生产规则重放；运行时不联网、不自动求解。源池和开发工具放在 Resources 之外，发布资源仅包含精选素材和关卡。详见[方案](superpowers/specs/2026-10-28-sokoban-design.md)与[验证记录](verification-sokoban.md)。

## 连连看的独立边界

`Core/LinkMatch` 不引用 Unity。`LinkMatchGame` 拥有静态牌阵、两牌消除和清盘状态；`LinkMatchPathFinder` 为消除、提示及生成提供同一套横竖路径判定，允许棋盘外一圈、最多两次直角转弯，按转弯数再按距离选路。`LinkMatchGenerator` 根据当前占用位置构造完整配对顺序，再用生产规则重放解法见证；洗牌保留空位和剩余图案数量。它不使用 Sheep 的叠层、卡槽或三消规则。

`LinkMatchSession` 管理尝试身份、有效游玩时间、提示／洗牌配额及输入门禁。五档棋盘为 4×6、6×6、6×8、8×12、12×16，对应 24／36／48／96／192 张和 6／9／12／24／48 种图案，每种四张；原三关参数不变。轻松模式不超时，挑战初始时间为 90／120／150／300／600 秒，新两关为 5／10 分钟；挑战每局 3 次提示、2 次主动洗牌，无可消对子时的自动重排不消耗配额。页面提供前台时间增量，后台不按墙钟追扣；模型先提交胜负，再展示连线与消除效果。

`LinkMatchProfile` 按 `mode * LinkMatchLevel.Count + level.Number - 1` 保存十个槽位和十份记录，当前关卡数为五。选模式／浏览入口只改变选择，不生成对局；最近续局只查找未完成槽位，已有活动槽默认恢复，重开只替换目标槽。`AttemptId` 隔离已被替换的尝试，旧回调不能覆盖新局；终局、累计胜负和 `ResultRecorded` 在同一 profile 快照中提交，重复保存不重复累计。最佳耗时、提示数、洗牌数与 `BestAttemptId` 来自同一局，不拼接不同对局的最小值。

`LinkMatchPage` 负责选关／游戏／弹窗、暂停遮盘及状态投影；`LinkMatchBoardView` 只呈现牌阵、选中态与路径。UGUI 的 `LinkMatchPointer` 将指针交给 `LinkMatchInput` 仲裁，正常释放时经唯一 `Submit` 通道提交，牌面不另挂 `Button.onClick` 兜底；滑出、多指、换布局和离页取消未提交输入。首张选择、提示与连线均为瞬态，不落盘。页面在有效动作、离页、前后台变化和约每 5 秒检查点保存；后台恢复显示暂停遮罩，明确继续后再露牌和计时。检查点不保证进程强杀前最后一帧已写盘。

`LinkMatchSaveCodec` 使用实际 Newtonsoft token 解析，并先拒绝 JSON 注释、单引号、尾逗号等扩展语法。当前 schema 2、`gameId=link-match`、内容版本 `"2"`、精确十槽形状、模式／关卡与槽索引、尝试身份、最多 192 张的牌量、有限计时、道具配额及终局／成绩一致性都在恢复前校验，限制仍为 128 KiB、深度 8；必要字段缺失、错误类型或未知值不靠 DTO 默认值补齐。

独立旧版解码只接受 schema 1、内容版本 `"1"`、原三关 ID、最多 48 张和精确六槽；先验证旧索引的模式／关卡身份，再映射到新版十槽。轻松旧 0／1／2 保持原位，挑战旧 3／4／5 映射为 5／6／7，新增关卡槽为空；不直接复制数组。尝试 ID、牌阵、计时、道具、随机状态、活动顺序及同局成绩保留，最终完整快照再走当前模型校验。

`LinkMatchSaveStore` 优先读取 `link-match-v2.json` 与 `.bak`；仅当两者均不存在时才尝试严格解码 v1 主档或备份并原子写入 v2，原 v1 文件保留。已有 v2 损坏、超限或无法安全读取时不回退到过时 v1。迁移写失败返回已恢复的内存快照，并保留 `MigrationPending` 和持续保存错误，支持后续重试。每次保存重新验证实际主档，临时文件 flush 后原子替换，只有合法主档可更新备份；读取错误会尝试保留损坏归档，写失败不清空可游玩的内存局面。

AppController 只接入第 17 张大厅卡、导航、共享设置与宿主生命周期，转发 Back、Suspend、SetForeground 和保存错误；连连看规则、十槽策略与版本迁移留在模块内。构造与进入都使用相同 `SafeDesignFrame.WidthOnly`，安全区只由宿主处理一次；页面承接本游戏及公共设置保存错误，其他游戏错误在大厅汇总。正常开发包、正式包和既有游戏存档协议不因独立验证入口而变化。

生产素材为 48 张未经重编码的 Microsoft Fluent 3D PNG，涵盖水果、食物、动物、自然与物品；原 12 图的 ID、PNG 字节和 importer GUID 不变，按固定清单顺序追加 36 图。逐文件来源、固定版本、尺寸及哈希见 [manifest](../Assets/Resources/LinkMatch/manifest.json)，原始 MIT 许可见 [Fluent-Emoji-MIT.txt](../Assets/Resources/LinkMatch/Licenses/Fluent-Emoji-MIT.txt)。设计与原型见[研究记录](link-match-research.md)和[同尺寸密度对照](prototypes/link-match-density/README.md)。`LinkMatchLayout.DecorationScale` 按同可用区第 03 关格边长缩放新两关装饰，选中描边最低为 1.5 个基准 CSS 单位，整格命中互不重叠；这不等于物理触控舒适性验证。验证入口见[开发说明](development.md#连连看独立验证)，首版历史和新增结果分别见[原验证记录](verification-link-match.md)与[扩关验证记录](verification-link-match-expanded.md)；源码结构和脚本存在不代表已通过 Unity 或设备验收。

## Dino的独立边界

`DinoGame` 是跑酷状态的唯一来源，拥有角色运动、障碍、确定性随机状态、距离分和碰撞终局。`DinoRules`、`DinoMotion` 与 `DinoCollision` 不引用 Unity；横屏和竖屏统一使用 Chrome 普通移动端模式的固定 60 Hz 规则。初速按实际视野缩放，每固定步增加 0.001 原图速度，最高均为 13 原图像素／步；世界单位换算、跳跃和障碍间距见[玩法说明](dino-game.md#共享规则与视野约束)。`DinoTraversal` 仅用于编辑器诊断，不参与生产生成。官方细分碰撞框配合连续扫掠使所有对象停在首次接触比例；地面独立累计与仙人掌相同的取整位移，计分距离保留原版未取整行程。

`DinoPage` 负责方向选择、页面状态和固定步时钟。`DinoViewport` 将实际安全区映射到独立 UI 根节点，保持横竖屏角色尺寸基准并把横屏额外宽度用于前方视野。`DinoActionOwners` 仲裁 Jump／Duck 的独立 owner，`DinoTouchControl` 处理原手指松开、滑出与取消。页面在持有跳跃输入且落地时尝试下一跳，下蹲优先；松开或清理 owner 后不排队续跳。生命周期暂停冻结模型动作意图后清理真实输入；继续前倒数三秒，暂停及倒数不推进分数或障碍。`DinoTrackView` 只显示模型并管理像素、背景和昼夜，`DinoAudio` 独占短音效音源并读取共用开关。

每次从大厅进入先选择方向，成功进入准备页才提交方向偏好；重开沿用本局方向，返回大厅前恢复竖屏。Dino的同进程后台局面仅保存在内存，离开或进程重启后重新开局。`DinoSaveCodec` 严格校验 `dino-v1.json` 的 schema 1、`gameId: "dino"`、两项非负 64 位十进制字符串纪录和限定方向，限制 4 KiB／深度 4；缺字段、null、错误类型、溢出、重复键和未知版本均拒绝。`DinoSaveStore` 仅访问该文件及 `.bak/.tmp`，flush 临时文件后原子替换，只以合法主档更新备份。新纪录按一秒节流写盘，暂停、碰撞、离开和退出立即补写；写失败保留可玩状态并显示未保存提示。

图集、音效与完整上游许可位于 `Assets/Resources/Dino/`，来源见[素材记录](dino-assets.md)。独立构建使用 `scripts/build-dino.sh` 和 `com.duanyao.xanaduyonder.dinotest`，不覆盖正式应用或其他小游戏测试包。

## 欢乐球球的独立边界

`HappyBallGame` 在纯 C# 中独占球的高度/速度、塔角度、层状态、连续下落、一次重击、分数和 RNG；固定步为 1/120 秒，球与有厚度的扇形横板/黑竖板进行连续扫掠判定。黑色侧碰撤回本步转角并按原角度重新计算竖直运动，红色只有向下重击横板时可以砸穿。状态从 `Armed` 到 `Spent` 再恢复 `Normal`，碰撞规则不依赖拖尾颜色或动画是否结束。

`HappyBallGenerator` 使用有界结构化生成，每层有 1～3 个缺口，位置与宽度变化，支持多段红黑区域；缺口随深度总体收窄并保留至少三个球直径的通过空间。完整入场带避免紧邻出口的即时红面，实际模型的多入口重放用于离线验证，不在每次生成时穷举路线。危险红面在第 6 层后出现，竖板在第 16 层后逐步加入，高度从约 0.85～1.05 递增到 1.25～1.50，层距为 2.4。活动窗口与已通过层保留量有上限，累计下降后平移局部原点。有限重放验证不代表真人难度或触控手感已经验收。

`HappyBallPage` 负责连续输入、固定步推进、明确暂停/继续和独立存档；`HappyBallTouchInput` 的整帧 reducer 取消多指/丢失触点/失焦输入，并清空尚未消费的转角。`HappyBallSceneView` 使用独立 layer 30、相机、RenderTexture 和共享核心尺寸生成网格；表现不使用 Unity 3D Physics。普通穿层和重击接触分别触发脱离，已有碎层恢复后不重播；碎块固定脱离时的旋转，8 组/16 块对象池只负责视觉。页面隐藏时停相机、回收动效，销毁时释放网格、材质、纹理与程序音效。

`happy-ball-v1.json` 保存 schema 1、`gameId=happy-ball`、核心规则版本、完整层扇区/竖板、球/塔/重击状态、RNG、最高分、HasStarted 和 ResultRecorded。当前规则版本为 2；版本 1 先按旧层距 1.65 和旧竖板上限 0.5 校验，再按当前层重新定位球和层高度，保留球速、塔角、随机状态及已有竖板。旧 Spent 连击标记仅补记尚未入账的重击分一次；已入账的状态不重复加分。构造模型和真实 Decode 共用迁移，之后保存版本 2。分数字段为非负十进制字符串；严格拒绝缺失/未知/重复字段、null、错误类型、非法 JSON 扩展、非有限数和不一致快照，上限 256 KiB/深度 12。真实文件写入采用临时文件 flush 后替换，只有有效主档才能更新备份；恢复优先主档再备份，失败提示可重试。进入游戏与恢复前台都保持暂停，不保存旧触点或碎片动画。其余游戏及公共设置文件不变。实际测试、截图与设备边界见[欢乐球球验证](verification-happy-ball.md)。

## 黄金矿工的独立边界

`GoldMinerGame` 用 60 Hz 固定步模拟：旧 profile 按相对扫掠首次接触分配矿物；Source 5 保留经典经济数据和逐帧接触流程，布局独立版本化。旧 `CatalogVersion=2 / source-v1` 当前关继续使用原坐标和半径，新关采用 `CatalogVersion=3 / source-v2` 的原生矿区分布、碰撞尺寸与匹配美术，见[源战役迁移](gold-miner/source-campaign-migration.md)。收线到顶同一模拟步交付奖励并恢复摆动，飘字只读事件，不再锁住钩子。`GoldMinerSession` 拥有模式切换、检查点和原子事务；新挑战、商店、购买、换关、重试与结算均先保存完整候选，再发布新模型。黄金矿工使用单独的根画布、局部弹窗和 `GoldMinerOrientationScope`，合作横屏不会缩放旧游戏的竖屏框。

`GoldMinerLevelCatalog` 严格校验随包分片后选图；原经典坐标作为数据来源保留，新布局在实际模拟空间重新排布，单人 6×10.2、双人 12×4.4，界面等比绘制同一坐标，避免只拉伸图片而错开碰撞。完整初态、布局版本和随机状态写入检查点，续局/重试不重抽，旧关不会被重新排列。`GoldMinerSaveCodec` 与 `GoldMinerSaveStore` 拒绝不支持的版本和断裂实体关系，主备均不可读时需要用户明确归档，保存失败保留内存局。文件为 `gold-miner-v1.json`，不改写公共设置和其他游戏的协议。

输入在有效 Down 时按完整窗口中线决定玩家，UI 会阻挡矿区输入；真正的命令入口先结清事件前的模拟时间，积压未处理完时拒绝插入新动作。后台、失焦、旋转和弹窗是组合暂停原因；恢复需明确继续。帧表现/性能采样时钟与模拟时钟分离。完整契约见[黄金矿工技术方案](gold-miner-technical.md)，实际结果见[验证记录](verification-gold-miner.md)。

## 数字华容道的独立边界

`SlidingPuzzleGame` 在纯 C# 中独占 3／4／5 阶排列、单块相邻交换、计步、当前未撤回的移动历史和撤回计数。每次合法移动加一步；撤回恢复上次盘面，也加一步并永久标记本局为练习。终局不再接受移动或撤回。`SlidingPuzzleGenerator` 以固定算法从终局合法打乱，输出可解且未完成的自由题；打乱次数不作为难度。`SlidingPuzzleCatalog` 嵌入三个章节各六题，内容版本为 `1`，第一章最优步数由独立 BFS 证明为 2／4／6／8／12／16，后两章只提供合法解法见证。

`SlidingPuzzleSession` 拥有计时和活动／前台／弹窗门禁，首次有效移动后才累计可交互时间。`SlidingPuzzleProfile` 管理三个自由尺寸槽和一个闯关槽；完成关卡按连续前缀保存，完成当前题才解锁下一题，练习通关同样解锁。未使用撤回的胜局按自由尺寸或固定题分别维护最少步数与最快用时两个真实元组，同值分别以用时或步数判定；`ResultRecorded` 防止切页、保存或恢复时重复结算。

`SlidingPuzzlePage` 负责自由／选关／对局／弹窗呈现及宿主生命周期接线。`SlidingPuzzlePointer` 在同一 pointer-up 路径仲裁单指点击和向空格滑动，多指、取消、后台、重排和弹窗都会取消旧输入。`SlidingPuzzleBoardView` 只绘制与动画，不改变规则状态；数字块样式不因已经归位而变成不可移动。页面延续公共纸色、字体、Home／Book／Settings 与声音、触感设置。

`SlidingPuzzleSaveCodec` 和 `SlidingPuzzleSaveStore` 独占 `sliding-puzzle-v1.json/.bak/.tmp`，校验 schema 1、`saveKind=sliding-puzzle`、内容版本、严格 JSON 字段和类型、全部槽位的完整历史重放、关卡身份、计时、连续解锁与成绩一致性。文件上限 2 MiB、深度 12，每局累计操作安全上限 100,000；达到上限保留历史并提示重玩或换题。写入先刷盘临时文件再原子替换，仅有效主档更新备份，损坏文件归档；失败保留内存对局并显示未保存提示。规则与真实存储测试入口为 `scripts/test-sliding-puzzle.sh` 和 `scripts/test-sliding-puzzle-persistence.sh`；Unity UI 与设备执行结果应另行记录。完整契约见[数字华容道玩法与接入](sliding-puzzle-game.md)，问题复盘与维护检查表见[开发指南](sliding-puzzle-development-guide.md)。

## 俄罗斯方块的独立边界

`TetrisGame` 独占 10×22 棋盘（顶部两行为隐藏区）、活动块、七袋/RNG、Next 3、Hold、Ghost 碰撞、SRS、计分与规则时间。每步为 1/60 秒，自然重力以整数 tick 表示：`round(60 × max(0.2, 0.85^(等级−1)))`，半 tick 向上取整，第 11 级起为 12 tick；每累计消除 10 行升一级。软降使用独立的 3 tick 计时并清零自然重力计时，每实际下降一格加 1 分；硬降每格 2 分且立即锁定。单/双/三/四行按消行前等级乘 100/300/500/800，不计 T-spin、Mini、Combo、B2B 或全清奖励。

首次触地启动 30 tick 锁定期。成功横移或非 O 旋转最多重置 15 次，失败操作、离地、向下移动和踢地均不补充预算；离地后计时继续。到期在空中时不悬空锁定，也不能恢复计时，下次接地立即锁定。落锁先同时消行、计分，再检查隐藏区残留；新块和 Hold 换入恢复出生位置与新预算。规则版本、完整出生几何和双向踢墙表见[Core 规则说明](../Assets/Scripts/Core/Tetris/README.md)，不宣称完整复刻官方 Guideline。

`TetrisSession` 管理准备、运行、暂停、三秒继续倒计时和终局，使用固定步累积器；单帧间隔超过 0.25 秒时暂停，不补跑后台时间。`TetrisInput` 先归并整帧触点，再仲裁最多两个独立动作 owner；第三触点或取消使本轮输入失效，全部释放后才重新获取。左右后按优先，同帧冲突不横移，首次延迟 180 ms、重复间隔 60 ms 按规则步消费。离散命令绑定 `PieceSerial`，换块后丢弃旧指令、重置横移重复计时，并阻止仍按住的软降影响新块。`TetrisTouchInput` 负责真实射线命中、触摸/鼠标/键盘适配，滑入按钮不能开启动作。

`TetrisPage` 拥有保存调度、前台门禁、共享设置/反馈回调和页面状态；`TetrisView`、`TetrisBoardView` 只投影模型与消行闪光。页面在首次进入时由 `AppController` 延迟构造，构造和进入都使用 `SafeDesignFrame.WidthOnly=true`；`TetrisLayout` 以实际安全区根节点计算完整 10×20 正方格棋盘，预留 Hold/Next、导航和两行操作区。公共宿主只处理一次系统安全区，不新增相机、方向切换或专注模式。离页、弹窗、失焦、后台、尺寸变化和禁用都会暂停并清理输入；续局显示三秒倒计时，帮助/设置关闭后仍保持暂停。宿主分发路由、保存与前台状态，并通过 `SetHostSaveWarning` 转交公共设置的保存错误。

`TetrisSaveCodec` 独立保存 schema 1、`gameId=tetris`、规则版本 1，使用严格 JSON 语法与 Newtonsoft token 校验，限制 128 KiB / 深度 8。根字段为 `game`、`bestScore` 和 `resultRecorded` 等固定字段；`game: null` 是尚未开始的有意状态，预览不产生已开始对局。非空游戏保存 220 格、活动块类型/方向/坐标、Next 队列、七袋剩余顺序与 RNG、Hold/可用状态、分数/行数、重力/软降/锁定 tick、锁定重置次数与是否触地、终局、有效游戏 tick 和方块身份。等级从行数派生；暂停、倒计时、真实触点、按键持有、动画和后台时长不落盘。恢复非终局时明确暂停；规则快照进出均深复制，校验局部状态一致性，不把它称为完整历史可达性证明。

`TetrisSaveStore` 只访问 `tetris-v1.json/.bak/.tmp` 及明确确认后的损坏归档。主档损坏时可恢复合法备份；主备任一不支持的版本或 I/O 错误均禁止写入。每次保存前及临时文件 flush 后重新读取主备，避免合法主档轮换掉未来版本备份；只有合法主档可更新备份，损坏主档不会覆盖最后合法备份。主备均不可恢复时，需明确确认并先归档损坏文件；不支持版本不提供破坏性重置。页面以 dirty 与 session revision 去重，运行期间每 1 秒尝试检查点，开始、锁定、Hold、终局及生命周期边界立即补写；写失败保留内存局与错误提示。系统强杀可能退回最后成功检查点。

独立检查入口为 `scripts/test-tetris.sh`、`scripts/test-tetris-input.sh`、`scripts/test-tetris-persistence.sh`、`scripts/test-tetris-layout.sh` 和 `scripts/test-tetris-ui.sh`。`scripts/build-tetris-validation.sh` 动态读取 `ProjectBuild.Version`，生成 `XanaduYonder-<版本>-tetris-validation.apk`，包名为 `com.duanyao.xanaduyonder.tetristest`；使用工作树内 Gradle 目录与独立 ADB 端口，Unity 检查和构建串行。入口存在不等于检查通过，当前结果见[验证记录](verification-tetris.md)，实际 UGUI 图集见[Unity 页面](prototypes/tetris/unity.html)，原始[研究原型](prototypes/tetris/README.md)单独保留。

## 验证层次

Zuma 的纯规则由 `ZumaGame` 拥有，`ZumaPage` 调度导航、输入、运行与保存。`ZumaLevelCache` 保存纯路径数据，独立于可释放的视觉资源，使退出后仍能校验和重试保存。`ZumaSaveStore` 独占 `zuma-v1.json/.bak/.tmp`，未知版本及无法可靠识别的超限文件受写保护。成绩提交和结果确认分别持久化，声音/触感只通过宿主回调写入原公共设置。

Zuma 失焦/后台时取消触摸、冻结模拟并同步保存，回前台显示暂停。有效发射、换球、导航及每 2 秒运行周期保存；失败保留 dirty 内存并重试。新测试入口为 `scripts/test-zuma.sh`、`scripts/test-zuma-input.sh`、`scripts/test-zuma-persistence.sh` 和 `python3 scripts/test-zuma-assets.py`。

小游戏切换避免额外加载画面：Dino直接显示正式方向卡，旋转期间保留旧页并冻结交互；Zuma通过PresentationReady在目标完整画面就绪后交接宿主Canvas，退出保留旧图直到返回竖屏。宿主等待时关闭触摸及键盘交互，退出时取消缓存的按钮按压。Zuma只在自身进入/退出请求方向，非活动状态不修改其他游戏的方向。`scripts/test-zuma-navigation.sh`覆盖画面交接、取消、加载错误、方向归属及残留输入。

`scripts/test-core.sh`、`scripts/test-input.sh`、`scripts/test-persistence.sh` 编译同一份生产 C# 源码；持久化测试在真实临时目录执行，使用与 Unity 包对应的 Newtonsoft.Json 13.0.2。Unity 内还执行同一组存档检查。跳一跳另有 `scripts/test-jump.sh` 和 `scripts/test-jump-persistence.sh`；旸了个旸另有 `scripts/test-sheep.sh` 和 `scripts/test-sheep-persistence.sh`，覆盖同一份生产规则与存档代码。测试中的生成解法通过真实 `SheepGame.Pick` 重放，检查遮挡与卡槽容量约束，而不只检查牌数是否为 3 的倍数。Android 真机验证负责触摸分发、滚动、图形、IL2CPP、文件系统和应用生命周期的最终集成；源码审查和独立测试不代表设备验收已完成。

当前旸了个旸采用 schema 2；移出/撤回/洗牌默认上限为 2/3/1，设置支持 0..99，已有对局保持开局上限及剩余次数，复活每局一次。无尽按消除张数累计计分，换波不补道具或复活。几何仍支持旧布局 0..2，新挑战与无尽只生成 3..14 并排除上一布局。布局、会话和难度分别通过 `scripts/test-sheep-layouts.sh`、`scripts/test-sheep-session.sh`、`scripts/test-sheep-difficulty.sh` 验证；难度评估不读取生成解法，模拟完成率不代表真人胜率。

Dino的 `scripts/test-dino.sh` 编译生产规则与碰撞代码，`scripts/test-dino-session.sh` 检查输入 owner 和时钟，`scripts/test-dino-persistence.sh` 检查真实 JSON 解析与临时目录读写。这些入口分别验证规则、输入辅助模型和文件协议；实际 UGUI 事件分发、方向切换、音频、布局及 Android 生命周期仍需 Unity／设备集成检查，测试脚本或 APK 的存在不代表对应检查已经通过。

## 数独的独立边界

`SudokuGame` 拥有正式数字、候选、撤回、错误与提示配额；`SudokuControls` 将普通/快速和正式/铅笔四种输入模式映射成规则操作。`SudokuSession` 拥有暂停、计时和已消耗次数的帮助，导出时带上本局产生的完成记录；`SudokuProfile` 合并全局完成记录并管理每个难度的一场未完成对局。`SudokuPage` 负责 Unity 呈现、输入和异步请求生命周期。

内置题库有四档各 500 道题，题面与唯一答案固定版本。答案计算、唯一性搜索、逻辑难度评级和完整提示证据重放在开发机完成。客户端启动只检查资源 SHA-256、题面与答案一致性、答案行列宫合法性；填写时直接比对内置答案。题库导入与校验见[内容管线](sudoku-content.md)。

提示从当前正确盘面重新构建候选，在后台线程中进行一步逻辑推导，有取消检查和 200ms 预算。无支持技巧或超预算时明确提供直接揭晓。主线程只接受仍属于当前会话、请求、盘面 revision 且在前台未暂停的结果，并在展示时扣除一次配额；过期、取消和计算失败不扣次。帮助与扣次同次保存，重看同一帮助不重复扣次，任何盘面变化令其失效。

`sudoku-v2.json` 按难度保留最多一场未完成对局及全局完成记录；仅在新版主档和备份均不存在时迁移 `sudoku-v1.json`，保留旧文件，已有新版存档时不回退到旧版进度。数独存档单独校验所有 JSON token、候选、合法动作历史、累计错误/提示、关卡 ID 和终局一致性，以临时文件 flush 后原子替换主档。其他游戏的协议未改动。测试入口分别检查规则、真实文件持久化、会话生命周期、四档存档迁移、关卡选择策略和完整题库证明，Android 验证范围记录在[初版数独验证](verification-sudoku.md)及[本次修订验证](verification-sudoku-refinement.md)。


## 10 五子棋的独立边界

`Core/Gomoku/GomokuGame` 拥有 225 格棋盘和落子历史，四向连续五子或更多即胜，无禁手；无胜者且棋盘满为和棋。历史重放拒绝越界、重复和终局后的继续落子。对外棋盘、历史和胜利连线均防御性复制。坐标 A–O 从左向右，1–15 从下向上，H8 为中心。

`GomokuAi` 是原创离线 C# 搜索：全盘即时胜负扫描，邻域候选和棋形排序，迭代加深 Negamax / alpha-beta、定长置换表；困难加入有界连续冲四证明。简单、普通、困难分别采用 100 / 450 / 1200ms 目标预算，迭代深度目标 2 / 4 / 8，强制防守叶延伸另受 24 层及共享预算限制。预算耗尽返回已完成深度的结果或合法兜底点，取消则抛出取消异常。分支裁剪和有限搜索不保证最优或必胜，时间目标不等于所有设备上的精确耗时。

`GomokuSession` 拥有预选、确认、回合、暂停及撤销策略。人机撤回上次人类落子及其后的电脑回复，人类执白时保留电脑开局；双人由页面取得对方确认后撤回一手。AI 请求绑定会话对象、SessionId、revision 和 generation；同一请求只可接受一次。页面在后台线程仅传入纯规则副本，主线程接受结果。弹窗、设置、悔棋、换模式、新局、离开、失焦或禁用都会撤销请求，且不阻塞主线程等待搜索线程。

`GomokuBoardGraphic` 用单个 UGUI 网格绘制棋线、棋子、预选、末手点和胜利线，四边坐标由统一字体呈现。`GomokuInput` 验证从棋盘开始的完整单指点击，拖动、多指、取消及跨弹窗旧手势不提交预选。`GomokuPage` 复用 Home / Book / Settings、公共音效与触感设置，采用常规布局，无全屏模式。

`gomoku-v1.json` 及 `.bak/.tmp` 独立保存两种模式各一局和新局偏好；32 KiB、深度 8 上限，严格检查字段、JSON token、会话身份与完整合法历史。写入临时文件并 flush 后原子替换，只有有效主档可以成为备份。主档损坏可恢复有效备份，两份都损坏时必须确认新局才能覆盖。恢复局明确暂停，终局保留只读结果，预选和后台任务不落盘。保存失败显示可重试入口，返回大厅时提示尚未保存的风险。


## Flappy Bird

- `Core/FlappyBird`：固定 60Hz 的原生 C# 规则；圆形鸟体与管身/端帽扫掠碰撞按时序结算。场地始终 360×600，UGUI 仅等比容纳。五档管道高度仅生成经构造证书验证的同高/相邻 13 条连接；证书及连续路径边界见 `Tests/FlappyBird/README.md`。
- `FlappySession`：准备、运行、死亡、结算、暂停、三秒倒数；超过 100ms 的帧触发暂停；退出或进程重启不恢复局面。结果显示 0.35 秒后才可重开。
- `Runtime/FlappyBird`：独立 UGUI 页面、单一 EventSystem 指针入口、画面/合成音效和纪录存储。场地与导航共享触点所有权；触摸释放不提交操作。公共设置由 AppController 提供，页面不复制声音/触感字段。
- `FlappySaveStore`：真实 Newtonsoft 严格解析独立 `flappy-bird-v1.json`，仅 schema/gameId/十进制字符串 bestScore；临时文件 flush 后原子替换，保存合法备份。页面区分内存最高分与已落盘分数，失败重试不改变场地尺寸。
- `AppController`：第 16 张卡片（合并最新 master 后），延迟建立页面，统一 Back/进入其他游戏/后台/焦点/设置保存；大厅显示真实最高纪录与待保存状态。构造大厅只读取已加载的数据，UI 夹具不访问正式玩家存档。


## 飞机大战的独立边界

`Core/AircraftFire/AircraftGame` 独占飞机、敌机、弹体、补给、碰撞、分数、生命与模式进度，固定 120 Hz 推进。场地宽 640 设计单位，高度由独立页面映射；纯 C# 不依赖 Unity、原 APK 或网络。经典模式分普通／疯狂，闯关模式按恢复的七关参数生成敌机与 Boss。原生双发保留为一枚 96×28、伤害 1 的宽弹体；Boss 计分修正、一次免费复活及普通损命后的 3 秒保护与原版差异在[参考记录](aircraft-fire-reference.md)单列说明。

`AircraftFirePage` 负责拖动输入、页面前台与弹窗门禁、暂停/继续、规则推进和成绩保存；`AircraftScene` 与 `AircraftAudio` 只呈现模型、爆炸和原游戏音效。`AppController.AircraftFire` 延迟构造独立全屏根节点并接入大厅第 20 张卡片、公共设置、返回、后台与销毁。触摸位移移动飞机，松手不提交额外操作；多指、弹窗、离页和后台取消旧触点。公共声音／触感通过宿主读取，不复制偏好字段。APK 的广告、购买、账户、通知和联网服务均不接入。

`AircraftFireSaveCodec` 仅处理 `aircraft-fire-v1.json`：精确字段为整数 `schemaVersion=1`、字符串 `gameId="aircraft-fire"`、十进制字符串 `classicBestScore`／`crazyBestScore`／`levelBestScore`，以及整数 `highestStage`。分数范围为非负 Int64；最高关卡 0 表示尚无闯关纪录，实际到达为 1–7。`BestScore` 在内存中由三个模式最大值派生，不重复存储。缺失／未知／重复字段、null、错误类型、负数、溢出、非法关卡及超过 4 KiB 的记录均拒绝。对局、触点、动画与公共设置不落入该文件。

`AircraftFireSaveStore.Load` 仅读取主档与 `.bak`，按每个模式分数和关卡分别合并最大值，不在加载时修盘。`TrySave` 拒绝任一字段倒退，将之前主备与已知纪录的分字段最大值先原子写入备份，再通过已 flush 的独立临时文件替换主档；损坏内容不成为备份。主备均不可读时保留文件，0 分默认值不能直接覆盖未知纪录，新的正分成绩可以开始新纪录。页面在成绩变化后标记 dirty，运行期间每 2 秒尝试保存，并在暂停、帮助／设置、离页、后台／失焦、结果显示与销毁边界补写；失败保留内存纪录与重试提示。主动离开或进程重启后重新开始战场。

资源仅包含恢复的游戏图像、原应用图标、标题及五个 MP3，逐文件散列和来源见[资源清单](aircraft-fire-assets.json)。`scripts/test-aircraft-fire.sh` 检查生产规则，`scripts/test-aircraft-fire-persistence.sh` 检查真实 JSON 与临时目录主备恢复。源码、资源检查与独立测试不代表 Unity、APK 或真机验证已通过。

## 赵云与阿斗的独立边界

`AppController.ZhaoyunAdou` 延迟创建 `ZhaoyunAdouLauncher`，Android 由 JNI 调用专用 `ZhaoyunAdouBridge`，iOS 交给共用 WKWebView 宿主。Unity 只拥有大厅路由、声音总开关与外部游戏互斥；`AppController.ExternalGames` 在稳定大厅根节点加输入锁，四款网页游戏共用门禁，任一旧回调不能解锁仍运行的另一个外部游戏。

`ZhaoyunAdouActivity` 使用系统 WebView 执行原 Laya 客户端，直接全屏、不为边缘手势增加留白。原生层管理资源白名单、焦点与前后台、两秒内两次系统返回。APK assets 映射至固定 HTTPS origin，拒绝任何网络回退、外部导航和权限请求，不向 JS 注册原生能力。页面先完成保存/暂停/静音握手，宿主再冻结 WebView；代次校验丢弃旧页面或旧焦点的回调。

`ThirdParty/ZhaoyunAdouContent` 中的适配代码拥有离线业务规则。上游资源和 bundle 固定 SHA；构建仅导出必要原类并在初始化前安装适配，不交付解混淆副本。普通经济与 AI 仍由原引擎执行；仅取消广告、体力和功能跨天等待，保留真实日期、段位/碎片门槛及每日奖励。首次四类武器和领取标志、每日段位金币和领取标志分别经单次存档写入并读回核验，失败不能先标记成功。

独立 origin `https://zhaoyun-adou.xanadu.invalid/` 下的 `xanadu.zhaoyun-adou.player.v1` 保存长期进度。损坏 JSON 保留原值并显示错误。后台恢复战斗需点击继续；退出按原退出结算语义执行一次，返回大厅或进程回收后只恢复主菜单及长期进度。内容、原生 AAR 与最终 APK 均校验完整输入指纹；实际验证范围见[离线接入记录](verification-zhaoyun-adou.md)。

## 本轮交互与存档扩展

`ResultPresentation` / `ResultPresentationState` 仅负责终局等待、查看局面和重新打开结算，不拥有计分、暂停或通用弹窗。当前仅由数独、扫雷、推箱子、五子棋、2048、合成大西瓜、俄罗斯方块、贪吃蛇和 Dino 显式接入；不自动扩散到其他原生玩法或外部容器。各页面显式传入本局身份与可展示条件，先冻结游戏并完成原有成绩落盘；重开与离开清理瞬时状态。

成语保存可选布尔 `fixedLocalActionSides`：旧档缺字段默认为 true，显式 null 和非布尔拒绝。俄罗斯方块方向/旋转换边为独立偏好，不改活动方块和规则。贪吃蛇旧档缺少吃食物停帧偏好时默认为 false，模拟与插值共同冻结一个前台帧。

连连看继续使用 `link-match-v2.json`：根对象新增类别位掩码 `selectedCategories`，每个对局新增稳定资源名 `patternIds`。旧档缺字段时分别使用全部类别和旧图案顺序；显式错误值拒绝。新开局从所选类别取足关卡要求的图案，独立随机流不影响牌阵/洗牌 RNG。续局只读已保存映射；选定图案不足时不替换已有对局，回到选关页提示增加类别。

黄金矿工每个 run 明确保存 balanceProfile；Source 5 保留经典目标、矿值、重量、袋子和商店数据，以独立 catalog 版本区分旧源坐标与新原生布局，不携带经典 UI。v1-v4 历史挑战保留已接受曲线、矿值、库存与价格到挑战结束，旧 Classic 4 不能被重新解释为 Source 5。旧 Source 运行中已到顶的 pending 奖励在恢复后首个模拟步只交付一次，已经结算的历史结果不追溯改账。详细参数与证据见[源战役迁移](gold-miner/source-campaign-migration.md)与[本轮说明](gameplay-polish.md)。

## Q版泡泡堂的独立边界

`AppController.BombIt` 只拥有大厅入口与外部游戏互斥；`BombItLauncher` 路由到 Android 的独立 `BombItActivity` 或 iOS 共用 WKWebView 宿主。原版 AVM1 规则、CPU、碰撞和关卡继续由 SWF 拥有，Ruffle 负责执行。手机适配仅添加摇杆／方向键、布局、焦点、暂停和退出握手，不重新实现规则。`controls.js` 用独立 localStorage 字段 `xanaduyonder.bomb-it.controls.v1` 保存控制样式（只接受 joystick／dpad），缺失或无效时使用摇杆；不改变原版 SharedObject。设置弹层由 `host.js` 管理，与原有暂停状态叠加，切换控制方式先释放全部旧触点。

`ThirdParty/BombItContent/sanitizer` 按 SWF 标签移除广告 SDK，保留其他标签原字节并锁定输入散列；`scripts/bomb-it/build-content.py` 生成 Android／iOS 共用清单。Android 使用固定 `https://bomb-it.xanaduyonder.invalid/`，iOS 使用独立端口 `24684`；资源出口只接受清单中的本地文件。`BombItHost`／`BombItNative` 负责 host state、输入释放与退出确认。原版 SharedObject 只保留游戏自身写入的数据，不承诺保存进行中的对局。详见[接入记录](bomb-it.md)。

## iOS 网页游戏宿主

`Assets/Plugins/iOS` 的 WKWebView 宿主拥有打开、方向、安全区、前后台、退出确认和资源服务。资源位于 `Data/Raw/web-games/{game}/`，每款游戏绑定固定 loopback 端口；只服务清单中通过大小／SHA-256 校验的离线资源，禁止外部导航与网络回退。使用持久化 `WKWebsiteDataStore`，不在退出时清空网页数据。

游戏协议保留在对应内容适配器：赵云使用 configure／setActive／exit／status；割绳子同步读写存档，native 写入完成才返回成功；只有一道门和 Q版泡泡堂使用各自的 host state 与 exit-ready／exit-error 握手。页面销毁、旧回调和后台恢复由会话代次隔离。游戏保存失败时保留页面和错误提示，不能把关闭 WebView 当作成功保存。Android 各自 Activity 继续拥有原有平台生命周期。

游戏精简阶段的构建与设备记录保存在 [iOS 网页适配报告](verification-ios-web-games.md)。现行平台内容见[构建清单](building.md#平台内容)。
