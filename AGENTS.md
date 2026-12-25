# AGENTS.md — YuumiX 开发强制约定

> 本文件对本仓库的**所有**代码改动生效，优先级高于个人偏好与"看起来能跑"。
> 技术栈固定：**WinUI 3（Windows App SDK 2.6.x）+ Microsoft.UI.Reactor 0.1.0-preview.19 + .NET 11**。
> 目标是**原生 Fluent Design**：字号、颜色、圆角、间距、控件一律走框架语义层，不手搓视觉。
> 详细方案见 `docs/internal/docbak/ui-native-fluent-plan.md`；架构决策见 `docs/internal/docbak/architecture.md` 的 ADR 系列。
> **注意**：`docs/internal/` 在 `.gitignore` 中，不随仓库分发（`docs/` 用作 GitHub Pages 站点目录），上述及下文引用的文档仅作者本地可见；
> 克隆仓库的人以本文件为准。

---

## A. Reactor API 查询规则（强制，先于一切编码动作）

> **触发条件**：本次任务要新增或修改任何 Reactor 元素（工厂调用、修饰符、Hook、Element record 成员）。
> **强制动作**：写代码前**必须**先查 API 索引确认符号存在。
> **禁止**：凭记忆写出 Reactor API 名——包括 `UseResource`、`UseReducer`、`RequestedTheme`、`WithKey`、
> `IsEnabled`、`TextWrapping` 这类"看起来显然"的。写错的名字要么编译失败，
> 要么**静默降级**（如 `IconData` 遇到 SVG 直接吞掉、`.Set` 补写受控值被池回收冲掉），
> 后者更危险：编译零告警，功能不对。

**常用入口**（与 `Directory.Packages.props` 版本严格一致，勿用其它版本）：

当前环境可直接查同版本用户级副本 `~/.workbuddy/skills/reactor/skills/`（镜像 `~/.agent/skills/reactor/skills/`，`mur.exe` 位于 `~/.workbuddy/skills/reactor/bin/x64/mur.exe`）；若 NuGet 包内携带 `agentkit/plugins/reactor/skills/`，以包内副本为准：

```
~/.workbuddy/skills/reactor/skills/
（包内真源若存在：~/.nuget/packages/microsoft.ui.reactor/0.1.0-preview.19/agentkit/plugins/reactor/skills/）
```

| 要查什么                                       | 读哪个文件                               |
| ---------------------------------------------- | ---------------------------------------- |
| 工厂 / 修饰符 / Hook 签名是否存在、诊断 ID     | `reactor-dsl/references/reactor.api.txt` |
| 视觉、无障碍、高对比度规则、代码审查清单       | `reactor-design/SKILL.md`                |
| 异步数据 hook（`UseResource` / `UseMutation`） | `reactor-async/SKILL.md`                 |
| 截图 / 元素树 / 状态诊断（`mur` 用法）         | `reactor-devtools/SKILL.md`              |
| 分析器诊断 ID ↔ 构建错误对照表                 | `reactor-build-and-check/SKILL.md`       |
| 可编译示例                                     | `reactor-recipes/references/*.cs`        |

**查法**：用 `Grep` 定位到具体行，**不要整文件读入**（`reactor.api.txt` 有 6400+ 行）。

**已安装的用户级副本**（与包同版本；`mur` CLI 在其中，且已加入用户级 `PATH`）：

```
~/.workbuddy/skills/reactor/   （镜像副本：~/.agent/skills/reactor/）
├── SKILL.md                   # 扁平单文件版（上游标注 legacy）
├── skills/                    # 扁平 .md：design.md / async.md / devtools.md / reactor.api.txt …
├── bin/x64/mur.exe            # Reactor Devtools CLI（直接调 `mur` 即可）
└── install-skill-kit.ps1
```

> 本机还有一份同内容的**包内副本**（`agentkit/plugins/reactor/skills/`），两者同源于上游 `plugins/reactor/skills/`。
> 包内副本随 `Directory.Packages.props` 的版本走，**以它为准**；用户级副本是给人读的 convenience 副本。
>
> **本仓库优先于上游技能文档**：上游推荐 `Heading`/`SubHeading` 工厂与 `ScrollView` 滚动容器，
> 本仓库分别禁用（见 §1、§5.5），**冲突时以本文件为准**。

---

## B. 符号搜索与重构规则（Roslyn 优先）

- **强类型符号查找与重命名必须使用 Roslyn skill**：
  - 查找符号引用（含 `var`、目标类型 `new()`、集合表达式、LINQ/Lambda 推导、Reactor 链式扩展方法、重载决议）以及跨文件/跨项目重命名时，**必须使用 Roslyn skill**，禁止仅用 `grep` + 纯文本替换。
  - 加载工程上下文时以 `YuumiX.slnx`（`-p:Platform=x64`）为准；若当前 Roslyn 工具链不支持 `.slnx`，则按需加载目标 `.csproj`（同样带 `Platform=x64`）。
- **允许直接用 `grep` 的场景**：
  - 查阅纯文本索引（如 `§ A` 查 `reactor.api.txt`）或执行 `§ 0` 的模式级兜底自检。
- **Roslyn 重构后的盲区兜底检查**（需人工或 `grep` 复核）：
  - `src/YuumiX.App/BannedSymbols.txt`、`tests/YuumiX.SourceScan.Tests/GateWhitelist.json` 与 `GateRules.cs` 中的符号/模式字符串；
  - 反射或字符串硬编码、JSON/配置/i18n 键名、未激活的条件编译分支（如 Debug/Release 差异）以及 `AGENTS.md` 等文档引用。
- **修改后门禁**：
  - 涉及符号重命名、签名调整或序列化类型变更后，必须执行 `§ 0` 门禁（`mur check`、`dotnet build ... --no-incremental`、`SourceScan.Tests`）及对应单元测试。

---

## 0. 提交前必过的门禁

```bash
mur check src/YuumiX.App/YuumiX.App.csproj -- -p:Platform=x64                            # Reactor 官方构建+分析器门禁（含 → try: 修正建议）
dotnet build src/YuumiX.App/YuumiX.App.csproj -p:Platform=x64 --no-incremental           # 全量构建校验，必须 0 警告 0 错误
dotnet test tests/YuumiX.SourceScan.Tests/YuumiX.SourceScan.Tests.csproj -p:Platform=x64 # 模式级规则必须全绿
dotnet test tests/YuumiX.App.Tests/YuumiX.App.Tests.csproj -p:Platform=x64               # UI 行为与状态机单元测试必须全绿
```

