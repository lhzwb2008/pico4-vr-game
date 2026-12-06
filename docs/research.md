# 用 AI 开发 PICO 4 游戏并上架赚钱：调研报告

调研时间：2026 年 12 月。PICO 的政策和工具变化很快，带「待确认」标记的内容请以开发者后台为准。

## 1. 结论

1. **先用 WebXR 验证玩法，再用 Unity 做上架版本。** WebXR 页面在 PICO 4 浏览器里直接能玩，AI 改代码后刷新就能在头显里看到效果，适合快速验证。但 PICO 开发者后台目前不支持 Web App 自助提交，要上架只能走 PICO 的商务合作渠道（见第 3 节）。想自己上架收费游戏，需要打包成 APK，目前主流做法是 Unity + PICO Unity SDK。
2. **PICO 4 用不了新的 PICO OS 6 / Spatial SDK。** PICO 2026 年主推的 AI 工具链（PICO CLI、Spatial SDK、模拟器）主要面向 OS 6 和新头显 Project Swan，OS 6 不会推送到 2022 年发布的 PICO 4。在你的 PICO 4 上能跑的是 Unity XR 项目和 WebXR 网页。
3. **个人开发者现在可以自助上架收费应用。** PICO 从 2025 年 4 月起允许个人开发者在开发者后台自己发布免费或付费应用，支持付费下载、内购、DLC 和订阅。分成比例没有写在公开条款里，开通付费时需要另签协议。
4. **中国大陆区要注意版号。** 在中国大陆发行游戏一般需要国家新闻出版署的网络游戏出版物号（版号），个人基本拿不到。如果你的 PICO 4 是国行版本，现实路线是先在海外区（PICO 全球商店）上架，或在国内只发免费、非游戏类的体验（待确认 PICO 国内商店的具体要求）。
5. **赚钱要有合理预期。** PICO 的用户量明显小于 Meta Quest，独立小游戏的销量通常不大。更稳的做法是同一个 Unity 项目同时发 PICO、Meta Quest 和 Steam（都基于 OpenXR），并关注 PICO 的开发者活动奖金（第 6 节，注意 2026 年底这场 AI 比赛不对中国大陆居民开放领奖）。

## 2. 设备与系统现状

| 项目 | 情况 |
|---|---|
| PICO 4（2022） | 高通 XR2 Gen 1，运行 PICO OS 5.x，支持 6DoF 手柄和手势追踪 |
| PICO 4 Ultra（2024） | XR2 Gen 2，PICO 当前在售的主力消费机型 |
| PICO OS 6 / Project Swan | 2026 年 3 月向开发者发布 OS 6，新头显计划 2026 年下半年上市；OS 6 不支持 PICO 4 |

