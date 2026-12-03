# 系统返回与大厅导航

## 2026-12-02 返回路径

从数独第一关连续发送三次 Android 系统返回，旧版的第一张实帧和第二张实帧都停留在选关页，第三张才出现有 29 款游戏的大厅。进入选关后显示的“继续 · 第 1 关”仍能打开之前的对局。第一次返回已经带玩家离开棋盘，宿主当时却清除了这次返回的计数。

| 起点 | 第一次系统返回 | 下一步 |
| --- | --- | --- |
| 数独、扫雷、华容道闯关、推箱子、连连看对局 | 保存原局，回到本游戏入口或选关，同时显示“再按一次返回大厅” | 2 秒内再返回即到大厅。重新点进游戏、失焦、切后台或换游戏后重新计数 |
| 欢乐球球、贪吃蛇、飞机大战、祖玛进行中 | 暂停并提示再按一次 | 2 秒内再返回即到大厅。使用界面的“继续”可以留在游戏 |
| 连连看暂停 | 返回选关，保留本次尝试 | 2 秒内再返回即到大厅 |
| Flappy Bird 有进行中的对局或待保存纪录、小恐龙进行中的对局 | 显示本游戏已有的离开确认，说明结束对局的后果 | 点“返回大厅”执行，点蒙层或系统返回取消。小恐龙先写入未保存的纪录或游玩方向，成功后才转屏 |
| 黄金矿工对局或商店 | 显示“返回大厅？” | 确认后先保存，成功才离开。保存失败保留重试，取消可回原局或原商店 |
| 显式帮助、历史、设置、输入法、棋类教程与复盘、扫雷全图和全屏 | 关闭最上层或返回来源 | 恢复当前内容后，后续返回按该游戏的入口逻辑处理 |
| 大厅 | 显示“退出应用？” | 再按返回或点蒙层取消，点“退出”离开应用 |

四款经典棋与五子棋从正常对局走双按离开；有未保存错误时仍走各自的保存或重试确认。2048、跳一跳、羊了个羊、合成大西瓜和面包篮共享宿主的双按返回，公共设置和提示优先关闭。俄罗斯方块在有读档异常时先收起错误提示。成语接龙与飞花令先处理自己的阅读与输入法状态。飞花令对局先保存并回准备页，从准备页一次回大厅。

当前在架的四款网页游戏各自由原生宿主处理 Android 生命周期。Q 版泡泡堂、只有一道门、赵云与阿斗先尝试关闭网页最上层，再由各自的双按及存档回执处理退出。割绳子双按后等待保存结果，失败时留在游戏。Unity 的返回计数不会叠加在这些宿主之上。

### 验收重点

1. 从数独进入第一关，连续两次系统返回，核对选关、大厅的实帧，再进入确认可续玩。第一次后停留至少 2 秒，下一次应重新提示。第一次后手动点“继续”，重新开始一次返回对。
2. 连连看从进行中、已暂停两种状态分别返回，核对选关剩余棋子与同一尝试；继续、玩法说明、确认蒙层分别回到原状态。祖玛用游戏内暂停键和系统返回分别进入暂停，验证继续与横屏退出。
3. 在黄金矿工、Flappy Bird、小恐龙确认页分别试取消与确认。小恐龙出现「离开前保存失败」时点蒙层，核对同一局、同一得分和原先的确认页。释放存储空间后点「重试保存」，回到大厅再进入，核对最高纪录。已打开的设置、阅读、键盘和不可逆操作不应被连续返回越过。
4. 大厅按系统返回进入退出确认，取消后再次点原来的游戏卡片。

### 本轮验证记录

