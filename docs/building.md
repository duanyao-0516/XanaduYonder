# 统一构建与平台范围

Android 与 iPhone／iPad 共用 `master` 和同一份 Unity 源码。唯一推荐的日常构建入口是 `scripts/build.sh`；必须显式选择目标平台，不根据当前电脑或 USB 手机猜测。

## 命令与产物

从仓库根目录执行：

| 目标 | 命令 | 结果 |
| --- | --- | --- |
| Android Debug | `./scripts/build.sh android` | 独立 `.debug` 包，`artifacts/builds/XanaduYonder-<version>-debug.apk` |
| Android Release | `./scripts/build.sh android --configuration release` | 正式包名及既有签名，`artifacts/builds/XanaduYonder-<version>-android-arm64.apk` |
| 构建后安装 Android | 在以上 Android 命令后加 `--install [DEVICE_SERIAL]` | 校验 APK 和已授权 ARM64 真机，再覆盖安装同包名、同签名应用 |
| iPhone／iPad | `./scripts/build.sh ios` | 过滤副本并导出 `artifacts/ios/xcode/Unity-iPhone.xcodeproj` |
| 参数帮助 | `./scripts/build.sh --help` | 无需 Unity、签名或设备即可查看用法 |

Android 的 `--configuration` 默认为 `debug`。Debug 指独立包名和本地签名，仍关闭 Unity Development、Android debuggable 和 PlayerConnection；它不提供 `run-as` 存档访问。Release 从既有本机签名配置读取凭据，不把密码传入 Unity 或写进 Git。安装失败不会自动卸载或清数据；多设备时显式指定序列号。

iOS 入口完成的是 Unity 导出，后续仍需 Xcode 编译、签名和安装；不接受 Android 的 `--configuration` 或 `--install`。具体命令及设备要求见 [iOS 构建记录](verification-ios-native.md)。构建新版与[自动续签](ios-auto-renew.md)分别管理：续签使用固定的已验收快照，不会自动接收仓库的新代码。发布新版需先验收，再更新续签快照与安装记录。

旧 `build-android.sh`、`build-release.sh`、`build-ios.sh` 保留为兼容入口，转交同一个总脚本；各游戏专用 validation/preview 脚本继续提供独立包名的验证流程。

## 平台内容