> 以上四条是**主门禁**，已落地为构建期 / 测试期自动拦截：
>
> - 符号级：`Microsoft.CodeAnalysis.BannedApiAnalyzers` + `src/YuumiX.App/BannedSymbols.txt`
>   （禁 `ScrollView`、`FontWeights`、`ContentDialog.ShowAsync`、`SyncWinUiAccentResources`），
>   配合 App 项目 `TreatWarningsAsErrors`，引用即构建失败
>   （`REACTOR_THEME_001` 是既有 `NoWarn` 例外，新增例外须评审）。
> - 模式级：`tests/YuumiX.SourceScan.Tests` 扫源码拦截硬编码 8 位 ARGB、字号字面量、直接调用 `.FontWeight(...)` / `new FontWeight(...)`、非 4 倍数布局间距（1–7px 整数光学微调除外）、
>   裸字形字体名、从文案反推状态；存量白名单见 `GateWhitelist.json`，目前为空。
> - SignalR 语义门禁：同一测试项目的 `SignalRPayloadTests` 扫描 App/Core 实际调用，核对源生成载荷元数据（§12.7），不使用 UI 存量白名单。
> - 暂无自动门禁、靠评审把关：空 catch（§10）、`.CornerRadius(数字)` 字面量（§3）。

以下七条 grep 是**兜底自检**（主门禁失效或换环境时跑），应保持为 0：

```bash
grep -rn "FontSize([0-9]" --include=*.cs src/YuumiX.App | wc -l          # 目标 0
grep -rn "FontWeights\.Bold\|\.Bold()" --include=*.cs src/YuumiX.App | wc -l # 目标 0（标题用 Title 工厂，禁止 Bold 700）
grep -rn "FontWeights\." --include=*.cs src/YuumiX.App | wc -l           # 目标 0（字重见 §1.1，禁止手写 FontWeights 常量）
grep -rn "Heading(" --include=*.cs src/YuumiX.App | wc -l                # 目标 0（统一用 Title / Subtitle，禁用 Heading / SubHeading）
grep -rn 'statusText != "' --include=*.cs src/YuumiX.App | wc -l         # 目标 0（禁止文案反推状态）
grep -rn "SyncWinUiAccentResources" --include=*.cs src | wc -l           # 目标 0（禁止覆盖系统强调色）
grep -rn "ScrollView(" --include=*.cs src/YuumiX.App | wc -l             # 目标 0（滚动容器只允许 ScrollViewer，见 §5.5）
```

---

## 1. 排版：只用语义工厂，禁止裸字号

**禁止**：`TextBlock(x).FontSize(13.5).FontWeight(FontWeights.SemiBold)`、任何 `.FontSize(...)` 字面量、`FontWeights.Bold` 或 `.Bold()` 修饰符、`Heading(...)` / `SubHeading(...)` 工厂。

**必须**从 Reactor 排版工厂里选（括号内为实际字号/字重）：

| 场景                       | 工厂                             |
| -------------------------- | -------------------------------- |
| 角标、时间戳、次要说明     | `Caption(x)`（12 / Regular）     |
| 正文、列表主文本、表头     | `Body(x)`（14 / Regular）        |
| 卡片标题、强调标签、设置/工具卡片流分组小标题（须加 Level2） | `BodyStrong(x)`（14 / SemiBold） |
| 强调正文                                                      | `BodyLarge(x)`（18 / Regular）   |
| 大分区标题、仪表盘二级标题（须加 Level2）                      | `Subtitle(x)`（20 / SemiBold）   |
| 页面标题、对话框标题       | `Title(x)`（28 / SemiBold）      |
| 首屏主标题（每页最多一个） | `TitleLarge(x)`（40 / SemiBold） |

> 需要 WinUI 命名样式（含行高等完整 setter）时用 `.ApplyStyle("BodyTextBlockStyle")`，
> **不要**用 `FontSize` 模拟。除 `Caption()` 是纯 `FontSize = 12` 预设外，其余工厂（`Body`/`BodyStrong`/`BodyLarge`/`Subtitle`/`Title`/`TitleLarge`/`Display`）底层均映射到对应的 `XxxTextBlockStyle`；需要完整 Caption 样式时请显式调 `.ApplyStyle("CaptionTextBlockStyle")`。
> `Heading`（28 / Bold 700）、`SubHeading`（20 / SemiBold 600）是 Reactor 自带的便捷封装，并非弃用 API，且会自动带上 `HeadingLevel` 1/2。
> 但 `Heading` 与 `Title` 同级却字重不同（700 vs 600），会造成同一级标题两种观感——页面标题固定用 `Title`、二级标题固定用 `Subtitle`，禁止使用 `Heading` / `SubHeading`。
> 因 `Title`/`Subtitle` **不会**自动设置标题层级：**用作页面/分组标题时必须手写 `.HeadingLevel(AutomationHeadingLevel.Level1/Level2)`**（见 §4、§6）；若仅借用 `Title`/`Subtitle` 渲染统计卡大号数值或大号符号/Emoji，则**禁止**附加 `HeadingLevel`，以免污染读屏软件的标题大纲。

**最小字号 12px**。任何小于 12 的设计意图一律改为 12 + 降低字重/提高对比度解决，不得靠缩字号；承载 12px 文本的微缩徽标/角标容器尺寸必须留足余量（避免把 12px 文本塞入过小的固定宽高容器导致贴边或裁切）。
**文本缩放与截断省略红线**：文本与按钮/输入类控件优先使用 `MinHeight(32)` 而非固定 `Height(<32)`，避免 Windows「辅助功能 → 文本大小」调大时裁字；**禁止**在 `HStack` 内对文本使用 `TextTrimming`（WinUI `StackPanel` 对主轴给无限宽，省略号永不触发），需要截断省略必须改用 `Grid` + `GridSize.Star()` 列约束宽度。
**禁止删除/绕过** `docs/internal/docbak/ui-native-fluent-plan.md` §5.1 的映射表自行发明新档位。

### 1.1 字重：不许手写 `FontWeights.*` 或 `.Bold()`

工厂里**没有 12px 加粗档位**（`BodyStrong` 是唯一带 Strong 的工厂，14px）。所以各字号想强调只有以下合规路径：

| 内容类型                                                             | 做法                                                                                         |
| -------------------------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| 12px 中文 / 运行时多为中文的动态文本（昵称、段位、道具名、按钮文字） | **去字重**，层级改由 `Theme.PrimaryText` vs `Theme.SecondaryText` 对比度 + 既有边框/底色承担 |
| 12px 纯数值、纯拉丁符号（KDA 数值、等级角标、胜率百分比）            | 用官方修饰符 `.SemiBold()`（`TextBlockElement.SemiBold()`），保留强调观感                    |
| 14px 需要强调                                                        | 换 `BodyStrong(x)` 工厂，不要对 `Body(x)` 叠 `.SemiBold()` 或 `.FontWeight(...)`             |
| 18px 需要强调                                                        | 用 `BodyLarge(x).SemiBold()`（注：`Subtitle`/`Title`/`TitleLarge` 已内置 SemiBold，勿重复调） |

