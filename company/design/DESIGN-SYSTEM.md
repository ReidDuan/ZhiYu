# 知屿 ZhiYu · 设计系统 v1.0

> 维护：周予安（体验与视觉设计师，ZY-002）｜适用：Android · .NET MAUI Blazor Hybrid 单页界面 · 中文｜2026-12-30
> 一句话：一座被晨光晒暖的私人图书馆——纸张、墨色、留白；安静但不陈旧，现代但不炫技。

## 1. 品牌方向与 Logo
- **关键词**：岛屿、纸页、晨雾、灯塔、留白。气质：安静、书卷气、现代、轻盈、可信；像一本摊开的书，也像雾海上的一小块陆地——是学习者自己的知识领地。
- **视觉母题**：横向水波线（岛岸）+ 纵向书页折线 + 一点琥珀色日光。只用平面色块、细线与文字，不用渐变、玻璃、3D、发光；动态只做淡入与 8px 内上浮。
- **Logo「屿印」**（纯 CSS/文字图形即可）：44×44、圆角 14px、底色 `var(--primary)` 的方块；内部上半为 20×12 的浅色半椭圆（`border-radius:50% 50% 4px 4px`，像岛或翻开的书页），中间 2px 水平线作海平线，下方 3 条 2px 圆头横线由长到短（水波/书页行）；也可简化为文字图形「屿」+ 右上 6px 琥珀色圆点（日出）。字标「知屿」只在启动页/品牌大字用系统衬线体，字距 `.02em`；≤24px 只保留「屿印」。
- **用法**：启动页、学习台顶栏、AI 头像与空状态。四周留白 ≥ 印面 1/4，最小 24px；不拉伸、不改色、不加投影、不叠在复杂照片上。

## 2. 色彩令牌（可直接复制进 CSS）
浅色为默认；MAUI 按系统或用户选择把 `data-theme="dark"`（或 `light`）写到 `<html>`，只维护一套深色令牌。已按下述对比度校准：正文/图标 ≥4.5:1，控件边界 ≥3:1；`--text-3` 只用于 `--bg/--surface/--surface-2` 上的小字。

```css
:root{ color-scheme:light; --bg:#F7F4ED; --surface:#FFFEFB; --surface-2:#EFEAE1; --overlay:rgba(18,24,21,.42);
  --text:#1E2723; --text-2:#55615A; --text-3:#606C64; --border:#E4DED2; --border-strong:#7E8981;
  --primary:#1F5C55; --primary-pressed:#17463F; --primary-soft:#E1EEE9; --on-primary:#FFFFFF;
  --accent:#985412; --accent-soft:#F4E5D0; --on-accent:#FFFFFF;
  --danger:#B4453C; --danger-soft:#FAE8E5; --on-danger:#FFFFFF;
  --bubble-user:#DDECE7; --bubble-user-text:#17332E; --bubble-ai:#FFFEFB;
  --toast-bg:#26312C; --toast-text:#F8F5EE; --toast-action:#F3C57F;
  --kb:#2B6F63; --kb-soft:#DFEEE8; }
:root[data-theme="dark"]{ color-scheme:dark; --bg:#111614; --surface:#19201D; --surface-2:#222B27; --overlay:rgba(0,0,0,.58);
  --text:#E9EEE9; --text-2:#AAB6AE; --text-3:#87958C; --border:#2C3833; --border-strong:#687A70;
  --primary:#7CC5B5; --primary-pressed:#93D2C4; --primary-soft:#1F3A34; --on-primary:#0E1B18;
  --accent:#E2A45E; --accent-soft:#3A2C1B; --on-accent:#1D1408;
  --danger:#F08A7E; --danger-soft:#3A211E; --on-danger:#200E0B;
  --bubble-user:#25413B; --bubble-user-text:#E3F1EC; --bubble-ai:#19201D;
  --toast-bg:#EDEAE1; --toast-text:#1E2723; --toast-action:#7A4614;
  --kb:#95D3C4; --kb-soft:#203B34; }
```