来源：[PICO OS 6 发布公告](https://www.picoxr.com/global/about/newsroom/OS6)、[WIRED 西语版报道（OS 6 不支持 PICO 4）](https://es.wired.com/articulos/las-gafas-project-swan-xr-de-pico-quieren-triunfar-donde-las-apple-vision-pro-fracasaron)、[UploadVR 对 Project Swan 的报道](https://www.uploadvr.com/pico-project-swan-official-display-compute-specs-announcement/)。

## 3. 技术路线对比

| 路线 | 能在 PICO 4 上运行 | 能自助上架收费 | AI 辅助开发 | 门槛 | 建议用途 |
|---|---|---|---|---|---|
| **WebXR（three.js）** | 能，PICO 浏览器直接打开 | 不能，Web App 只能走商务渠道 | 很好：纯 JS，无需编译，刷新即生效 | 最低 | 玩法原型、快速试错（本仓库的 demo） |
| **Unity + PICO Unity SDK（XR 模式）** | 能 | 能 | 好：PICO 官方提供 AI Skill 和 Unity MCP | 中：需安装 Unity 和 Android 构建组件 | 正式上架版本 |
| **PICO Spatial SDK（Kotlin）** | 不能，只支持 OS 6 | 能（面向 OS 6 设备） | 很好：PICO CLI 主推路线，自带模拟器 | 中 | 参加 OS 6 开发比赛、为新头显做应用 |
| Godot（OpenXR） | 能 | 理论上可以（APK） | 一般：PICO 无官方 AI 工具支持 | 中 | 不想用 Unity 时的备选 |
| Unreal + PICO SDK | 能 | 能 | 一般 | 高 | 小团队不推荐 |

关于 WebXR 上架：PICO 曾把 heyVR 这类 PWA 上架到商店（[PICO 博客](https://www.picoxr.com/uk/blog/webxr-pico-heyvr)），但 PICO 的 [Web App Manifest 文档](https://developer.picoxr.com/document/web/manifest) 写明，开发者后台目前不支持 Web App 自助提交，需要通过商务合作渠道上架。所以 WebXR 适合做原型和免费推广页，收费版本还是要走 APK。

## 4. AI 开发工作流

### 4.1 PICO 官方给 AI 编程工具准备的东西

- **PICO CLI**（`npm install -g @picoxr/pico-cli`，需要 Node.js 20+）：一条 `pico-cli setup` 命令给 AI 编程工具装上 PICO 插件，包括 Skill（告诉 AI 什么时候建项目、怎么构建、出错查什么）、PICO 文档知识库、Unity MCP，以及按需下载的模拟器，不需要 Android Studio。0.5.0 版于 2026 年 9 月发布。来源：[安装指南](https://developer.picoxr.com/document/pico-cli-installation-guide.md)、[The VR Collective 报道](https://thevrcollective.com/pico-releases-a-command-line-tool-for-ai-vr-content-creation/)。
  - 支持的 AI 工具：Claude Code、Codex、Cursor、GitHub Copilot、Trae CLI、Qwen Code、Kimi Code 等。**Kiro 和 Trae IDE 不在支持列表里**，要用 PICO CLI 的插件需要换成列表中的工具。
  - 项目模板只有 `spatial`（Kotlin，OS 6）和 `unity` 两种。对 PICO 4 来说有用的是 `unity`。
  - 注意：第三方工作坊的经验是，不要对 PICO 4 系列头显运行 `pico-cli web launch`，它会给头显装一个面向 OS 6 的浏览器 APK（[pico-workshops](https://github.com/RayyanZahid/pico-workshops)）。
- **[PICO-Unity-SDK-Skills](https://github.com/Pico-Developer/PICO-Unity-SDK-Skills)**：PICO 官方给 AI 编程工具用的 Skill 文档，按 SDK 版本分支（6.0.0、3.4.0 等），覆盖项目配置、手柄和手势、透视（Passthrough）、注视点渲染、Android 构建和排错。不装 PICO CLI 也可以直接 clone 下来给 AI 当参考资料。
- **llms.txt 文档语料**：PICO 提供面向大模型的文档入口，例如 [Spatial 文档语料](https://developer.picoxr.com/llmstxt/document/spatial/en/llms.txt)。
- **[PICO Unity Integration SDK](https://github.com/Pico-Developer/PICO-Unity-Integration-SDK)** 和 **[PICO Unity OpenXR SDK](https://github.com/Pico-Developer/PICO-Unity-OpenXR-SDK)**：Unity 开发用的 SDK，都开源在 GitHub。

### 4.2 推荐的 AI 开发循环

**阶段 A：WebXR 原型（本仓库已搭好）**

1. 在 `web/main.js` 里描述想要的改动，让 AI 改代码。仓库根目录的 `AGENTS.md` 写了 PICO 浏览器的限制和性能预算，AI 会照着做。
2. Mac 上运行 `python3 tools/serve_https.py`，PICO 4 打开打印出来的局域网 HTTPS 地址刷新。
3. 头显里没有控制台，demo 会把 JS 报错显示在游戏内的计分板上，方便把错误贴回给 AI。
4. 玩法定型后推到 GitHub，Pages 自动部署，可以发给朋友试玩收集反馈。

**阶段 B：Unity 上架版本**

1. 安装 Unity Hub 和 Unity 6 LTS（带 Android Build Support、OpenJDK、Android SDK/NDK）。
2. 安装一个 PICO CLI 支持的 AI 编程工具，运行 `pico-cli setup --region <cn|row> --agent-tool <工具名>`，再对 Unity 项目运行 `pico-cli project configure --platform unity`。
3. 让 AI 按 WebXR 原型的玩法在 Unity 里重写。逻辑可以照搬，渲染和输入改用 PICO SDK / XR Interaction Toolkit。
4. PICO 4 开启开发者模式，USB 连 Mac，用 adb 安装 APK 真机测试（PICO CLI 也封装了安装、启动和抓日志）。
5. 接入 PICO Platform SDK：付费应用需要做用户授权校验（Entitlement Check），内购用 [IAP 服务](https://developer-cn.picoxr.com/en/document/unity/in-app-purchase/)。

### 4.3 AI 生成美术和音效

- 3D 模型：可以用文生 3D 工具生成，导出 glb/fbx 后在 Blender 里减面（PICO 4 是移动端 GPU，每个模型尽量控制在几千到一两万面）。
- 音效和音乐：可以用 AI 生成，也可以像本 demo 一样用 WebAudio / 代码合成。
- **商用前确认每个 AI 工具的授权条款**，上架审核和后续维权都可能用到。

## 5. 上架流程（PICO 全球商店）

1. 在 [PICO 开发者平台](https://developer.picoxr.com/) 注册账号，接受 [开发者条款](https://developer.picoxr.com/terms/)。
2. 在开发者后台创建应用，上传 APK，填写商店信息：图标、截图、宣传视频、描述、隐私政策链接、年龄分级。
3. 设置价格（Billing Plan）。条款写明：收费或订阅需要和 PICO 另签协议，所有用户付款由 PICO 收取后结算给开发者。
4. 提交审核。PICO 的 [发行页面](https://developer.picoxr.com/distribute/) 称无需企业认证、审核快、最快 24 小时内上线（这条描述放在 Vibe Lab 板块下，正式商店的审核时长待确认）。
5. 上线后用后台数据看下载、退款和收入（[数据文档](https://developer.picoxr.com/document/distribute/analytics-downloads/)）。个人开发者的作品会出现在商店的 Discover Indies 板块（[MIXED 报道](https://mixed-news.com/en/picos-new-platform-policy-makes-life-easier-for-independent-xr-developers/)）。

常见的技术审核点（具体以后台审核标准为准）：稳定帧率（PICO 4 为 72/90Hz）、不崩溃、启动时间、手柄和手势的基础交互、付费应用的授权校验、无违规内容。

### 中国大陆区

- 国行 PICO 4 连接的是 PICO 国内商店，开发者平台入口是 [developer-cn.picoxr.com](https://developer-cn.picoxr.com/)。
- 在中国大陆发行游戏，一般需要国家新闻出版署的网络游戏出版物号（[版号说明](https://appinchina.co/blog/the-complete-guide-to-chinas-game-publishing-isbn/)），申请需要有资质的出版单位和运营主体，个人基本做不到。国内商店对个人上架游戏的具体要求我没找到公开文档，**需要直接问 PICO 国内开发者运营确认**。
- 国行头显也可以在开发者模式下用 adb 安装你自己的海外版 APK 来测试，不影响海外上架。
- 海外区收款涉及境外收入结算和税务，注册时看清后台要求的收款方式（待确认）。

## 6. 赚钱的几条路

| 方式 | 说明 |
|---|---|
| 付费下载 | 最直接。小型街机类 VR 游戏常见定价在几美元到十几美元 |
| 内购 / DLC / 订阅 | PICO SDK 支持，适合关卡包、皮肤 |
| 多平台发行 | 同一个 Unity 项目用 OpenXR 同时发 Meta Quest、Steam、PICO，用户量会大很多 |
| PICO 开发者活动 | 2026 年 11 月 18 日到 2027 年 2 月 1 日有 **PICO Space Program「Build with AI」比赛**，总奖金 5.1 万美元。要求做 PICO OS 6 的空间应用（Kotlin 或 Unity），只接受模拟器上运行的作品，不需要头显。**只有美国、加拿大（魁北克除外）、欧盟/欧洲经济区、英国、瑞士、土耳其和部分欧洲国家的合法居民能参赛领奖，中国大陆、港澳台居民都不在名单内**；这些地区的人只能作为“非合格成员”加入由合格居民带队的团队，可以参与开发，但拿不到奖金和决赛差旅（[官方规则](https://pico-space-program.devpost.com/rules)） |
| Vibe Lab 激励 | PICO 给 AI / vibe coding 创作者的官方社区，提供曝光、奖励和技术支持（[发行页面](https://developer.picoxr.com/distribute/)） |

适合 AI 辅助的个人 VR 游戏类型：单局几分钟的街机游戏（射击、节奏、躲避）、健身类、MR 休闲小游戏（PICO 4 支持彩色透视）。这类游戏的美术可以做得简单，玩法和手感更重要，而玩法和手感正好可以用 WebXR 原型快速迭代。

## 7. 风险与待确认事项

- PICO 商店分成比例未公开，需要在开通付费时看协议。
- 国内商店个人上架游戏的资质要求（版号、软著）需要向 PICO 确认。
- PICO 的投入方向偏向 OS 6 新设备，PICO 4 的生命周期和用户活跃度是商业风险，多平台发行可以对冲。
- PICO 浏览器的 WebXR 支持范围：第三方工作坊在 PICO 4 Ultra 上验证了 immersive-vr/ar、hit-test、anchors、平面检测和手势追踪可用，摄像头、深度、网格检测不可用（[pico-workshops](https://github.com/RayyanZahid/pico-workshops)）。PICO 4 初代的手势追踪在 WebXR 里是否可用，需要用本 demo 实测。

## 8. 下一步建议

1. 用本仓库的 demo 在 PICO 4 上实测：手柄射击、手势捏合、帧率是否流畅。
2. 让 AI 在 WebXR 版本上做 2～3 个玩法变体，找一个自己和朋友愿意反复玩的。
3. 注册 PICO 开发者账号，确认地区、收款方式和分成协议。
4. 安装 Unity，把定型的玩法用 Unity 重写，接入授权校验，提交审核。