**为什么 12px 中文默认不加粗**：微软雅黑（Microsoft YaHei UI）仅含 Light / Regular / Bold 三个物理字重而无独立 SemiBold（600）字库，且 12px（100% 缩放下仅 12×12 像素）汉字笔画密集、内部留白极小，加粗容易导致多笔画汉字粘连发糊——
这正是工具页/设置页取消小字中文加粗后观感变好的原因（`refactor(ui): 移除自定义字体栈，工具页排版对齐原生 Fluent`）。

**同级并列文本字重必须统一**：同一行表头、同一组并列标签（如同时含中文列与 `#`/`Tier`/`KDA` 列的表格头）必须使用相同字重，**禁止**因某几列刚好是拉丁字母就单独加 `.SemiBold()` 造成同行粗细割裂。

**禁止**手写 `.FontWeight(Microsoft.UI.Text.FontWeights.*)`、`new Windows.UI.Text.FontWeight(...)`、`.FontWeight(...)` 或 `.Bold()`：字重是框架语义层的概念，
应走工厂或 `.SemiBold()`；手写常量或直接构造 `FontWeight` 既绕过类型阶与 `BannedSymbols.txt` 门禁，也让「哪些小字该加粗」失去可审的依据（已由 `SourceScan.Tests` 的 `FontWeightDirect` 规则拦截）。

### 1.2 文字渲染：浏览器兜不了的底，必须自己守

Vue/网页里字体回退、字重合成、亚像素渲染都由浏览器兜底；WinUI 直连 DirectWrite 且做像素对齐，任何一处没对齐文字就发虚。历史三次踩坑（启动期写 `Application.Resources` 注入全局字体崩溃 `76a6716` + 自定义西文字体 `Outfit` 缺 CJK 与 600 字重导致混排错位 `cfebd0a`、12px 中文加粗发糊、ScrollView 亚像素虚化）全是这一类。因此：

- **禁止向 `Application.Current.Resources` 直接写入字体资源或注入缺字重/缺 CJK 的自定义字体栈**：WinUI 3 的 `Application.Resources` 绑定了 `themeresources.xaml` 的 `Source`，直接写本地键值会抛 `Local values are not allowed` 崩溃；且无 CJK 字形或缺少 600 字重的西文字体（如仅 400/700 的 `Outfit`）会导致同行内西文与回退中文粗细、基线错位。系统默认 Segoe UI Variable + 中文回退已是最优；任何"统一品牌字体"或根容器字体调整先按 §8 反问是否产品决策。
- **尺寸、偏移、圆角一律整数像素**，禁止小数——亚像素位置会让 DirectWrite 失去像素网格拟合。
- **禁止对文字容器手写 `Keyframes`/Composition 的 Scale / Translation 动画**（动画期间文字脱离像素网格，结束时也可能停在半像素上）；页面级原生 `NavigationTransition.Entrance()` 由框架在过渡结束后回归像素网格，具体动效边界见 §5.19。
- 观感类改动必须用 Reactor devtools 截图对比验证，不要肉眼反复试、更不要靠改字号/字重"救"清晰度。
    - **Devtools 能力已接入（Debug-only）**：`YuumiX.App.csproj` 有 `'$(Configuration)' == 'Debug'` 条件项组，
      含 `Microsoft.UI.Reactor.Devtools` 包引用 + `<RuntimeHostConfigurationOption Include="Reactor.DevtoolsSupport" Value="true" Trim="true" />`。
      `0.1.0-preview.19` 起上游已将 `Microsoft.UI.Reactor.Devtools` 标记为 deprecated（Debug-only 引用不触发 `REACTOR_DEVTOOLS_001`），仅保留用于 VS / VS Code 组件预览宿主。
      Release 由 Reactor 包自带的 targets 兜底为 `false`（包内默认 `Value="false"`，last-write-wins），且**不携带** devtools dll。
    - **启动方式**：命令行 `dotnet run --project src/YuumiX.App/YuumiX.App.csproj -p:Platform=x64 -- --devtools run` 用于组件预览宿主；常规运行与 UI 检查改用 WinUI DevTools（`winapp run . --devtools on`）。VS 中可选择 `YuumiX (Devtools)` profile（定义于 `Properties/launchSettings.json`）。
    - **CLI 门禁与调试**（直接使用官方工具，禁止编写临时 `.py` 脚本替代）：
        - 编译及分析器门禁（日常必跑）：`mur check src/YuumiX.App/YuumiX.App.csproj -- -p:Platform=x64`（`mur` 位于 `~/.workbuddy/skills/reactor/bin/x64/mur.exe`）
        - 运行时检查/截图工作流（`preview.19` 起上游已移除 `mur devtools`，改用 `winapp` CLI 0.9.0+）：
          - `winapp run . --devtools on`（带 WinUI DevTools 启动）
          - `winapp devtools inspect`（检查元素树与源码位置）
          - `winapp ui screenshot`（截图落盘）

---

## 2. 颜色：结构色走 `Theme.*`，业务色走 `palette`

| 类别                                       | 取值                                                                 | 例                                                                                                                                                                                                                                         |
| ------------------------------------------ | -------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| 结构色（文本、描边、卡片底、hover）        | **`Theme.*`**                                                        | `Theme.PrimaryText`、`Theme.SecondaryText`、`Theme.DisabledText`、`Theme.CardBackground`、`Theme.CardStroke`、`Theme.SubtleFill`、`Theme.Accent`、`Theme.AccentText`、`Theme.SystemCritical`、`Theme.SystemCaution`、`Theme.SystemSuccess` |
| 业务色（用户可配置：胜负、死亡数字、重开） | `palette.WinText/WinBg/LoseText/LoseBg/Remake*/LightDeath/DarkDeath` | 只允许出现在战绩相关视图                                                                                                                                                                                                                   |

规则：