```css
/* 知识库主题：松屿 pine / 海盐 sea / 陶土 clay / 麦穗 wheat / 豆沙 bean / 石墨 stone；按 KB 的 theme 字段在卡片、详情头、标签、来源行加 class */
.kb-pine{--kb:#2B6F63;--kb-soft:#DFEEE8} .kb-sea{--kb:#2E6685;--kb-soft:#DEEAF2}
.kb-clay{--kb:#96502A;--kb-soft:#F5E3D5} .kb-wheat{--kb:#7A6016;--kb-soft:#F2E9CC}
.kb-bean{--kb:#8A3F43;--kb-soft:#F1DEDE} .kb-stone{--kb:#4E5A52;--kb-soft:#E4E7E0}
[data-theme="dark"] .kb-pine{--kb:#95D3C4;--kb-soft:#203B34} [data-theme="dark"] .kb-sea{--kb:#9AC6E0;--kb-soft:#1E3441}
[data-theme="dark"] .kb-clay{--kb:#E9B38D;--kb-soft:#3D2A20} [data-theme="dark"] .kb-wheat{--kb:#DFC987;--kb-soft:#373122}
[data-theme="dark"] .kb-bean{--kb:#E7AEB1;--kb-soft:#3B2528} [data-theme="dark"] .kb-stone{--kb:#B9C4BA;--kb-soft:#2A322E}
```

- **层级**：`--bg` 页面底；`--surface` 卡片/顶栏/底栏/弹层；`--surface-2` 输入框/按压/静态 chip/骨架；页面与卡片永不用纯黑纯白。六色在浅/深色下 `--kb` 对 `--kb-soft` 的对比度均 ≥4.8:1。
- **用色**：主色只给主按钮、进度、选中态与焦点外圈；强调色只做“灯塔”级小面积提示（连续学习、今日徽标、日出圆点，面积 ≤5%），不做第二个主按钮色；危险色只用于错误与破坏性操作；知识库主题色只用于 4px 书脊、6px 圆点、`--kb-soft` 底的 chip，禁止整卡高饱和填充。
- **暗色不反相**：主色变亮并配深色字（`--on-*`），阴影减弱，层级靠 `--surface/--surface-2` 的抬升与 1px 描边；`--on-*` 只放对应色块上的文字。

## 3. 字体与字阶（移动端）
- 界面字体 `--font-sans:"HarmonyOS Sans SC","MiSans","Noto Sans SC","Noto Sans CJK SC","PingFang SC","Microsoft YaHei",system-ui,sans-serif`；品牌大字/空状态书名可用 `--font-serif:"Noto Serif CJK SC","Source Han Serif SC","Songti SC",serif`。正文一律无衬线，不加载 WebFont（离线可用、不闪烁）。
- `html{font-size:16px; -webkit-text-size-adjust:100%}`；系统字体放大到 130% 仍不横向滚动，正文最小 12px；时间/计数/进度用 `font-variant-numeric:tabular-nums`；长标题 `text-wrap:balance`，正文 `text-wrap:pretty`。

| 令牌 | 字号/行高 | 字重 | 用途 |
| --- | --- | --- | --- |
| `--fs-display` | 32/40px | 700 | 学习台问候、启动页品牌语（字距 -.01em） |
| `--fs-h1` | 24/32px | 700 | 页面标题、知识库详情名 |
| `--fs-h2` | 20/28px | 600 | 区块标题、底部弹层标题 |
| `--fs-h3` | 17/26px | 600 | 知识库卡片标题、条目标题 |
| `--fs-body` | 15/26px | 400 | 正文、对话气泡、输入内容 |
| `--fs-sm` | 14/22px | 400 | 摘要、说明、来源条目（最多 2 行截断） |
| `--fs-label` | 13/20px | 500 | 表单标签、元信息、副文案 |
| `--fs-caption` | 12/18px | 500 | 时间、计数、chip、字数计数 |
| `--fs-button` | 15/22px | 600 | 主/次按钮文字（按钮内不换行、不省略） |
| `--fs-nav` | 11/16px | 500 | 底栏文字（不小于 11px，图标 + 文字双编码） |

