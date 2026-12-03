# 新玩法接入与共用组件

新增游戏时，入口、菜单、系统返回和写盘分别接到下表的实现。游戏页面负责何时暂停、哪一步改变对局，以及返回后是否需要继续。这里列出的组件均有现成调用方，可以对照源码接入。

| 需要复用的行为 | 接入点 | 可参照的实际用法 |
| --- | --- | --- |
| 一份入口支持三种大厅布局 | 在[大厅目录](../Assets/Scripts/Runtime/Lobby/AppController.Lobby.cs)配置稳定 ID、分类、纪录和进入回调，由 [LobbyView](../Assets/Scripts/Runtime/Lobby/LobbyView.cs)显示 | 2048 启动时恢复对局，用 `SetRecord` 更新纪录。抓大鹅在首次进入时创建页面 |
| [页面左右边线](game-page-layout.md)、大厅、说明、设置和返回按钮 | [UiFactory.NavigationButton](../Assets/Scripts/Runtime/UiFactory.cs) 提供图标按钮，[GameNavigationLayout](../Assets/Scripts/Runtime/Navigation/GameNavigationLayout.cs) 计算位置 | [推箱子顶栏](../Assets/Scripts/Runtime/Sokoban/SokobanPage.Layout.cs)只复用位置，沿用页面的点击热区 |
| 对话框与底部设置面板 | [宿主弹窗](../Assets/Scripts/Runtime/App/AppController.Dialogs.cs)提供居中框和底部面板。自有画布复用 [DialogUi.ModalOverlay](../Assets/Scripts/Runtime/Navigation/DialogUi.cs) 管理蒙层和焦点 | [抓大鹅设置](../Assets/Scripts/Runtime/App/AppController.BakeryBasket.cs)按分组展示主题与开关。[声音与触感说明](../Assets/Scripts/Runtime/App/AppController.FeedbackHelp.cs)直接排入大厅设置 |
| 面板形状与安全区 | [DialogCorners](../Assets/Scripts/Runtime/Navigation/DialogCorners.cs)提供面板、按钮与开关圆角。[DialogSheetLayout.Attach](../Assets/Scripts/Runtime/Navigation/DialogSheetLayout.cs)将贴底外观与安全内容区分开布局 | [大厅展示方式](../Assets/Scripts/Runtime/Lobby/LobbyView.cs)使用自己的 390 宽坐标，与 720 宽宿主共用圆角比例和贴底规则 |
| 主次按钮、布尔与互斥选择 | [DialogUi](../Assets/Scripts/Runtime/Navigation/DialogUi.cs) 提供 `ActionButton`、`Disclosure`、`SwitchRow`、`FeedbackSwitches` 和 `ScrollText`，短互斥项用 [DialogChoices.Create](../Assets/Scripts/Runtime/Navigation/DialogChoices.cs) | `Disclosure(..., description: ...)` 将入口名称与说明排在同一点击区域内并对齐。`FeedbackSwitches` 将共用声音与触感并排，每个格子各自响应整格点击并即时写入。带「保存」与「取消」的设置先更新本页草稿 |
| 暂停、确认和结算的同组动作 | 通过 `DialogActionGroup.Add` 添加文案和回调，操作组统一宽高、文字位置和间距。[操作组](../Assets/Scripts/Runtime/Navigation/DialogActionGroup.cs) | 飞机大战由对局决定是否展示复活，剩下的操作自动补位。[飞机大战结算](../Assets/Scripts/Runtime/AircraftFire/AircraftFirePage.Dialogs.cs) |
| 成绩、历史纪录与规则说明 | `DialogMetricTable.Add` 接收项目名、数值。用 `FitCard` 排列成绩、说明和下方操作，直接置于左对齐标题下的表格沿用标题两侧边线。[成绩表](../Assets/Scripts/Runtime/Navigation/DialogMetricTable.cs) | 贪吃蛇在经典与闯关模式分别提供得分、果实、时间等内容。[暂停与结算](../Assets/Scripts/Runtime/Snake/SnakePage.Dialogs.cs) |
| 结算后查看原局面 | [ResultPresentation](../Assets/Scripts/Runtime/ResultPresentation.cs) 管理等待、回看与重新打开，页面提供局面身份和可展示条件 | [五子棋](../Assets/Scripts/Runtime/Gomoku/GomokuPage.Dialogs.cs)使用自己的结算动作。先冻结并保存结果，再允许回看 |
| 声音、触感与基础图形 | 复用 [GameFeedback](../Assets/Scripts/Runtime/GameFeedback.cs)、[PlatformHaptics](../Assets/Scripts/Runtime/Platform/PlatformHaptics.cs) 和 [UiFactory](../Assets/Scripts/Runtime/UiFactory.cs) 的字体、圆片及圆角精灵 | 2048 合并与 Dino 碰撞各自在自己的事件上触发反馈。原作人物、图集和许可随玩法管理 |
| 前后台与系统返回 | 通过[生命周期](../Assets/Scripts/Runtime/App/AppController.Lifecycle.cs)和[系统返回](../Assets/Scripts/Runtime/App/AppController.SystemBack.cs)接入宿主 | 成语、飞花令区分中文输入法造成的短时失焦与应用进入后台。横屏游戏在自己的退出回调恢复方向 |
| 校验后原子写盘 | 兼容相同备份规则的存储类调用 [AtomicSaveFile.Write](../Assets/Scripts/Runtime/AtomicSaveFile.cs) | [宿主](../Assets/Scripts/Runtime/LocalSaveStore.cs)、[跳一跳](../Assets/Scripts/Runtime/Jump/JumpSaveStore.cs)、[合成大西瓜](../Assets/Scripts/Runtime/Watermelon/WatermelonSaveStore.cs)和[欢乐球球](../Assets/Scripts/Runtime/HappyBall/HappyBallSaveStore.cs)已接入 |
| 离线网页菜单 | 在适配器的阻断层使用 [dialogs.css](../ThirdParty/WebGameUI/dialogs.css)。按钮使用 `.xy-primary`、`.xy-secondary`，开关提供可读名称和当前状态 | [只有一道门](../ThirdParty/LevelDevil/adapter/menu.js)在正在写入时禁用开关，并用宿主返回的状态刷新。各游戏继续通过自己的 WebView 协议暂停和恢复 |