- **禁止**在 `Pages/**` 与 `Controls/**` 新增 6 位（`#RRGGBB`）或 8 位（`#AARRGGBB`）硬编码颜色（游戏资产/品牌例外统一收口至 `Theming/`，并注明来源；主操作按钮一律走 `.AccentButton()` 跟随系统强调色；当前 6 位 Hex 存量仅剩 `Pages/Opgg/OpggVisuals.cs` 待迁移）。
- **禁止**覆盖 `SystemAccentColor*` / `AccentFillColor*` 等系统资源来"统一品牌色"——强调色由系统决定。
- `YuumiPalette` 只保留业务色派生；结构色字段只减不增。
- **强调色一律 `Theme.Accent` / `Theme.AccentText`**：旧的 `palette.Accent` 与 `ThemeColor` 配置项已清零，禁止复活；半透明强调底用 `Theme.SubtleFill` 等现成令牌。
- **禁止带透明度的手写 ARGB 充当结构色**（如 `"#20808080"` 当描边）：高对比度模式下全部失效，还会盖住 Mica；描边一律 `Theme.ControlStroke` / `Theme.CardStroke` / `Theme.DividerStroke`。
- 深色/浅色/高对比度三态必须同时成立：凡是"浅色下发白""深色下发黑"的写法，一律视为 bug。
    - **高对比度（HC）当前状态**：全仓已在多处页面/浮层接入 `UseHighContrast()` 用于动效守卫与透明度降级，但 `HighContrastAdjustment` 仍保持默认 `Auto`（未建独立 HC 主题字典），结构色靠 `Theme.*` 语义令牌由 WinUI 自行解析到系统色。
    - **若要补 HC 适配**，官方推荐做法（不是禁用 HC）：`Application.Current.HighContrastAdjustment = ApplicationHighContrastAdjustment.None`。
      其语义是**关闭框架的强制文字色覆盖与不透明背板**（Auto 模式下框架会忽略自定义前景色、
      给文字垫不透明底板、忽略非零 Opacity），让应用自己的 `ThemeResource` 对比主题配色透出来。
      若应用已在主题字典里正确配了 `HighContrast` 项，就设 None；否则保持默认 Auto 更安全。
    - HC 下的硬约束：**只用 8 个系统色刷**（`SystemColorWindow/WindowText/Highlight/HighlightText/ButtonFace/ButtonText/GrayText/Hotlight`），
      禁止硬编码颜色、禁止任何 Opacity、禁止渐变动画；可交互卡片要加 `SystemColorHighlightColor` 描边，
      flyout/对话框/卡片描边在 HC 下用 2px。

**取舍**：业务色与结构色语义重叠时（如胜率着色），优先语义色（`Theme.SystemSuccess/Caution`），而非业务色板。

---

## 3. 圆角与间距：只有两档圆角，4px 网格

- 控件级（按钮、输入框、徽标）：`YuumiTheme.ControlRadius`（4），对应系统资源 `ControlCornerRadius`；**严禁**将按钮、步进器等输入控件误用为 8px `OverlayRadius`。
- 容器级（卡片、对话框、浮层）：`YuumiTheme.OverlayRadius`（8），对应系统资源 `OverlayCornerRadius`
- 头像/等级环等胶囊元素的第三档是 `YuumiTheme.PillRadius`。
- **禁止**在 `.CornerRadius(...)` 里写数字字面量（当前存量为 0，由此保持）；需要主题资源形态时用 `ThemeResource.CornerRadius("ControlCornerRadius")`。
  注意 `Theme.ControlCornerRadius` 在 Reactor API 中**不存在**，不要猜。
- 间距以 4px 网格为基准：4/8/12/16/20/24/32，禁止 9、10、11、13、14、15 这类数值。
  1–7px 的**整数**保留给控件内边距、图标/文字微间距等光学微调（WinUI 按钮默认 `Padding(8,5,8,6)` 即属此类）；小数一律禁止（亚像素偏移会让 DirectWrite 失去像素网格拟合）。
  该约束管的是元素之间的节奏与控件内边距，**不约束控件自身尺寸**（`Width`/`Height`/`Min*`/`Max*`）：图标/头像的 18/22/30 等尺寸由资产与内容推导，新增非标准尺寸须注释来源。
  存量已清零，由 SourceScan 测试 `SpacingOff4Grid` 拦截。
- 卡片内边距统一 `16`（`SettingsCard` 已内置，无需手写）。

---

## 4. 控件：设置/工具类界面必须用 SettingsCard / SettingsExpander

- 设置项、工具箱开关一律用 `Controls/ToolkitControls.cs` 暴露的 `SettingsCard` / `SettingsExpander`。
- **禁止**再手写 `Border(...).CornerRadius(8).Background(Theme.CardBackground).WithBorder(Theme.CardStroke, 1)` 组合出来的"伪卡片壳"，也禁止用 `Button` 包裹整行来做可展开卡片。
- 需要纯视觉容器时优先用 Reactor 自带 `Card(Element)` 工厂（已内置背景 + 1px 描边 + 8px 圆角 + 16px 内边距）。
- 卡片状态用强类型枚举（`SettingStatus`），**禁止**从显示文案反推（`statusText != "未启用"` 这类写法一律不通过评审）。
- 分组标题必须 `Subtitle(title).HeadingLevel(AutomationHeadingLevel.Level2)`，禁止用 `TextBlock` + 字号模拟。设置页卡片分组小标题允许使用 `BodyStrong(title).HeadingLevel(AutomationHeadingLevel.Level2)`（对齐 Win11 原生设置与 Tailscale 的视觉层级，仍走语义排版工厂与 Level2 无障碍大纲，严禁裸字号）。
- **`SettingsExpander.Items` 内部子项必须为 `SettingsCard`**：CommunityToolkit 的 `SettingsExpanderItemStyleSelector` 返回固定 `TargetType = typeof(SettingsCard)` 的样式，传入非 `SettingsCard`（如裸 `VStack`）在展开实例化时会在原生 XAML 触发 `COMException 0x800F1000` 导致进程直接闪退（`0xc000027b`）。整块表单请用 `SettingsCardKit.ContentCard` 承载，多张子卡片必须拆为 `SettingsCard[]` 传入，严禁外层多包一层 `VStack`。
- **`SettingsExpander` 展开区优先使用多张标准 `SettingsCard` 子卡片**（铺满全宽、自带原生分隔线与右缘控件对齐）；仅当确需承载整块自定义表单（如取色器、Markdown 发布说明）时才使用 `SettingsCardKit.ContentCard`，禁止把多行列表项硬塞进单块未撑满的 `ContentCard`。
- **设置/工具类页面骨架与节奏**：采用「固定页头（`Row 0`，`Padding(24, 24, 24, 12)`）+ 满宽独立 `ScrollViewer`（`Row 1`，禁用横向滚动，`Padding(24, 8, 24, 48)`，`.IsTabStop(true)`）」，确保导航切页时页面主标题 `(X, Y)` 坐标对齐；同组 `SettingsCard` 间距 `4px`，分组标题到首卡 `8px`，分组之间 `28px`；一级设置卡配单色 `SettingsCardKit.Glyph(Icons.Xxx)`，二级子卡不配图标。
- **原生输入控件红线**：除既有历史兼容封装（`PixelComboBox`、`CompactStepperControl`）外，**禁止再手写自绘基础输入控件或卡片壳**，其余下拉、按钮、开关、输入框、对话框一律使用 WinUI 3 / CommunityToolkit 原生控件。
- **危险/不可逆操作不要手搓红色按钮**：WinUI 没有内置 danger 按钮样式，深色主题 `SystemFillColorCriticalBrush` 是浅粉色、压白字几乎不可读。用普通按钮 + `ContentDialog` 二次确认；确需红色时前景色必须按主题分别取值，禁止写死 hex。
- **按钮轻量级样式红线**：**禁止**在 `Button` 上直接写本地 `.Background(...)` / `.BorderBrush(...)` 覆写交互态（会吞掉模板的 `PointerOver` / `Pressed` / `Disabled` 视觉状态）。主操作一律走 `.AccentButton()`（禁止写死品牌色主按钮）；次要/卡片/页签/筛选/着色表面按钮一律走 `.SubtleButton()` 或 `Theming/ButtonStyleExtensions.cs`（`GhostButton` / `GhostCriticalButton` / `CardSurfaceButton` / `SelectableTabButton` / `SelectableCardButton` / `TintedSurfaceButton`），完整覆盖四态资源。
- **浮层质感与原生提示控件红线**：下拉面板、Toast、右下角公告等浮层，统一使用 `FlyoutPresenterBackground` + `SurfaceStrokeColorFlyoutBrush` + `.Translation(0, 0, 32)` + `BackgroundSizing.InnerBorderEdge` + `ThemeShadow`（消除扁平网页感）；页面内联警告/错误/缓存提示条一律使用原生 `InfoBar`（`IsOpen = true, IsClosable = false`），**禁止**手写 `Border + HStack + Warning 图标`。

