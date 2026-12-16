# PICO 上架与参赛手册（《深海萤光 Abyssal Glow》实战记录）

写给下一个 agent：这份文档记录了 2026-12-13 到 12-14 把一个 Unity 游戏提交到 PICO Space Program 2026、Vibe Lab 和 PICO 商店的完整过程、踩过的坑和已查清的规则。用户说中文，回复用中文。

## 1. 当前状态（2026-12-15）

| 渠道 | 状态 | 入口 |
|---|---|---|
| Vibe Lab（中国大陆） | v2.1.1 审核中（第三次提交）。v1.0.0 缺预编译清单被拒；v2.1.0 先因包名被占用被拒，再因"安装后是默认 Unity 图标"被人工拒绝 | https://developer-cn.picoxr.com/vibelab/myapp |
| PICO 商店（全球，免费） | v2.1.0 审核已通过（12-15 15:47），状态"即将上架"，发布时间选的"审核通过后尽快发布"，会自动上线，不用手动点发布。注意这个 APK 里仍是默认 Unity 图标；2.1.1 的 APK 在 `~/unity-dl/apk/AbyssalGlow-2.1.1.apk`，如要更新商店版本需新建更新版本 | https://developer-cn.picoxr.com/newconsole/organization/7717911464387952703/overview/7718765663950716962/7718766950306054184 |
| 比赛 Space Program 2026 | 已报名并已出现在官网"已提交作品名单"，凭证 PICO-AD9086E1C2；截止 2026-12-19 09:00（UTC+8） | https://spaceprogram-cn.picoxr.com/ |
| 大陆商店 | 没有发，原因见第 6 节 | - |

比赛"提交作品"表单只有手机号、作品名称、GitHub 链接、是否已提交 Vibe Lab 四项，不填 Commit ID；同名或同 GitHub 链接再次提交会覆盖。比赛要求的参赛标识是 **Vibe Lab 作品描述最前面加"【PICO Space Program 参赛作品】"**（不是改作品名），我们的描述已经有。官网首页可搜索"已提交作品名单"确认收录。
Vibe Lab 审核没有邮件，只有 Creator Center 右上角铃铛的站内通知；商店审核会发邮件到联系邮箱。

关键标识：
- 应用名《深海萤光 Abyssal Glow》，商店包名 `com.kakaluote.abyssalglow`，Vibe Lab 包名 `com.kakaluote.abyssalglow.vibelab`。
- 个人开发者组织：AIisAlier，联系邮箱 lhzwb2019@gmail.com（已在商店后台验证码绑定）。
- IARC 证书 ID：7628d2e8-220b-8c0c-8cb0-3fd940bbe57a（PEGI 3 / ESRB Everyone / USK 6+）。
- 隐私政策：https://lhzwb2008.github.io/pico4-vr-game/privacy.html（来自 `web/privacy.html`，由 GitHub Pages 部署，**不要删**，商店页引用它）。

## 2. 仓库和机器分工

| 位置 | 作用 |
|---|---|
| 本仓库 `unity/OrbBlaster/` | Unity 6 游戏源码，唯一的源码来源 |
| 本仓库 `store/` | 商店和 Vibe Lab 的素材（图标、海报、截图）和表单文本 |
| 本仓库 `web/` | 早期 WebXR 原型，现在主要用来托管隐私政策页 |
| 本仓库 `tools/vibelab_manifest.py` | 生成 `.vibelab-prebuilt.json` |
| 本仓库 `tools/server/` | 构建服务器上的脚本备份 |
| `~/workspace/abyssal-glow-android`（GitHub `lhzwb2008/abyssal-glow-android`，私有） | Vibe Lab 提交用的 Gradle 导出工程，每次发新版要重新导出并推新 commit |
| 构建服务器 `root@39.106.171.148`（密钥登录） | `/root/unity-work`：Linux 版 Unity 6000.0.85f2、完整构建脚本。本机不装 Unity |
| `~/unity-dl/apk/` | 各版本 APK（2.1.0 是最新），`suno/` 是音乐源文件 |

构建服务器上的流程（脚本在 `tools/server/`）：
- 同步源码到 `/root/unity-work/OrbBlaster`（本地 Assets 改动要先同步过去，版本号在 `AndroidBuild.cs` 里改）。
- `build-apk.sh`：出侧载/商店用 APK（`AndroidBuild.BuildApk`）。
- `export.sh` → `precompile.sh` → `finalize.sh`：导出 Gradle 工程、在服务器上预编译 IL2CPP、禁用 `buildIl2Cpp`、本机终验 `:launcher:assembleRelease`。
- `rebuild_all.sh` 串起以上全部，结尾打印 `REBUILD_DONE`，产物在 `export/staging`。
- 试玩页 `serve.sh` 在 8099 端口（http://39.106.171.148:8099/）。
- 注意：`pkill -f` 会杀掉自己的 ssh 命令，用 pid 杀进程。