## 示例一：设置里的数量显示

抓大鹅在同一张底部面板中依次展示「数量显示」「3D 主题」「声音与触感」。使用 [DialogSheetSections](../Assets/Scripts/Runtime/Navigation/DialogSheetSections.cs) 放置标题和对应控件，每一项按前一项的实际高度向下排。全部控件创建完成后调用 `Finish()`，短屏自动启用纵向滚动。

```csharp
var panel = CreateSheet("设置", 440);
var sections = new DialogSheetSections(panel);
sections.Heading("数量显示");
sections.Switch("篮中剩余数量", bakeryPreferences.ShowRemaining, value =>
{
    bakeryPreferences.ShowRemaining = value;
    SaveBakeryDisplay();
});
AddFeedbackControls(panel, sections);
sections.Action("完成", dismissModal, true);
sections.Finish();
```

`CreateSheet` 返回整张面板的安全内容区。自有画布使用 `DialogSheetLayout.Create`，传入蒙层、尺寸和安全关闭回调。各分组复用同一份草稿和内容节点。修改某一项时只刷新对应值。各类控件的半径和真机边缘检查见[弹窗规范](dialogs.md#圆角与屏幕边缘)。

独立的玩法说明、历史成绩、图鉴、回顾以及普通结算使用 `DialogSheetLayout`。按组构建的新面板使用 `Create` 和 `DialogSheetSections`。带图解、实时成绩或已有布局的内容可以调用 `Present(panel)`，由公共表面处理圆角、安全区、滚动和动画，内容继续持有数据、尺寸和按钮回调。宽幅横屏图解可传入 `wide: true`。宿主的文字阅读入口使用 `ShowInformation`。设置内的规则、解释及展开操作直接挂在当前分组。各角色的形态及返回目的地见[逐窗清册](dialog-inventory.md)。

面板外点击、完成和系统返回按当前业务的保存或取消语义关闭整张面板，退场后恢复来源页面。切换到后台或销毁页面时，宿主立即清理面板及其回调。玩法有自己的画布时，先取消当前连续输入，再调用 `DialogUi.ModalOverlay`。组件负责蒙层与背景按钮焦点。自绘对话框通过 `DialogOutsideTap.Bind` 绑定取消、返回或回看，并通过 `DialogOutsideTap.Protect` 保护面板空白。页面负责时钟、草稿、对局与关闭回调。

## 示例二：保存一次操作

先由业务编解码器校验并生成二进制存档数据，再调用 `AtomicSaveFile.Write(path, encoded, canBackUp)`。`canBackUp` 使用该玩法自己的读取规则，验证给定的主档或备份能否恢复。组件在同一进程内串行完成临时文件写入、刷新和替换。第一份有效存档成为主档，下一次成功写入能保留上一份有效主档。当主档内容与待提交内容完全一致且备份可恢复时，本次保存成功，两个文件都无需改写。连续退后台仍能恢复上一个不同的进度。备份缺失或损坏时，下一次保存会从有效主档补齐备份。损坏主档被替换时，最近的有效备份得以保留。[宿主写入与回读](../Assets/Scripts/Runtime/LocalSaveStore.cs)

2048 一次有效移动或共用偏好改动只写宿主档。离开或进入后台时，宿主通知当前玩法处理自己的检查点，另行重试已失败且允许写入的存档。各模块保留各自的文件名、版本、坏档恢复、错误提示和重试入口。飞花令另外管理诗词收藏，网页反馈偏好在宿主写盘成功后才确认收到。[各玩法存档契约](architecture.md#玩法模块与存储) · [网页偏好交接](../Assets/Scripts/Runtime/App/AppController.WebGamePreferences.cs)

## 新玩法的首次进入与菜单焦点

大厅预览只读取摘要。实际页面按需创建，在完成初始化后登记路由。独立相机、物理场景或运行时纹理的创建可能晚于根节点。玩法负责在这些对象成功构建后交出页面，失败时释放已分配的对象，保留上一次存档，并让玩家能从大厅再次进入。[共享进入与返回](../Assets/Scripts/Runtime/App/AppController.Navigation.cs) · [目录和职责](architecture.md)

普通按钮和开关通过统一的前景菜单提供键盘与系统读屏支持。自绘按钮使用 `MenuAccessibilityDetails.Set` 给出名称、补充信息与选中状态，放大字号后从第一项到最后一项核对，操作行需能滚入屏幕。完整接入和回归步骤见[输入反馈与菜单可访问性](input-accessibility.md)。

## 如何验证接入

| 改动 | 可复跑的检查 | 核对的结果 |
| --- | --- | --- |
| 入口、顶栏或返回 | `python3 scripts/test.py lobby-design minigame-ui` | 三种大厅视图使用同一 ID，关闭弹窗后焦点和操作权回到来源 |
| 贴底与手势区 | [面板几何检查](../Assets/Editor/DialogSheetGeometryChecks.cs)，随 `minigame-ui` 执行 | 验证带底部手势区、零底部 inset、横屏侧边挖孔，以及缩放旋转后的独立画布。真机另查屏幕两下角的实际显示和底部按钮触点 |
| 共用存盘 | `python3 scripts/test.py persistence jump-persistence watermelon-persistence happy-ball-persistence host-save-isolation` | 校验失败、备份恢复、写盘失败后的重试以及一次滑动对其他存档的隔离 |
| 棋盘上的弹窗 | `python3 scripts/test.py classic-boards-ui snake-ui tetris-ui` | 蒙层拦截对被盖住控件的点击和确认输入。俄罗斯方块的准备页仍可使用放在面板前方的顶栏，游戏恢复后可继续操作 |
| 网页资源和原生桥 | `python3 scripts/test.py --group platform` | 打包输入、离线清单和宿主协议。菜单视觉和手势还需在相应网页或设备上运行 |
| 文档索引和示例路径 | `python3 scripts/test.py doc-links` | 仓内链接、图片及标题定位能从当前 checkout 打开 |

全部后台套件、平台构建和实机检查的边界见[开发指南](development.md#按模块选择验证)和[构建指南](building.md)。