---

## 5. Reactor 使用硬约束（违反会编译通过、运行崩溃或观感退化）

1. **元素必须通过工厂创建**：`TextBlock(...)` / `SettingsCard(...)`，禁止 `new XxxElement(...)` 直接构造 record。Reactor 的 handler 注册是惰性的，直接 new 会在挂载时抛 `No handler is registered for element type`。
2. **`with { }` 后不能直接链式修饰**：写成 `(Xxx(...) with { ... }).Modifier(...)`，或把回调写进 `with` 初始化器。
3. **对话框一律声明式**：`ContentDialog(title, content, primary) with { IsOpen = state, ... }`，禁止 `ShowAsync()`（分析器 `REACTOR_DIALOG_001`）。
4. **走 `IconData`/`ImageIcon` 的图标用位图 PNG**：`IconResolver` 解析成 `ImageIcon + BitmapImage`；`Image()` 会按 `.svg` 扩展名改用 `SvgImageSource`（静态支持良好，动画/动态支持有限），两条链路不要混用。需要 SVG 图标时先光栅化（如 `Assets/opgg-nav.png`）。
5. **滚动容器一律用 `ScrollViewer`，禁止 `ScrollView`**：`ScrollView` 把内容放在 `ScrollPresenter` 的独立 Composition Visual 上，靠浮点 `Visual.Offset` 驱动，**绕过 XAML 布局取整** → 内容落在亚像素位置 → DirectWrite 失去像素网格拟合 → **该滚动区内所有文字整体发虚**（笔画变胖、边缘过渡带约翻倍；实测归一化梯度 0.26 vs 0.40）。编译通过、零告警，只在观感上退化（上游同类现象：microsoft-ui-xaml#1579）。
    - 诊断判据：同一窗口内，滚动区**外**的元素（侧边栏图标、裸 `Border` 里的按钮）明显更锐利；与字号、字重、颜色、字体、运行时版本全部无关，改这些只会空转。
    - 焦点约定：承载表单的 `ScrollViewer` 加 **`.IsTabStop(true)` 修饰符**，**不要** `.Set(sv => sv.IsTabStop = true)`（控件走池回收，`Set` 写入会被重复执行并触发 `REACTOR_MOD_002`；`REACTOR_POOL_001` 在 `preview.19` 中已合并为 `REACTOR_MOD_002`）。否则点空白会把焦点下发给第一个输入框（microsoft-ui-xaml#597）。
6. **`NavigationView` 使用 `Auto` 模式配顶部 `TitleBar` 切换按钮，`IsPaneOpen` 初值与跨断点缩放必须由 `NavigationPaneState` + `Loaded` / `DisplayModeChanged` 协同校正**，避免渲染期直接赋初值引发首帧闪烁或窄窗覆层污染持久化偏好（详见 `AppShell.cs` 与 `ShellNavigation.cs` 现有实现）。
7. **事件订阅走 `OnMountAdd` / `OnUnmountAdd`，委托用 `UseRef` 缓存成同一实例**（`-=` 才能摘得掉）。
   在 `.Set(c => c.Event += h)` 里订阅会随每次重渲染叠加，触发 `REACTOR_EVENT_001`（见 §5.12）。
8. **`DispatcherQueue.TryEnqueue` 优先级参数在前**：`(priority, callback)`。
9. **`SettingsExpander.Items` 子项必须为 `SettingsCard`**：详见 §4（违反会 `COMException 0x800F1000` 闪退）。`SettingsCardKit.Expander` 已内置自动归一化兜底。
10. **渲染状态不得用类字段 + 强制重渲染**（`_renderTick` + `setTick(++_renderTick)`、`_proxyDraft` 这类模式）：草稿值用 `UseState`；配置对象用不可变 record + `UseState`/`UseReducer`；非渲染数据用 `UseRef`。命令式"踢一下"刷新会让状态来源不可追溯。
11. **异步数据走 `UseResource` / `UseMutation`**（详见 `agentkit/plugins/reactor/skills/reactor-async/SKILL.md`）：读数据自带取消、加载/出错状态、缓存与重试；写操作用 `UseMutation`。禁止每页手写 `Task.Run` + 自维护 loading/error（存量约 20 处，主要散在 `ReplayButton`、`SavedPlayersLoaders`、`NoticePopupView`、`SearchEffects` 等；`AppShell` 只有 1 处，`AppHost` 的启动期后台任务不在此列），组件卸载后请求必须自动取消，禁止新增 `async void`。
12. **禁止在 `.Set()` 里挂事件或补写受控值**：控件走池回收，`Set` 每次重渲染都会重放，`Tag` 守卫不可靠（SearchPage AutoSuggestBox 的教训）。事件挂载用 `OnMountAdd`/`OnUnmountAdd` + `UseRef` 缓存委托（照 `AppShell` 现有做法）；受控值（如 ComboBox 选中项）走工厂参数，若确属 Reactor 缺陷则收成统一辅助方法，不要散在各页 `.Set()` 里补写。
13. **导航参数走路由对象，禁止全局单例 payload**（曾有 `CareerNavigationPayload` / `SearchNavigationPayload` 这种一边 Set 一边 Consume 的可变单例，有时序问题，现已清除，禁止复活）：`AppRoute` 已是 record 层级（如 `CareerRoute(string? Puuid, ...)`），新增页面参数一律加在对应路由 record 上。
14. **字形图标、Emoji 与字体族**：图标字体统一使用 `Icons.FontFamily`（即 `"Segoe Fluent Icons, Segoe MDL2 Assets"`，Win10 未内置 Fluent 图标字体，只写前者会渲染成方框）；等宽字体统一使用 `Icons.MonoFontFamily`（`"Cascadia Mono, Consolas"`，禁止 `monospace` 等 CSS 关键字，在 WinUI 中不是合法字体名会被静默丢弃）。字形码与字体族字符串集中在 `Icons` 静态类，业务页面与通用控件禁止散落 `\uE...` 字面量或手写 `.FontFamily("...")` 字符串字面量。**禁止在标题、按钮、下拉选项、徽标中混用彩色 Emoji（如 `📦 🔑 💎 🔵 🔶 🎁 🛡️ 🎨`）充当 UI 图标**，一律使用 `Icons.*` 单色字形或 8px 纯几何语义圆点。
15. **Hook 依赖不许传新分配的对象**（分析器 `REACTOR_HOOKS_004`）：`UseEffect(fn, (a, b))` 这类元组、数组、lambda 都是每次渲染新分配 → 依赖判定永远不相等 → 效果每帧重跑。要么传标量 key，要么 `UseMemo` 缓存，要么把变量提到字段。存量写法一律用标量（`0` 表示挂载一次）。
16. **引用类型状态禁止原地修改**（分析器 `REACTOR_HOOKS_010`）：setter 走 `EqualityComparer<T>.Default` 比较，**同一实例比较相等** → 不排重渲染。`setItems(items)` 后再 `items.Add(x)` 等于什么都没做；必须传新值（`setItems([.. items, x])`）。setter 是 `Action<T>` 而非函数式更新，**禁止** `setItems(prev => ...)`。
17. **主题覆盖：常规元素用 `.RequestedTheme(...)` 修饰符，`ContentDialog` 沿用 `.DialogTheme(...)`（`YuumiTheme.DialogTheme`）或 `.RequestedTheme(...)`**：
    - 常规元素走 `.RequestedTheme(...)`（分析器 `REACTOR_THEME_003`），不用 `.Set(...)`（违反 §5.12）。
    - **`ContentDialogElement` 说明**：`0.1.0-preview.17` 起 `ContentDialog` 默认自动跟随声明处的 `ActualTheme`，且 `.RequestedTheme(...)` 已直接转发至真实弹窗；同时 `.Set(...)`（即 `.DialogTheme(palette.ElementTheme)`）仍在最后执行并生效，既有弹窗调 `.DialogTheme(palette.ElementTheme)` 保持兼容。