下表是当前源码的大厅清单。构建版本由 [ProjectBuild](../Assets/Editor/ProjectBuild.cs) 定义，当前为 **1.0.0 / build 18**。已发布附件的内容和设备覆盖范围另见[发布记录](README.md#历史验证与发布)。

| 内容 | Android | iOS |
| --- | --- | --- |
| Unity 原生玩法（含黄金矿工、Zuma、飞机大战、抓大鹅、四款新棋类和飞花令） | 25 个入口 | 25 个入口 |
| 赵云与阿斗、割绳子、只有一道门、Q版泡泡堂 | Android WebView，4 个入口 | WKWebView，4 个入口 |
| 总计 | 29 个入口 | 29 个入口 |

经典黄金矿工独立版本、战争进化史、王国保卫战、切水果大师已移除。原生黄金矿工的 Source 5 战役保留迁移后的原关卡和必要美术，不包含经典网页引擎。

iOS 后端先调用 `prepare-ios-project.py`，仅在 `artifacts/ios/project` 副本中排除 Android 插件。`ios_web_content.py` 检查内容来源指纹，必要时从固定本地输入重建网页资源，再将四款游戏放入副本的 `Assets/StreamingAssets/web-games/`；不会把第二份网页资源放入 Android 包。内容构建需要已下载的固定上游输入，与 Android 内容构建使用相同来源。

Q版泡泡堂的固定 SWF 和 Ruffle 输入保存在 `ThirdParty/BombItContent/` 与 `ThirdParty/Ruffle/`；总入口在 Android 构建前生成内容 AAR，iOS staging 使用同一构建函数。仅净化后的 SWF 进入安装包。详细说明见[泡泡堂接入记录](bomb-it.md)。

每款网页游戏使用完整文件清单、大小和 SHA-256；staging、Unity 导出以及 iOS 加载前分别检查。`verify-removed-games.py` 对源输入、实际打包资源清单、APK／IPA 或 Xcode 导出检查已移除游戏路径、专属符号、Java 类和原生库。不能只检查 ZIP 文件名，因为 Unity 图片可能封装在 `resources.assets` 中。

新增平台专属游戏时，应同时检查大厅入口、资源 staging、原生插件导入设置、生命周期／存档契约和最终产物。

### Android 增量构建的资源清单

Android 每次出包都需要本次资源清单。构建前自动让 Unity 重建 Android 玩家数据，仅失效工作树内生成的 `Library/PlayerDataCache/Android/DataBuildDirtyInfo.json`。详细报告为空时，构建检查会在签名前终止。核对 APK 与 `.packed-assets.txt` 来自同一次构建。[资源清单检查](../Assets/Editor/RemovedGamesBuildGuard.cs)

### 割绳子 Android 构建缓存

Android Debug、Release 和棋类验证入口会先准备割绳子的两个 AAR。工作树已有完整且通过校验的产物时直接使用，并填充当前用户的共享缓存。同一台电脑的新工作树可按 Java、Android 清单、内容转换脚本和固定来源 ZIP 的 SHA-256 恢复同一份产物。棋类和其他模块的改动不会使这份缓存失效。复用时从跟踪的 ZIP 校验 `ctr.min.js`，无需展开原始游戏或重跑图片转换。

默认缓存为 macOS 的 `~/Library/Caches/XanaduYonder/cut-the-rope` 或其他平台的 `~/.cache/XanaduYonder/cut-the-rope`，设置 `XDG_CACHE_HOME` 时使用其子目录。可通过 `XANADU_CTR_CACHE_DIR` 指定仓库外的自有私密目录（权限 `0700`）。没有匹配的本地或远端包时，脚本用固定原始 ZIP、现有转换脚本和 Unity Android SDK 36／OpenJDK 在临时目录重建。重建还需要 Node.js 和支持 AVIF 的 Pillow。自定义 SDK 路径可设 `UNITY_ANDROID_PLAYER`。两份 AAR 和校验报告仍是本地生成物。

在有完整产物的机器导出跨机器复用包时，指定仓库外或已忽略的 `artifacts/` 下的新文件，记录命令输出的 SHA-256。

```bash
python3 scripts/cut-the-rope/prepare-build-input.py --export-bundle artifacts/cut-the-rope-inputs.zip
```

另一台机器将 `XANADU_CTR_BUNDLE` 设为本地 ZIP 路径或已获授权的 HTTPS 下载地址，并将 `XANADU_CTR_BUNDLE_SHA256` 设为可信渠道取得的 SHA-256，再使用正常构建入口。内部站点可通过 `SSL_CERT_FILE` 指定其可信 CA 文件。缓存未命中时才读取配置的包。包内含两个 AAR、构建报告、来源指纹和文件摘要，均在安装前校验。完整的旧来源包会触发重建。下载、摘要或归档校验失败会直接报错。只允许复用时可执行 `python3 scripts/cut-the-rope/prepare-build-input.py --no-rebuild`。导出只写本地文件。

## 环境与代码组织

- Unity 版本统一从 `ProjectSettings/ProjectVersion.txt` 读取；非默认安装位置可设置 `UNITY_EDITOR`。
- Android 需要该 Unity 版本的 Android SDK、NDK、OpenJDK；iOS 需要 iOS Build Support 和兼容 Xcode。
- `scripts/build/` 存放平台后端和公共工具定位，安装与签名继续复用现有边界。正常使用只调用总入口。
- iOS 专属托管桥位于 `Assets/Scripts/Runtime/Platform/iOS/`，原生桥位于 `Assets/Plugins/iOS/`；共用玩法和存档保持原有归属。
- 同一工作树的 Unity 检查和构建串行执行；不要让交互编辑器与批处理同时打开同一项目。

日常开发、单项测试见[开发说明](development.md)，目录及存档契约见[架构说明](architecture.md)。编译成功、编辑器渲染、真机操作和人工听感／震感分别记录，不能相互替代。

本轮正式包、覆盖安装与模拟器实测见[项目重构验证记录](verification-project-optimization.md)。前一批的构建与设备结果见[基础重构验收](project-refactor-baseline.md#本轮验证结果)。此前的构建入口整合保留在[双平台整合验证](verification-platform-integration.md)。

## 对比资源与启动

在已有输出目录内指定 `XANADU_PACKED_SIZE_REPORT` 再执行 `scripts/build.sh android --configuration release`，可得到每个 Unity 来源资源在各个 Unity 资源归档中的合计大小（B）。表格按体积降序排列。APK 中 ZIP 条目经过另一次压缩，最终下载大小请直接比较两个签名 APK。

对照旧包与候选包的割绳子原画可运行 `python3 scripts/compare-cut-the-rope-art.py OLD.apk NEW.apk --report pixels.json`。每张 PNG 都要核对路径、尺寸和完整 RGBA 像素，透明区域也计入比较。

Android 冷启动脚本的默认点击坐标适用于 1080×2400。其他分辨率通过 `--tap X Y` 指向数独卡片，独立 ADB 服务可设置 `--adb-port`。恢复大厅默认展示方式与系统默认字号，截取从首个数独卡片进入的选关页作为 `sudoku.png`。执行 `python3 scripts/measure-android-startup.py --serial SERIAL --reference sudoku.png --runs 7 --output startup.json`。每次先主动结束测试进程，再从 Android 启动事件计时到启动图撤走、大厅可接收输入。首进数独的时间包含 ADB 注入与首张匹配画面的采样开销。

数独选关、首次棋盘和割绳子原版菜单的实际操作步骤、指标与实帧见[进程冷启动与首次可操作验收](verification-first-play.md)。
