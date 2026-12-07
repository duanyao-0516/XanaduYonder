# Mojiang 四川麻将

`upstream-web.zip` 保存 Mojiang 官方网页发布中的原始文件。游戏代码、界面、动画、声音及规则使用原始字节。移动端通过系统 WebView 加载包内资源。

- Mojiang 的游戏及随包资源使用 MIT 许可证。来源固定为提交 `21027e0a5019985e1b4744d788ec455b97a26912`，文件指纹对应同一次 Pages 成功部署。[上游代码与授权](https://github.com/huacnlee/mahjong/blob/21027e0a5019985e1b4744d788ec455b97a26912/LICENSE) · [发布记录](https://github.com/huacnlee/mahjong/actions/runs/44970327534/job/137048483579)
- 发布由 Native Shell 0.6.0 nightly `9d10b34d12842cfb60fc1c139fee7770b7681aba` 生成。原 Web 运行时采用 Apache-2.0，发布中的 `browser.*/LICENSES.txt` 随原文件一并保留。[NSH 授权](https://github.com/longbridge/nsh/blob/9d10b34d12842cfb60fc1c139fee7770b7681aba/LICENSE-APACHE)
- WebView 使用原始相对 URL 与文件名。归档使用官方发布清单中的原始运行文件，去除了面向 CDN 的 `.gz` / `.br` 同内容副本和两种桌面安装脚本。两个上游授权原文位于压缩包的 `licenses/`。逐文件和完整归档的 SHA-256 见 [发布锁定清单](upstream-lock.json)。

在项目根目录运行 `python3 scripts/mojiang/build-content.py`，从本地归档生成 Android 内容 AAR 及可用于 iOS 的静态目录 `artifacts/mojiang/content/`。使用 `--verify` 比对生成内容，或使用 `--verify-apk <路径>` 校验 APK 中的完整麻将资源及静态服务清单。
