# PICO 4 VR Game Lab

研究如何用 AI 开发 PICO 4 游戏并上架 PICO 商店。包含：

- 已提交的 Unity 游戏《深海萤光 Abyssal Glow》（`unity/OrbBlaster/`，素材在 `store/`）
- **上架与参赛手册：[docs/pico-publishing-playbook.md](docs/pico-publishing-playbook.md)**（Vibe Lab、商店、比赛、合规、构建服务器流程、踩坑记录）
- 一个可以直接在 PICO 4 上玩的 WebXR demo（早期原型，下文）

- 调研报告：[docs/research.md](docs/research.md)（技术路线、AI 工具链、上架流程、赚钱方式、风险）
- 给 AI 编程工具的项目说明：[AGENTS.md](AGENTS.md)

## Demo：Orb Blaster

60 秒射击小游戏。用手柄激光击碎光球，连续命中提高倍数。

- 蓝球 +10，金球 +30（更小更快），红球是炸弹 -20 并清空连击
- 手柄：扣扳机射击，命中有震动反馈；手势追踪：捏合食指和拇指射击
- 计分板浮在前方上空，最高分保存在浏览器本地
- three.js 已放进仓库（`web/vendor/three`），头显不需要访问外部 CDN

## 在 PICO 4 上试玩

### 方式一：GitHub Pages（最简单）

PICO 4 打开浏览器，访问：

**https://lhzwb2008.github.io/pico4-vr-game/**

点「进入 VR」，扣扳机开始。如果国内网络打不开 github.io，用方式二。

### 方式二：局域网 HTTPS（改代码后实时测试）

Mac 和 PICO 4 连同一个 Wi-Fi：

```bash
python3 tools/serve_https.py
```

在 PICO 浏览器打开终端打印出来的 `https://192.168.x.x:8443/`。第一次会提示证书不受信任（自签名证书），选择继续访问即可。改完代码在头显里退出 VR、刷新页面再进入。

如果浏览器在自签名证书下不显示「进入 VR」，可以改用 USB：PICO 4 开启开发者模式，Mac 安装 adb（`brew install android-platform-tools`），运行 `adb reverse tcp:8000 tcp:8000` 和 `python3 -m http.server 8000 -d web`，然后在头显里打开 `http://localhost:8000/`（localhost 算安全上下文）。

### 桌面预览

```bash
python3 -m http.server 8000 -d web
```

打开 http://localhost:8000/ ，点「桌面试玩」，用鼠标点击光球。加 `?debug` 参数可以在控制台通过 `window.__game` 查看游戏状态。

## 目录

```
unity/OrbBlaster/    Unity 6 游戏源码
store/               商店 / Vibe Lab 素材和表单文本
web/                 WebXR demo（index.html、main.js、vendor/three）和 privacy.html
tools/serve_https.py 局域网 HTTPS 服务，自动生成自签名证书
tools/vibelab_manifest.py  生成 Vibe Lab 需要的 .vibelab-prebuilt.json
tools/server/        构建服务器上的 Unity 构建脚本备份
docs/research.md     调研报告
.github/workflows/   推送 web/ 后自动部署到 GitHub Pages
```

## 下一步

见调研报告第 8 节：先在 WebXR 上迭代玩法，定型后用 Unity + PICO Unity SDK 重写并打包 APK 上架。