## 4. 间距、圆角、描边、阴影与动效
- **间距（4px 基准）**：`--sp-1:4px; --sp-2:8px; --sp-3:12px; --sp-4:16px; --sp-5:20px; --sp-6:24px; --sp-8:32px; --sp-10:40px`。页面左右 20px；卡片内边距 16px；列表行 12×16px；区块间距 24px；卡片间距 12px；标题与正文 8px；内容区 `max-width:720px; margin-inline:auto`（平板居中）。
- **圆角**：`--r-xs:8px`（小方块/序号）、`--r-sm:12px`（按钮/输入框/条目卡）、`--r-md:16px`（知识库卡片/输入区）、`--r-lg:18px`（气泡/扩展 FAB）、`--r-xl:24px`（底部弹层上方两角）、`--r-full:999px`（chip/头像/进度条）。同类元素圆角必须一致，不在卡片里再套多层圆角。
- **描边**：`--border` 1px 用于装饰性分隔与卡片外框；`--border-strong` 1.5px 用于输入框、可点图标控件等需要识别边界的元素；焦点统一 `outline:2px solid var(--primary); outline-offset:2px`，只在 `:focus-visible` 显示。选中态 = 底色 + 图标 + 字重/形状，绝不能只靠颜色。
- **阴影（轻，像纸片微微离开桌面）**：`--shadow-1:0 1px 2px rgba(31,41,36,.05),0 1px 3px rgba(31,41,36,.04)`；`--shadow-2:0 8px 24px rgba(31,41,36,.10)`；`--shadow-sheet:0 -12px 40px rgba(18,24,21,.18)`。卡片配 1px 描边用 `--shadow-1`；FAB/Toast 用 `--shadow-2`；底部弹层用 `--shadow-sheet`；列表行、输入框、底栏不用阴影。深色下 `--shadow-1:none; --shadow-2:0 8px 24px rgba(0,0,0,.35)`，层级改由表面色差表达。
- **动效**：`--dur-fast:160ms; --dur-base:240ms; --dur-slow:320ms; --ease:cubic-bezier(.2,0,0,1)`；按压只换底色，不缩放、不弹跳；`@media (prefers-reduced-motion:reduce)` 关闭位移与循环动画，只保留透明度变化。

## 5. 布局原型（ASCII 线框）

图例：`●` 当前页/激活，`○` 未选，`☑/☐` checkbox，`▍` 知识库主题色书脊，`[ ]` 可点控件；基准宽 360–412px，顶栏 56px、底栏 56px + 底部安全区。一级页共用“顶栏 + 单列滚动 + 底栏”，二级页隐藏底栏、首屏可见返回与底部固定操作条。