## 3. 发新版本的标准流程

1. 改 `AndroidBuild.cs` 里 `bundleVersion` 和 `bundleVersionCode`（当前 2.1.1 / 22）（版本号必须严格递增，商店比对 APK）。当前是 2.1.1 / 22。
2. 同步到服务器，运行 `rebuild_all.sh`，取回 `export/staging` 和 APK。
3. 把 `export/staging` 覆盖进 `abyssal-glow-android`（rsync 时排除 `.git`、`.gitignore`、`README.md`、`.vibelab-prebuilt.json`，否则会被 `--delete` 删掉；还要删 `unityLibrary/.cxx`），**把 `launcher/build.gradle` 的 `applicationId` 和 `gradle.properties` 的 `unity.applicationId` 改成 `com.kakaluote.abyssalglow.vibelab`**（namespace 不要改）。
4. 运行 `python3 tools/vibelab_manifest.py <导出目录> --unity 6000.0.85f2` 生成 `.vibelab-prebuilt.json`。
5. 在服务器上跑一次 `:launcher:assembleRelease` 终验，提交并推送，记下 `git rev-parse HEAD`。
6. Vibe Lab 后台点"重新提交"，填新的 Commit ID，点"已添加公钥"，勾选协议，提交审核。
7. 商店后台上传同版本号的 APK（商店包名不带 `.vibelab`）。
8. 比赛后台更新 Commit ID。

## 4. Vibe Lab 要点（最容易失败的地方）

文档：https://developer-cn.picoxr.com/document/distribute/pico-vibelab-requirements/

- 只收 GitHub 仓库地址加 40 位 commit，不收 APK；一个仓库一个应用，仓库根就是工程根。
- 云端只跑 Gradle，**不会运行 Unity 工具**。所以必须：
  - `unityLibrary/src/main/jniLibs/arm64-v8a/libil2cpp.so` 已预编译；
  - `unityLibrary/build.gradle` 末尾禁用 `buildIl2Cpp`；
  - 不能有 `Il2CppOutputProject` 目录；
  - 根目录有 `.vibelab-prebuilt.json`（schema 1，processor_revision `il2cpp-prebuild-v6`，libil2cpp.so 和 global-metadata.dat 的 sha256、unity 版本、NDK 版本、jniLibs 清单按字节序排序）。缺它会报"缺少 .vibelab-prebuilt.json 或 libil2cpp.so"。
- Unity 必须 6000.x，6000.0 要 6000.0.38f1 及以上；不能启用 Custom Keystore；不要提交 `local.properties`、密钥；`.cxx/` 要进 `.gitignore`。
- 私有仓库要加只读 Deploy Key（标题 `PICO Vibe Lab`，后台会显示公钥）。**每次重新提交都要再点一次"已添加公钥"**，否则点提交没反应。
- **包名全平台唯一**：如果你已经在开发者后台创建了同包名的商店应用，Vibe Lab 会报"作品包名已被占用"。解决：Vibe Lab 用带后缀的包名（见上面第 3 步）。
- 提交需要勾选所有协议复选框，否则提示"请阅读提交须知并同意…"。
- 被拒后点"拒绝原因"可看到日志和 AI 解析；人工审核的拒绝原因会附一张头显主页截图。
- 自动打包通过后还有人工审核（约 1 天内）：检查安装后的图标等。**必须设置应用图标**，否则是 Unity 默认 logo 会被拒。图标在 `AndroidBuild.ConfigureIcons()` 里设置，素材在 `unity/OrbBlaster/Assets/Icons/`（Unity API 坑：`PlatformIcon.layerCount` 初始为 0，要用 `maxLayerCount`；`GetSupportedIconKindsForPlatform` 的参数是 `BuildTargetGroup`）。导出后检查 `launcher/src/main/res/mipmap-*` 里有多个密度的图标，而不是只有 mdpi 的 96px Unity logo。
- 重新提交时要同步改"版本名称"、"版本说明"，Commit ID 用新 commit。自动打包校验几分钟内出结果；通过后进入人工内容审核，约 1 天。人工审核会拒绝的典型原因：**应用安装后是默认 Unity 图标**（审核附件是头显里的截图）。
- 应用图标：必须在 `AndroidBuild.ConfigureIcons()` 里设置（`Assets/Icons/` 下三张 PNG，Adaptive/Round/Legacy 都要）。踩坑：`PlatformIcon.layerCount` 在未设置时是 0，要用 `maxLayerCount`；改完后用 `AndroidBuild.IconProbe` 先快速验证（约 10 秒），再跑完整构建。导出后检查 `launcher/src/main/res/mipmap-*` 里应有多种密度的 `app_icon.png`，只有 mdpi 一张 96px 就是默认图标。
- 重新提交时要改：Commit ID、版本名称、版本说明，可在"审核备注"里说明修了什么。