18. **页面缓存必须在 `AppShell` 统一开启，页面负责清理"一次性 UI 状态"**：
    - `NavigationCacheMode` 默认 `Disabled`，语义是「切走即卸载、切回即重建」，组件树连同全部 `UseState` 一起销毁。数据页因此每次切回都要从空态重走一遍取数链路（生涯页表现为每次闪一下「正在读取生涯数据…」）。
    - 唯一正确做法是 `NavigationHost(...) with { CacheMode = NavigationCacheMode.Enabled, CacheSize = 2 }`（见 `AppShell`，仅保活最近 2 个高频互切页面以控内存），**不要**在页面里另开或关闭；新页面默认自动获得缓存，不需要写任何代码。
    - 代价是组件实例常驻：**弹窗遮罩、确认框、「已复制」这类一次性 UI 状态会随 state 一起复活**。这类页面必须用 `UseNavigationLifecycle(onNavigatedFrom: ...)` 在离开时清空，委托用 `UseRef` 缓存成同一实例（否则每次渲染重注册），闭包要读的页面状态放 action ref（`??=` 只在首渲染创建一次，直接捕获 state 会永远读到初值）。
    - 反过来，若某页需要「每次进入都重置」（如查询页清空上次结果），也要在 `onNavigatedTo` 里显式重置——缓存不会替你做这件事。
    - 数据层缓存（`CareerService` / `MatchService` 的 TTL 与池）与页面缓存是两回事，都要有：页面缓存挡的是"状态清零"，服务缓存挡的是"重复请求"。
19. **原生页面动画与微交互边界**：
    - **顶级导航切页**：统一走 `ShellNavigation.ResolvePageTransition` → WinUI 3 原生 `NavigationTransition.Entrance()`（`reducedMotion || highContrast` 开启，或未连接 LCU 且位于共用 `LcuOfflineState` 占位的路由时抑制为 `NavigationTransition.None`）。
    - **浮层与组件级数据就绪动效**：仅允许 100–150ms 纯透明度淡入（守卫 `reducedMotion || highContrast`），禁止对文字容器手写 `Keyframes`/Composition 的 `Scale` / `Translation` 动画（见 §1.2）。
    - **禁止非原生弹跳**：不得给 `NavigationViewItem` 等原生控件强加弹簧缩放等自定义按压弹跳反馈。

---

## 6. 无障碍

- 每个交互控件必须 `.AutomationName(...)`；纯装饰元素 `.AccessibilityHidden()`。
- 标题层级：页面标题 `Level1`，分组标题 `Level2`，卡片标题按需 `Level3`。
- 图标按钮必须有 `ToolTip`。
- 禁止用颜色作为唯一信息载体（涨跌/胜负必须同时有符号或文字）。

---

## 7. 文件规模与结构

- `SettingsPage`/`ToolsPage` 这类聚合页只保留：状态编排、写回、滚动容器。
- 业务分节拆到 `Pages/<模块>/Sections/*.cs`，一个 `GroupHeader` 对应一个文件。
- 可复用的视觉构件（卡片壳、状态条、空态、加载态）放 `Controls/` 或 `Pages/<模块>/<模块>Visuals.cs`，禁止复制粘贴到第二个页面。
- 跨页面共享的提示/弹窗走全局宿主（`Composition/ToastHost`），禁止每个页面各写一套 toast 队列。

---

## 8. 主题与个性化边界

- 主题模式（浅色/深色/跟随系统）、Mica、战绩卡片配色、死亡数字配色 = **保留**的用户配置。
- **强调色不再由应用配置**：全局跟随系统 Accent。新增任何"品牌色"需求先反问是否为产品决策，不要默认加配置项。
- **业务色必须响应运行时主题切换**：`Theme.*` 会自动跟随，`palette.*` 依赖的 `IsDark` 不允许只读启动时的 `Application.Current.RequestedTheme`——"跟随系统"模式下运行中切换系统深浅，必须由根元素监听 `ActualThemeChanged` 写回实际主题并触发调色板重算，否则界面深浅混搭。
- **多窗口材质与主题闭环**：主窗口使用 `BackdropKind.Mica`，次级/工具窗口使用 `BackdropKind.MicaAlt`，且全部**动态跟随 `palette.MicaEnabled`**（禁止写死 `BackdropKind.Mica`）。任何独立窗口根组件必须完整实现主题三件套：订阅 `ThemeState` + 根元素 `.RequestedTheme(...)` + 监听 `ActualThemeChanged`（委托用 `UseRef` 缓存并在 `OnUnmountAdd` 配对解绑）。
- 配置统一存放在数据目录的 `config.json`（路径见 `YuumiX.Core/Runtime/RuntimePaths.cs`，即 `%APPDATA%/YuumiX`，与旧版 Yuumi 的 `%APPDATA%/Yuumi` 相互独立；首次启动若自己目录还没有配置，会从旧目录一次性复制配置与用户数据——config.json、saved_players.db、search_history.json，旧目录只读不写，见 `LegacyDataMigrator`）。
  新增配置项必须改 `AppConfig`（`YuumiX.Core/Persistence/AppConfig.cs`），且**不得丢弃未知键**（`JsonExtensionData`），否则会破坏与旧版的配置互通；敏感值不得写入仓库内任何文件。