```text
┌─ 学习台 ───────────────────────────────────┐
│ 知屿 ◍                                [搜] │
│ 下午好，予安                               │
│ 12 月 30 日 · 已连续学习 6 天              │
│ ▍继续学习 · 高数                   12 分钟 │
│ ▍定积分换元法                              │
│ ▍▰▰▰▰▰▰▱▱▱▱ 60%               [继续学习 →] │
│ 今日复习                   3 项 · 查看全部 │
│ ☑ 函数极限的 ε-δ 定义                17:00 │
│ ☐ 英语作文常用连接词               10 分钟 │
│   ● 学习台   ○ 知识库   ○ 对话   ○ 我的    │
└────────────────────────────────────────────┘
┌─ 知识库 ───────────────────────────────────┐
│ 知识库                              [筛选] │
│ [全部]  高数    英语    专业课             │
│ ▍高数                                    ⋯ │
│ ▍微积分笔记与错题 · 24 条 · 2 天前         │
│ ▍英语                                    ⋯ │
│ ▍四级词汇与作文模板 · 18 条 · 昨天         │
│ ▍专业课                                  ⋯ │
│ ▍数据结构与操作系统 · 31 条 · 3 天前       │
│                            [＋ 新建知识库] │
│   ○ 学习台   ● 知识库   ○ 对话   ○ 我的    │
└────────────────────────────────────────────┘
┌─ 对话 ─────────────────────────────────────┐
│ [≡ 历史]                       [＋ 新对话] │
│ [知识库：高数 +1 ▾]     [模型：导读助手 ▾] │
│ 已引用：●高数  ●英语  ＋添加               │
│                     ◍                      │
│               从一个问题开始               │
│       勾选知识库与模型，答案会带出处       │
│    [ 总结高数前三章 ]  [ 对比两种模型 ]    │
│ 输入问题…                         [发送 ↑] │
│   ○ 学习台   ○ 知识库   ● 对话   ○ 我的    │
└────────────────────────────────────────────┘
┌─ 我的 ─────────────────────────────────────┐
│ ◍ 周予安                      已学习 12 天 │
│ 让每座知识岛慢慢长大                       │
│ 模型与 API 配置              已配置 2 个 › │
│ 导入 / 导出知识库             离线可带走 › │
│ 外观主题                        跟随系统 › │
│ 存储空间                          128 MB › │
│ 版本 1.0.0                隐私与数据说明 › │
│   ○ 学习台   ○ 知识库   ○ 对话   ● 我的    │
└────────────────────────────────────────────┘
┌─ 知识库详情 ───────────────────────────────┐
│ [←]  高数                      [编辑]  [⋯] │
│ 微积分笔记与错题 · 24 条 · 更新于 2 天前   │
│ [全部]  [错题]  [公式]  [期中复习]         │
│ ☐ 定积分换元法                    [错题] › │
│ 　换元时别忘换上下限… · 2 天前             │
│ ☐ 极限的 ε-δ 定义                 [公式] › │
│ 　对任意 ε>0，存在 δ>0… · 3 天前           │
│ [＋ 新建条目]           [用本库开始对话 →] │
└────────────────────────────────────────────┘
┌─ 新建 / 编辑知识库 · 底部弹层 ─────────────┐
│     ▓▓▓▓▓▓▓▓ 遮罩 · 点击关闭 ▓▓▓▓▓▓▓▓      │
│ 新建知识库                             [×] │
│ 名称 * [ 高数                      12/24 ] │
│ 简介 [ 微积分、线代与错题，备考期中… ]     │
│ 主题色                        已选：松屿 ● │
│ ●松屿 ○海盐 ○陶土 ○麦穗 ○豆沙 ○石墨        │
│ 预览 [▍高数 · 微积分、线代与错题]          │
│ [ 取消 ]                          [ 保存 ] │
└────────────────────────────────────────────┘
┌─ 对话页 · 回答与来源 ──────────────────────┐
│ [≡ 历史]  对话                 [＋ 新对话] │
│ [知识库：高数 +1 ▾]     [模型：导读助手 ▾] │
│                                 你 · 14:02 │
│  [帮我串讲这两周的高数重点，并出 3 道题。] │
│ ◍ 知屿 · 14:02 · 导读助手                  │
│ 定积分换元分两步：先换元，再换限……         │
│ 换元后上限由 x=1 得 t=2 [1]。              │
│ 来源 · 2 个知识库 · 2 条                 ↑ │
│  1 高数 / 定积分换元法      ●松屿 ›        │
│  2 英语 / 作文连接词        ●海盐 ›        │
│ [ 继续追问… ]                     [发送 ↑] │
│   ○ 学习台   ○ 知识库   ● 对话   ○ 我的    │
└────────────────────────────────────────────┘
```