- 旧版 Android 36 模拟器实帧记录了数独连续三次返回的结果。第一次返回 `artifacts/validation/system-routes-20261202/android/baseline/back-1.png`、第二次返回 `artifacts/validation/system-routes-20261202/android/baseline/back-2.png`、第三次返回 `artifacts/validation/system-routes-20261202/android/baseline/back-3.png`。
- 最终签名包已覆盖安装到独立的 Android 36 模拟器。设备安装目录内的 APK 与本地产物 SHA-256 一致，值为 `4f1398f3e79a84b6c9cb7063b92c469625a22d8e703c88b76775193ff0d4d3e1`。数独第一次系统返回到选关，第二次到大厅，第三次打开退出应用确认。旧关可续玩，两秒超时、点击继续、在两次返回之间按外接方向键均会重新计数。按键后的实帧在 `artifacts/validation/system-routes-20261202/android/release/`，依次查看 `back-1.png`、`back-2.png`、`back-3.png` 和 `11-after-hardware-key.png`。
- 在同一安装包实测连连看、推箱子和扫雷，分别从棋盘按两次系统返回。首按选关或入口仍有同一局的「继续」，次按回到大厅。连连看还核对了恢复的大厅滚动位置；实帧见 `artifacts/validation/system-routes-20261202/android/release-movement/` 与 `artifacts/validation/system-routes-20261202/android/extra-fixed/`。
- 贪吃蛇从运行中的旧局按一次系统返回暂停，再按一次回到大厅。暂停实帧为 `artifacts/validation/system-routes-20261202/android/release-snake/snake-back-1.png`，大厅实帧为同目录的 `snake-back-2.png`。五款游戏的实帧索引和设备包指纹在 `artifacts/validation/system-routes-20261202/android/final-routing.txt`。
- 12 款游戏的正式返回方法与公共防误退计时器用回调替身执行，通过 52 项路径断言。覆盖读窗优先、双按、选关、暂停、结算回看、离开确认与转屏途中重复事件。返回路径记录 `artifacts/validation/system-routes-20261202/routes/execution.log`。
- 在隔离的 Unity 项目中运行连连看真实页面，通过 11,196 项断言；祖玛真实导航通过 11 个场景、104 项断言；修复存储异常后，小恐龙通过 34 个场景、755 项断言。连连看验证 `artifacts/validation/system-routes-20261202/unity/link-match-ui.txt`、祖玛验证 `artifacts/validation/system-routes-20261202/unity/ZumaNavigationChecks.log`、小恐龙验证 `artifacts/validation/system-routes-20261202/unity/DinoSaveFailureAudit.log`。
- 小恐龙用真实临时文件路径制造连续写入失败。原确认页、暂停状态、终局回看和选方向页都保留原位置。写入恢复时先从磁盘读回对应方向的最高纪录，再核对大厅或方向选择。横竖屏均检查点蒙层后原窗口、得分和模拟帧保持一致。竖屏错误窗 `artifacts/validation/system-routes-20261202/unity/return-save-failure-720-720x1320.png`、横屏错误窗 `artifacts/validation/system-routes-20261202/unity/return-save-failure-1320-1320x720.png`、实际文件写入回归 `artifacts/validation/system-routes-20261202/unity/DinoSaveFailure.log`。

## 2026-11-01 防误退版本记录

基线为远端 master `1f99287`（0.9.4），修复分支为 `p/duanyao.0516/bugfix/android-double-back`。

## 行为

- 系统返回即将离开小游戏回大厅时，首次原生 Toast“再按一次返回大厅”，间隔小于 2 秒的第二次执行退出；2 秒及以后重新提示。
- Unity 各游戏原有的关弹窗、收键盘、暂停、回选关操作仍单次生效，不计入退出确认。会直接回大厅的终局、模式选择、坏存档弹窗也要确认。正常界面按钮和大厅“退出应用”弹窗保留原行为。
- 按当前游戏区分确认状态；非退出返回、游戏切换、失焦和切后台清除状态。
- 王国保卫战的系统返回统一为上述双击回大厅，包含其帮助／设置界面；界面里的关闭按钮不变。Android 13+ 使用预测返回回调，旧返回键只按有效松手计数。正常退出走 `nativeSendQuit → love.quit → SDL_main → finish → nativeQuit → Bridge.stopped`；初始化完成前的退出请求等待既有 Lua 属性读取确认事件队列就绪。