---

## 9. 提交规范

- 中文 + conventional commit，带 scope：`feat(settings): ...`、`refactor(ui): ...`、`fix(tools): ...`；跨模块改动不带 scope。
- 一个批次一个提交，**不混合**"结构重构"与"视觉微调"。
- 禁止 `--no-verify`；禁止自动 `push`。
- 提交前 `git status` 确认没有误带构建产物（`bin/`、`obj/`、`.workbuddy/`、`docs/internal/` 均在忽略列表，其中 `docs` 需手动带出到 worktree）。

---

## 10. 代码改动纪律

- **外科手术式修改**：只改任务相关的行，不做顺手重排、不做无关格式化。
- 先读后改：改动前必须读过目标文件与相邻实现，确认没有既有约定被破坏。
- 任何"为了让它编译过"的临时 hack（`#pragma`、空 catch、`!` 压制、`TODO` 留下）都不允许进入主干。
  存量：App 层约 7 处裸 `catch`（其中 `SettingsPage`、`SearchLoaders` 各有一处完全为空），Core 侧另有约 33 处（`GameInfoService` 最集中）；新代码必须至少记日志或写明为何可忽略，存量按批次处理。
- 不确定时写注释解释**为什么**，不解释**做了什么**（代码本身说明做了什么）。

---

## 11. 工程目录结构

```
YuumiX/
├── src/YuumiX.App/                  # 应用宿主（WinUI 3 + Reactor）
│   ├── App.cs                       # 应用入口
│   ├── Assets/                      # 静态资源（图标、Logo、段位与分路图标）
│   ├── Composition/                 # 服务宿主容器（DI 入口 + UI 上下文 + 生命周期）
│   ├── Controls/                    # 通用组件（SettingsCardKit、LcuImage、Toast 等）
│   ├── Diagnostics/                 # 崩溃取证日志（CrashLogger）
│   ├── Navigation/                  # 路由 record 层级（AppRoute）与导航元数据
│   ├── Pages/                       # 功能页面（Home/Career/Search/GameInfo/SavedPlayers/Tools/Opgg/AramData/Bench/Notice/Settings）
│   ├── Services/                    # 平台服务（文件选择器等）
│   ├── Shell/                       # 主外壳（AppShell + 生命周期/标题栏/导航/更新红点模块）
│   ├── Theming/                     # 主题令牌与资源映射
│   └── Windowing/                   # 独立窗口宿主（OP.GG / 大乱斗板凳席 / 海克斯推荐）与统一 Win32 互操作
├── src/YuumiX.Core/                 # 核心领域层（禁止 UI 依赖）
│   ├── Assets/                      # 游戏资源映射与双级缓存
│   ├── Automation/                  # 对局自动化代理（接口化观察者分派）
│   ├── Common/                      # 颜色转换、事件流、代理 HttpClient 工厂等基础类型
│   ├── Diagnostics/                 # 轮转日志与诊断设施
│   ├── Features/                    # 业务服务（Match/Summoner/Career/GameInfo/Opgg/AramData/AramBench/Tools 等）
│   ├── Interop/                     # Win32 互操作
│   ├── Lcu/                         # LCU 进程发现、凭据解析、传输访问器、HTTP 与 WebSocket
│   ├── Localization/                # 多语言本地化服务与内置语言包
│   ├── Parsers/                     # JSON 数据解析器
│   ├── Persistence/                 # 配置原子读写、变更事件流、备份与迁移
│   ├── Realtime/                    # 云端实时通道（SignalR）
│   ├── Runtime/                     # 运行环境、存储路径与 Core 后台任务协调器
│   ├── Serialization/               # Native AOT 源生成 JSON 上下文（AotJson）
│   ├── ServiceRegistration/         # 按领域拆分的 DI 服务注册扩展
│   ├── Updates/                     # GitHub Releases 更新检查与就地替换
│   └── Upload/                      # 对局数据上传队列
├── tests/                           # 4 个测试工程（Core / App / SourceScan / Testing.Lcu）
├── tools/ScreenCapture/             # 开发辅助（窗口前置 + 截图比对）
├── docs/                            # GitHub Pages 站点目录；内部文档在 docs/internal/（本地，不入库）
├── Directory.Build.props            # 统一 MSBuild 属性与产品元数据
├── Directory.Packages.props         # 集中包版本管理（CPM）
├── global.json                      # .NET SDK 锁定
└── YuumiX.slnx                      # 解决方案配置
```

- 新增顶层目录或调整既有分层前，先更新本节的目录树与 `docs/internal/docbak/architecture.md` 的对应章节。
- 上面标注的「禁止 UI 依赖」「禁止复制粘贴视觉构件」等约束，以本文件 §5、§7 为准。
---

## 12. Native AOT 兼容（2026-11-01 起）

正式发行仅提供 Native AOT 版本，日常 Debug/Release 构建继续保持 JIT 可运行。正式发布入口为 `.github/workflows/release.yml`，独立 AOT 验证与工件打包入口为 `.github/workflows/native-aot.yml`（手动触发，另每周一定时自动验证 main，见第 10 条）。本地 AOT 发布命令须明确指定 App 项目：`dotnet publish src/YuumiX.App/YuumiX.App.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -p:PublishAot=true`。JSON 反射序列化已全仓下线，新增序列化/WinRT 代码时：