- 布局补充：知识库/模型两个选择入口点击后从底部弹出多选面板（48px 行 + checkbox，顶部“已选 N 个”，底部“完成”）；模型项显示“名称 + 提供方/离线标记 + 已配置状态”。知识库详情整页可编辑的名称与主题色放在“编辑”弹层，条目点击进入原文，长按或行尾 `⋯` 提供“编辑/删除/重命名”。
- 对话页：顶栏固定，选择条吸顶；AI 回答下方先给出“复制/重答”48px 次级操作，再是来源引用条；引用条点击展开，点某行跳到知识库条目原文，返回时恢复对话滚动位置与草稿。生成中发送键变为“停止”，禁止空白发送。

## 6. 关键组件（CSS 要点，单位 px，颜色取令牌）

| 组件 | 规格 / 状态 |
| --- | --- |
| 底部导航 | `height:56px` + `padding-bottom:var(--safe-bottom)`，`background:var(--surface)`，`border-top:1px solid var(--border)`；4 等分，每项可点高度 ≥56；图标 24 线性（stroke 1.75、`currentColor`），文字 `--fs-nav`，未选 `--text-2`，选中 `--primary` + 图标填充/加粗 + 文字 600，并在图标下加 4px 圆点（形状编码，不只换色）；按压 `--surface-2`；键盘弹出时隐藏。 |
| 知识库卡片 | `.kb-card{background:var(--surface);border:1px solid var(--border);border-radius:16px;padding:16px;box-shadow:var(--shadow-1)}`；左侧 4px `var(--kb)` 书脊（高 24、两端圆、内缩 12，不贴满整高）；标题 `--fs-h3`，简介 `--fs-sm --text-2` 两行截断，元信息 `--fs-caption --text-3` 用 `·` 分隔；右上 `⋯` 命中区 48×48；整卡可点，`:active` 变 `--surface-2`，焦点环贴卡片外缘。 |
| 条目卡 | `.entry{background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:12px 16px;min-height:64px}`；标题 `--fs-h3`，摘要 `--fs-sm --text-2` 两行截断，元信息 `--fs-caption --text-3`；无阴影；整行可点，`:active` 变 `--surface-2`；列表内分隔用 1px `--border` 且左右缩进 16px；行尾 `⋯` 命中 48×48。 |
| 主按钮 / 次按钮 | 高 48（表单底部可 52），圆角 12，水平内边距 20，`--fs-button`，不换行不省略；主：`background:var(--primary);color:var(--on-primary)`，按压 `--primary-pressed`，无渐变无阴影；次：`background:var(--surface);color:var(--primary);border:1.5px solid var(--border-strong)`，按压 `--surface-2`；文字按钮无底无框、最小命中 48×48；危险：`--danger` 底 + `--on-danger` 字；禁用统一 `--surface-2` 底 + `--text-3` 字 + 无描边/阴影（不用 opacity 让文字发灰）；加载时按钮内放 16px 进度环并保持宽度。 |
| 标签 chip | 静态标签高 26、padding 0 10、圆角 full、`--fs-caption`、`--surface-2` 底 + `--text-2` 字；知识库 chip 用 `--kb-soft` 底 + `--kb` 字 + 6px `--kb` 圆点；筛选 chip 视觉高 32、命中高 48（上下透明扩热区），选中 `--primary` 底 + `--on-primary` 字 + 对勾；可删除 chip 的 × 命中 48×48；一行放不下时横向滚动并做右侧渐隐，不换行堆叠。 |
| 底部弹层 | 遮罩 `var(--overlay)`；面板贴底、`background:var(--surface)`、顶部圆角 24、`max-height:88dvh`、`padding:20px 20px calc(20px + var(--safe-bottom))`、`box-shadow:var(--shadow-sheet)`；抓手 36×4 圆角 full、`--border-strong`；入场遮罩淡入 200ms、面板 240ms 上滑，出场 180ms；内容区独立滚动 `overscroll-behavior:contain`，底部按钮 sticky；点遮罩/返回关闭，有未保存修改先确认；焦点圈定弹层内，关闭后回触发控件。 |
| 选中态 checkbox | 视觉框 24×24、圆角 8、1.5px `--border-strong`、底色 `--surface`；选中 `--primary` 底 + 2.5px 白色对勾（纯 CSS 旋转 45° 的两条边框或内联 SVG），部分选为中间 2px 短横；切换 160ms；整行 label 可点、高 ≥48；焦点环套整行；对勾 + 底色 + `aria-checked` 三重编码；禁用 `--surface-2` 底 + `--border`。 |
| 对话气泡 | 用户：右对齐，`max-width:84%`，`background:var(--bubble-user);color:var(--bubble-user-text);border-radius:18px 18px 6px 18px;padding:12px 14px`，`--fs-body`；AI：左对齐，`max-width:92%`，`background:var(--bubble-ai);border:1px solid var(--border);border-radius:18px 18px 18px 6px;padding:14px 16px`，上方 24px 头像 + 「知屿 · 时间 · 模型名」小字标注角色；正文 `overflow-wrap:anywhere`，段落间距 10，行内代码 `--surface-2` 底圆角 4，代码块圆角 12 横向滚动；流式输出用 2px×1em 光标（减弱动态时静态）。 |
| 来源引用条 | 附在 AI 回答下方，`border:1px solid var(--border);border-radius:12px;background:var(--surface-2)`；收起时是一行高 48 的按钮「来源 · 2 个知识库 · 3 条」+ 右侧箭头，展开后每行 ≥48、上分隔线；行结构：序号 `[1]`（20×20、`--primary-soft` 底、`--primary` 字）+ 6px KB 色点 + 「知识库 / 条目名」+ 右箭头，点击回到该条目原文并保留会话滚动位置；正文内引用角标 `[1]` 同序号，视觉 18–20、命中区扩到 48；无引用时明确显示「未引用知识库内容，答案来自模型通用知识」。 |
| 空状态 | 居中、上下留白 32、最大宽 280；插画只用「屿印」放大版或 CSS 水波线（96–120px，主色淡底 + 一点琥珀），不用卡通吉祥物；标题 `--fs-h3`，说明 `--fs-sm --text-2` 最多 2 行；只放 1 个主按钮/文字按钮 + 可选一个次入口。知识库空：「还没有知识库」/「把笔记和资料收进你的第一座知识岛。」/「新建知识库」；对话空：「从一个问题开始」/「勾选知识库并选择模型，答案会带出处。」+ 2 个示例问题 chip；搜索空：「没有找到相关内容」/「换个关键词，或检查是否选了其他知识库。」 |
| Toast | 固定定位，左右 20、`max-width:360px` 居中，底部 `calc(56px + var(--safe-bottom) + 16px)`（对话页位于输入栏上方）；`background:var(--toast-bg);color:var(--toast-text);border-radius:14px;padding:12px 16px;min-height:48px;box-shadow:var(--shadow-2)`；单行 13/20，可选操作文字用 `--toast-action` 加下划线；同一时刻只显示 1 条，2.4s 自动消失（错误/可撤销 3.2s），淡入 + 上移 8px 180ms；`pointer-events:none`（操作除外），`role="status" aria-live="polite"`；不用于确认破坏性操作或必须处理的错误，那些用弹层/对话框。 |

