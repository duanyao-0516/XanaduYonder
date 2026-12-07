# 四川麻将

从大厅「逻辑策略」进入「四川麻将」。Mojiang 的横屏网页接管整个玩法界面，玩家与三家电脑打血战到底。原版定缺、三种牌背、语音、规则、玩法动画和结算随包提供。Android 按系统返回，iOS 从左侧边缘向内滑动或使用旁白退出手势，确认后回到大厅。点蒙层或选择继续游戏会保留当前牌局。

## 筹码

每家初始有 5,000 筹码，用于离线牌局记分。筹码可以降到零以下，玩家仍可继续出牌和开新局，赢牌后余额会回升。点击「新一局」或回大厅后再次进入，都会沿用已结算的累计余额。[原版筹码换算](https://github.com/huacnlee/mahjong/blob/21027e0a5019985e1b4744d788ec455b97a26912/app/money.ts#L1-L22) · [原版结算与开新局](https://github.com/huacnlee/mahjong/blob/21027e0a5019985e1b4744d788ec455b97a26912/app/store.ts)

## 离线内容和运行

[上游版本与许可](../ThirdParty/Mojiang/README.md)记录官方 Web 构建和资源归属。Android 构建生成随包的资源 AAR，iOS 导出使用同一份原始网页。资源清单校验版本、路径和 SHA-256。Android 和 iOS 只在用户从大厅点入后创建网页视图，退出后释放视图和对应会话。网页原有的本地记录继续由该游戏自己的网页来源管理，未完成牌局的续玩行为遵循原版。

iOS 的四川麻将入口需要 16.4 或更新版本。旧版系统点入时会在大厅提示版本要求。原版网页依赖的导入映射由 Safari 16.4 加入。[WebKit 版本记录](https://webkit.org/blog/13966/webkit-features-in-safari-16-4/)

## 验证

在独立 Android 模拟器安装签名包，启用飞行模式，再关闭 Wi‑Fi 与移动数据。打开四川麻将，通过定缺面板进入桌面，连续点击同一张合法的缺门牌并观察电脑跟牌。在桌面打开规则后关掉，按系统返回，分别验证点蒙层、继续游戏、确认回原卡片。重复进入和返回，记录同一 Unity 进程的 PSS 以及每轮退出后仍绑定或仍存活的 WebView 渲染器。

验收命令需要本地 SDK 的 adb、Python Pillow 和通过 swiftc 编译的仓库 OCR 工具。先设置测试端口和模拟器序列。

```sh
swiftc scripts/android-screen-text.swift -o /tmp/xanadu-screen-text
python3 scripts/mojiang/check-android.py --serial "$TEST_EMULATOR" --port "$TEST_ADB_PORT" \
  --ocr /tmp/xanadu-screen-text --output artifacts/validation/mojiang-android
```

验证发布资源可运行 `python3 scripts/mojiang/build-content.py --verify`。设备测量以临时测试环境为准。Android 用 Unity 主进程和其 WebView 渲染进程的 PSS 合计，退出后单独比较保留的 Unity 主进程。iOS 还需核对边缘退出、横屏返回竖屏、WebKit 视图释放和下一局重新打开。