1. **新增可序列化根类型必须登记 `src/YuumiX.Core/Serialization/AotJson.cs` 的 `CoreJsonContext`**（加一行 `[JsonSerializable(typeof(...))]`）。已在上下文中的根类型（如 `AppConfig`、`UploadPayload`）图内新增字段，其静态可确定的类型通常会被自动收集，无需单独登记；`object` 字段或需按实际派生类型处理的多态字段必须额外覆盖实际类型，并按需配置多态契约，不能仅依赖根类型登记。漏登记的特征：运行时抛 `NotSupportedException: JsonTypeInfo metadata for type '...' was not provided by TypeInfoResolver`——**JIT 下同样会炸，属故意设计**（测试期就暴露，而不是 AOT 成品才炸）。
2. **调用点禁用反射路径**：不使用依赖默认反射的 `JsonSerializer.Serialize/Deserialize` 等重载，也不使用未绑定源生成解析器的 `JsonSerializerOptions`。默认场景复用 `AotJson.Options`（默认设置）或 `AotJson.WebOptions`（camelCase/大小写不敏感/数字容错），调用 `options.GetTypeInfo<T>()` 的 `JsonTypeInfo` 重载。需要自定义转换器、命名策略、编码器或缩进时，允许创建或沿用专用 options，但必须绑定对应源生成解析器，并保持原有文件与协议契约（如 `ConfigSchema.JsonOptions` 的 `WholeDoubleConverter` 和中文编码设置），禁止为统一入口丢弃这些设置。LCU 小载荷与 SignalR 载荷用 `JsonObject` DOM（匿名类型无法直接声明为源生成根类型）。`PostAsJsonAsync` 用带 `JsonTypeInfo` 的重载。
3. **私有嵌套载荷**：在所属类内声明嵌套 `partial class XxxJsonContext : JsonSerializerContext` 登记它（**包含类也必须 partial**），禁止为序列化把类型扩成 public（先例：`GameInfoSnapshotStore.SnapshotJsonContext`）。
4. **跨 ABI 的自定义 WinRT 控件与 AutomationPeer 必须 `partial`**（否则 CsWinRT1028）；新增 `GeneratedWinRTExposedExternalType` 外部类型暴露后必须做一次 AOT 冒烟。App.csproj 的 **`AllowUnsafeBlocks=true` 不要关**：CsWinRT 生成器在无 unsafe 时**静默跳过**外部类型暴露生成，JIT 下靠反射兜底完全无感，AOT 成品运行时才崩（2026-11-01 设置页崩溃根因，见 `GameInfoSnapshotStore` 同期报告）。
5. **验证入口与覆盖范围**：修改序列化 / SignalR 后跑 `dotnet run --project tests/YuumiX.AotVerification/YuumiX.AotVerification.csproj -p:Platform=x64`（自动构建后运行，反射关闭模式，退出码 0 = 通过），并为新增或修改的生产路径补充针对性验证；禁止用未重新构建的 `--no-build` 旧产物作验收。该进程只引用 Core，不能覆盖 WinRT/UI：修改自定义 WinRT 控件、AutomationPeer 或外部类型暴露后，必须完整 AOT publish，并在 AOT 成品中验证相关控件的模板、交互和无障碍行为。结构性改动（升级 WASDK / CsWinRT / Reactor）需再做完整 AOT publish + 8 页导航冒烟；步骤与本轮记录见本地 `docs/internal/2026-11-01-native-aot-implementation-report.md`。
6. **崩溃取证**：入口在服务初始化前注册 `ReactorApplication.OnUnhandledException`、`AppDomain.UnhandledException` 与 `TaskScheduler.UnobservedTaskException`，尽力追加写入 exe 旁的 `crash.log`；exe 目录不可写时回退到 `%LOCALAPPDATA%/YuumiX/log/crash.log`，日志服务就绪后同时写日常日志。未观察任务异常在任务回收时才可能报告，不替代业务调用点的及时记录；原生直接终止或两处目录均不可写时仍不保证生成。AOT 发布保留调用栈元数据，两条发布工作流将匹配的 `YuumiX.exe`/`YuumiX.pdb` 单独归档为 `nativeaot-symbols-*` 工件（保留 90 天），不作为 Release 资产分发。分发包不得包含本地调试产生的 `crash.log`，也不要将其提交入库。
7. **SignalR 载荷必须与登记原子提交**：新增 `On<T>`（含类型推断）、非泛型 `SendAsync`、`InvokeAsync<T>` 或流式调用时，参数及返回载荷的实际类型必须被 `CoreJsonContext` 覆盖，且登记与调用放同一笔提交。Json DOM / BCL 原语有内建转换器，不等于当前源生成上下文有其元数据，仍须实际检查；`object`、多态值还须覆盖运行时具体类型。现有协议优先沿用 `JsonElement` 接收、`JsonNode` 构造后 `ToJsonString()` 发送的信封形式。`SignalRPayloadTests` 使用 SDK 自带 Roslyn 识别 App/Core 的实际 SignalR 符号并验证静态载荷元数据，覆盖非泛型发送、类型推断、别名和跨行调用；无法确定实际类型的 `object`、`Type[]` / `object[]` 动态重载会阻断，需改用可检查的类型化重载。该门禁不能证明多态或自定义转换器的运行时行为，仍须按第 5 条补充生产路径验收，不可通过 UI 白名单跳过。
8. **ILC/裁剪警告按实际配置阻断**：App 已开启 `TreatWarningsAsErrors=true`，ILC 的 `IlcTreatWarningsAsErrors`、裁剪器的 `ILLinkTreatWarningsAsErrors` 默认继承该值，不能认为 publish 只会被硬错误阻断。Core 的日常构建未将所有警告转错误，发版仍须跑完整 AOT publish。禁止通过关闭警告转错误、扩大 `NoWarn` 或忽略退出码绕过新诊断；新增例外须评审并记录依据。
9. **双路径漂移与启动时序**：日常 Debug/Release 是 JIT，App 层 `EnableAotAnalyzer`/`EnableTrimAnalyzer` 仅在 `-p:PublishAot=true` 时在场（Core 因 `IsAotCompatible` 常开），**JIT 全绿不代表 AOT 成品安全**（§12.4 unsafe 教训）。mur devtools 为 Debug-only，AOT 特有问题应在对应成品保留崩溃日志，并结合匹配版本的原生符号和调试器定位；Debug 用于辅助复现，不能替代成品验收。AOT 与 JIT 的启动时序不同，启动期竞态（登录、窗口初始化、首帧挂载）须在两条路径分别验证。
10. **升级 preview/结构性依赖（Reactor、CommunityToolkit、WASDK、CsWinRT、.NET SDK）**：动包版本前先手动触发 `native-aot.yml`（或本地 AOT publish）确认当前基线干净可链接，再升级并按第 5 条做完整 AOT 冒烟。`.github/workflows/aot-checks.yml` 在 PR、main 推送时运行源码门禁与反射关闭验收，正式发布和每周 AOT 验证工作流也先调用同一门禁，再发布/打包；每周验证失败须先排查，不能据此直接断言是依赖漂移。CI 的 Core 验收和产物检查不能替代 WinRT/UI 的真实 AOT 冒烟。
11. **.NET 11 集合表达式与 WinRT 接口类型推断（CsWinRT1032）**：.NET 11 增强了集合表达式规则，当目标类型为非可变 WinRT 接口（如 `IVectorView<T>`、`IReadOnlyList<T>` 等）时，直接使用 `[.. items]` 会触发编译器与源生成器警告 `CsWinRT1032`（因 App 开启 `TreatWarningsAsErrors` 将直接导致构建失败）。赋值或传参时必须显式指定具体集合类型（如 `new List<T>([.. items])`、`[.. items].ToArray()` 或类型化为 `List<T>`/数组），禁止使用 `#pragma` 压制警告。