## 7. 移动端交互细节

- **拇指热区**：高频操作放下半屏——底部导航、对话输入栏、弹层全宽主按钮、知识库页右下角扩展 FAB（高 56、圆角 18、`padding:0 20`，距右 16、距底 `calc(56px + var(--safe-bottom) + 16px)`）；顶栏只放返回、标题、编辑/搜索等低频或安全操作；破坏性操作（删除知识库）放弹层底部危险区，不与保存相邻，二次确认并写清对象名。
- **触控**：所有可点区域 ≥48×48 CSS px，视觉可只有 20–36，用透明 padding 或伪元素扩大热区；相邻命中区间距 ≥8px；`:active` 用底色反馈，去掉 `-webkit-tap-highlight-color` 默认高亮；信息不能只在 hover 出现；正文/链接可选，按钮与导航 `user-select:none`。
- **安全区**：`--safe-top:env(safe-area-inset-top,0px); --safe-bottom:env(safe-area-inset-bottom,0px)`（Android 需 edge-to-edge + `viewport-fit=cover`；WebView 不返回时由 MAUI 把真实值写入同名变量）。顶栏 `padding-top` 含 safe-top 且可见高度 ≥56；底栏、输入栏、弹层、Toast 都加 safe-bottom；横屏/挖孔屏再加左右 safe 内边距。
- **滚动**：每页只有一个纵向滚动容器；`overscroll-behavior-y:contain`；顶栏/筛选条/对话选择条 sticky；滚动区底部预留 ≥96px（有底栏）或输入栏高度（对话页），最后一项不被遮挡；对话列表仅在用户已位于底部时随新消息自动滚到底，上滑读历史时显示“回到底部”按钮而不强拉；横向 chip 条 `overflow-x:auto; scroll-snap-type:x proximity;`，保留边缘渐隐提示。
- **键盘**：Android 用 `adjustResize`（或监听 `visualViewport`）让 WebView 随键盘收缩；输入框 `font-size:16px` 防自动缩放；对话页键盘弹出时隐藏底栏，输入栏贴键盘上沿，聚焦与发送后滚到最新消息；`enterkeyhint="send"`，回车发送、Shift+Enter 换行，输入法组合期间不发送；弹层聚焦字段时整个面板上移，当前字段与主按钮始终可见。
- **加载与异常**：本地列表/详情用与真实卡片同形的骨架屏（`--surface-2` 底、1.2s 柔和明暗变化、无闪烁），300ms 内返回不显示骨架；保存/发送按钮内联进度并防重复提交（请求中禁用）；AI 生成时显示“正在思考”三点 + 48px 停止按钮，流式文本按帧批量更新避免抖动，生成结束再展开来源；错误就地显示「原因 + 重试」，离线统一提示「当前离线：已下载知识库与导读助手仍可用」，不阻断本地学习。