## 根因与范围

Unity 已将系统返回送入 Escape，但部分页面及弹窗直接调用大厅回调。修复位于宿主确认状态与各游戏实际离开分支，转屏前先确认。

王国保卫战只重写旧 `onBackPressed/dispatchKeyEvent`，新系统预测返回会绕过它们。新增回调遵循 [Android 预测返回接口](https://developer.android.com/guide/navigation/custom-back/predictive-back-gesture)。未更换 Unity Activity，未修改塔防 Lua、图片、音频或关卡。

## 已执行的检查

- 纯确认状态机：12 项，覆盖首击、第二次、消费后重置、游戏隔离、1999ms／2000ms、时钟回退与重置。
- Unity 页面返回方法编排：64 项，覆盖 14 个页面的直接退出、局部返回、异步退出及错误弹窗。该检查抽取生产方法体并用替身记录副作用，不等同于完整游戏运行。
- 实际 Unity 宿主分发和生命周期：22 项，覆盖首击保留页面、第二次确认、共享弹窗、后台／失焦重置。
- 实际 Unity 启动与大厅交互：223 项通过，含真实 UGUI 拖动和按钮点击。
- KR Java Activity 事件序列：28 项，含预测返回、旧按键取消／长按、超时、生命周期和早启动退出竞态。使用 Android 替身执行真实 Activity 源码。
- KR 真实 Java／native 编译通过；62 项 JNI 签名、241 项 C++ 所需符号通过。
- 独立源码复核发现的公共终局弹窗、Gomoku 坏存档弹窗绕过问题已修复并复核关闭。

临时验证代码与证据在 `artifacts/validation/system-back*`、`artifacts/validation/android-double-back`，不加入正式源代码。此前设备验证待用户验收；2026-11-01 修复包已覆盖安装至 OPPO PKM110，手机内 APK SHA256 核对一致。用户随后确认“测试没问题了”，授权合并推送 master。

## 资源一致性

本轮 runtime AAR SHA256：`f094b3900fe7f247211c771890abf69a9708f59becf6a2c9d60d0d370dd0e669`。

塔防 `game.love` 保持已验收版本：`c600660fcf5b487eea66bf6a3cacc56a98530de6b6512696c025cc6a3ac3a046`。进入 Unity 构建前，完整内容校验门禁已通过。

## 构建产物

Release 编译和签名校验通过，正式包名 `com.duanyao.xanaduyonder`，关闭 debuggable，未添加网络权限。原生 Toast 类已确认包含在最终 DEX 中。

本地验收包：`artifacts/builds/XanaduYonder-0.9.4-back-confirmation.apk`，318,515,767 字节。SHA256：`e8b90c95bc48fea6475a53e105867c427b2b8b3428f73e707ca39485f36a5bcf`。安装包内 game.love 哈希与上述稳定内容一致，ZIP CRC 与内容检查通过。

这是基于 0.9.4 的修复验收包，已在 OPPO 上由用户验收；未创建新版本号或远端 Release。

## 合并到最新 master

合并时 master 新增 `ae1113f`（割绳子接入）。保留其大厅入口、独立运行期间的输入阻断和销毁清理；割绳子自己的 Android 双返回策略保持不变。仅统一 AppController 重叠的 Update／HandleBackCore 分支，其他已验收修复代码和游戏资源未变。

合并后重新通过 Unity 编译与 LobbyDesign 的 3817 项断言。逐文件核验：24 个非冲突修复文件与用户验收提交字节一致，55 个非冲突上游文件与 master 字节一致；独立合并审查通过。未重新生成或安装包含割绳子的合并版 APK。