## 5. 新版开发者后台（商店）要点

- 旧控制台（`/newconsole/legacy/...`）已不能发布应用。用新控制台 `developer-cn.picoxr.com/newconsole/`。
- 流程：创建组织（个人，需实名，约 1 个工作日）→ 创建应用（名称、包名**创建后不能改**）→ 创建版本（商店类型、发布区域、版本类型、设备）→ 长表单 → 提交审核。
- 长表单内容：APK 上传（解析版本、特性、签名）、功能特性、标签、英文商店文案、图标/海报/截图（图标 1024²、宽海报 2560×1440、方形海报 1024²、详情图 4–7 张 2560×1440）、隐私政策 URL、IARC 证书 ID 和邮箱、价格、审核备注。
- 提交前必须绑定联系邮箱（邮箱验证码，可用 Gmail MCP 读验证码）。第一次提交失败时先看是不是邮箱没绑。
- 全球商店不需要版号、软著、备案，只要 IARC 和隐私政策。
- IARC 问卷在 `web.iarcservices.com` 托管表单里填写，拿到证书 ID。

## 6. 合规与市场结论（已查证，来源在对话记录里）

- **Vibe Lab**：官方写明无需组织认证，不要求版号/软著，通过内容审核即可，通常 24 小时内可见。它只开中国大陆区。本身不能收费，只有曝光、荣誉、奖励等激励。
- **大陆商店**：软件著作权证书和应用备案号**必填**；游戏版号只有"带内购"的游戏必填（表单规则）。一次性付费算不算内购、是否仍需版号，文档没写清楚，社区说法是买断制也要版号。要问清楚就在后台提工单。
- **软著**：个人可自己在中国版权保护中心官网办，官费 0 元，受理后 60 天内审查，补正 30 天；2026-03-15 起新版申请表要求手抄"未使用 AI 开发编写代码…"承诺，失实计入失信名单。AI 辅助开发的项目写不了这句，所以没有走软著，也没有做第三方电子软著（也没确认 PICO 是否接受）。
- **备案**：个人可办，免费；要境内云服务器（包年包月 ≥3 个月）和实名域名，首年约 100–180 元；初审 1–2 个工作日，管局最长 20 个工作日，整体 3–22 个工作日；还要 30 日内做公安联网备案。服务器或域名过期会导致备案被注销。
- **没有找到"AI 开发的游戏不能上架"的规则**，限制只出现在软著申请表的声明里。
- **全球区用户量小**：PICO 累计出货约 210 万台（含中国），月活估计 50 万，全球份额约 5%–6%，海外是欧洲和日韩，没有美国消费级。VR 市场整体在收缩。
- **国行头显访问不了全球商店**。有社区换区方法（换区 APK、PicoAreaHelper、刷全球固件），会恢复出厂、可能被系统更新改回、无官方支持。用户自己玩直接侧载 APK 或用 Vibe Lab 即可，不需要换区。
- **赚钱**：商店支持付费下载/内购/订阅，大陆个人用抖音 UID 收款，海外收入扣 10% 新加坡预提税。分成比例没查到公开数字。
- 比赛规则：获奖作品要在 Vibe Lab 保持可下载，擅自下架可能追回奖金；已有作品参赛要有重大迭代并说明差异。

## 7. 浏览器自动化经验（cursor-ide-browser MCP）

- 控制台是 React + Ant Design，改输入框要用原生 setter：`Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set.call(el, v)`，再派发 `input` 和 `change` 事件。
- Ant Select：对 `.ant-select` 触发 mousedown，选项在 `.ant-select-dropdown`。
- DOM 的 `.click()` 有时不触发处理函数（比如"获取验证码"），要用 `browser_mouse_click_xy` 真实点击。
- 上传文件：用 DataTransfer 往 `input[type=file]` 注入。大文件（49 MB APK）分块 base64，用 `$file:/path` 参数替换，在页面内算 SHA-256 校验。每传完一个文件，后面的 input 下标会变，要重新计算或倒序上传。
- 表单有重复弹窗时，先限定到包含目标控件的弹窗容器再按下标取字段。
- 读邮件验证码用 Gmail MCP（`plugin-gmail-gmail`）。
- 提交结果用 `.ant-message-notice` 和 `.ant-form-item-explain-error` 读取。

## 8. 本仓库清理说明

- 保留：`unity/`（源码）、`store/`、`tools/`、`web/`（隐私页和 Pages 部署）、`docs/`。
- `.cert/` 是 WebXR 局域网调试用的自签证书，已在 `.gitignore`，只影响 `tools/serve_https.py`。
- 本机 `~/unity-dl` 里 8 GB 的 Unity/安卓模块安装包已删除（服务器 `/root/unity-work/editors` 已装好，需要时可从 Unity 官网重新下载 6000.0.85f2）。保留 `apk/` 和 `suno/`。