## 8. Do / Don't

| Do | Don't |
| --- | --- |
| 暖纸底 + 墨色字 + 大量留白，一屏一个主操作 | 紫/蓝紫 AI 渐变、玻璃拟态、霓虹、3D 卡片 |
| 卡片 = 1px 描边 + 极轻阴影，层级靠表面色差 | 到处投影、卡片套卡片、粗黑描边、装饰堆叠 |
| 主色只给主按钮、进度与选中态；琥珀只做小面积提示 | 主色铺满全屏；拿强调色当第二主按钮色 |
| 知识库用 6 个柔和主题色 + 色脊 + 名称文字区分 | 只靠颜色区分知识库/来源；高饱和整卡填充 |
| 图标 24px 线性（1.75px、currentColor）、配文字标签 | Emoji 当功能图标、线性与面性混用、随意旋转 |
| 角色、来源、模型名都写明：用户/AI、知识库/条目、模型 | 只靠气泡左右位置区分角色；隐藏模型或伪造引用 |
| 文案短、动词开头、中文全角标点；按钮写「保存」「删除知识库」 | 按钮写「确定/提交/取消」等不说明后果的模糊词；中英混排无空格 |
| 空状态 = 一句方向 + 一个动作；错误 = 原因 + 下一步 | 白屏、卖萌插画、只写“加载失败”没有重试 |
| 深色用抬升表面色与描边；测试 130% 字体与 360px 宽屏 | 纯黑底 + 纯白卡片 + 重阴影；固定高度导致文字被裁切 |
| 过渡 160–320ms、尊重减弱动态；系统返回键可关闭弹层/回退页面 | 弹跳/旋转入场、超过 400ms 动画、拦截返回键使弹层出不去 |
