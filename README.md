# 人设服装存储器 · Prompt Wardrobe

一个 Windows 桌面小工具，把「人设」和「服装」的提示词素材（tag）管起来：
建档、翻库、拼 tag、批量替换，全部直接在文件夹上操作，**不用数据库、不用联网也能用**。

> 单文件 exe，零依赖 —— Windows 自带的 .NET Framework 4.8 就够，不需要安装任何运行环境。

![界面截图](docs/screenshot.png)

---

## 功能

### 👤 人设库
- 卡片式浏览，预览图 + 名字
- 点进去可看三块内容：**关键特征**、**预设服装**、**备注（角色扮演设定）**
- 默认只读，点右上角「编辑」才能改，改完「保存」

### 👗 服装库
- 按**预设库**（分类）组织，卡片显示预览图 + tag
- 点 tag 文字 → 直接复制到剪贴板
- 点预览图 → 大图，左右箭头翻页（最后一张接第一张）
- 编辑模式可以导入图片、给图片改名、改 tag 和预设库

### 🎀 一键着装
- 上面选人设，中间**先选预设库再选服装**（条目多时是带搜索的列表，不会卡）
- 自动拼出综合 tag：没选服装 = 关键特征 + 预设服装；选了服装 = 关键特征 + 服装 tag
- 一键复制

### 🔄 一键换装
- 左边粘一段现成的 prompt，自动拆成可点选的气泡，**保留原有换行**
- 选中要换掉的气泡，中间选服装，右边立刻生成新 prompt（原位替换，其余不动）
- 气泡支持：点选 / 删除 / **权重 ±**（`(tag:1.1)`）
- 收藏夹：整段 prompt 存起来，随时载入

### 🌐 翻译
- 本地词典（离线可用，`翻译词典.txt` 一行 `英文=中文`）
- 也可外接翻译 API：MyMemory（免密钥）、百度翻译、DeepL、Google Cloud、微软 Azure、OpenAI 兼容（DeepSeek / ollama）、自定义 HTTP GET
- 支持「一键翻译」和「自动翻译」开关

### 🗂 数据即文件
- 所有内容都是普通文件夹 + txt，记事本就能改
- 改了文件点左下角「更新」即可同步，不需要导入导出

---

## 运行要求

| 项目 | 要求 |
| --- | --- |
| 系统 | Windows 10 / 11（x64） |
| 运行时 | .NET Framework 4.8（系统自带） |
| 安装 | 不需要，绿色单文件 |

---

## 快速开始

1. 从 [Releases](../../releases) 下载 `人设服装存储器.exe`
2. 放到任意一个空文件夹里
3. 双击运行，程序会在同级目录自动建好 `人设\` 和 `服装\`
4. 往里面丢图片和 txt，或者直接在软件里「新建」

---

## 数据格式

```
你的文件夹\
  人设服装存储器.exe
  人设\
    小雅\
      01.png              预览图（多张就是 02.png、03.png…，第一张当封面）
      关键特征.txt
      预设服装.txt
      备注.txt
  服装\
    制服\                 预设库（分类）
      水手服\
        01.png            预览图
        tag.txt           标签，逗号分隔
```

说明：

- **文件夹名 = 显示的名字**，中文英文都可以
- tag 文件名认这几种：`tag.txt`、`标签.txt`、`xxx.png.desc.txt`，或者目录里唯一的那个 txt
- 图片支持 png / jpg / jpeg / gif / bmp
- 不需要任何数据库，也不会往系统里写东西

---

## 从源码编译

需要 .NET Framework 4.x 自带的 `csc.exe`（Windows 10/11 默认就有）。

```bat
build.bat
```

产物在 `dist\WardrobePrompt.exe`，编译完会自动跑一遍数据层自检。

也可以手动编译：

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /target:winexe /codepage:65001 /out:dist\WardrobePrompt.exe ^
  /win32icon:assets\app.ico ^
  /resource:assets\appicon.png,appicon.png ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Web.Extensions.dll ^
  src\*.cs
```

---

## 代码结构

| 文件 | 作用 |
| --- | --- |
| `Data.cs` | 数据层：扫描目录、读写 txt、改名/移动 |
| `Theme.cs` | 设计令牌 + 自绘控件（按钮、圆角面板、输入框、下拉、图标） |
| `MainForm.cs` | 无边框窗口外壳、左侧图标栏、页面切换 |
| `CardGrid.cs` | 自绘虚拟化卡片网格（几百个条目也不卡） |
| `ThumbCache.cs` | 缩略图异步加载 + LRU 缓存 |
| `PersonViews.cs` | 人设列表 / 详情编辑 |
| `ClothingViews.cs` | 服装列表 / 大图预览 / 编辑 |
| `OutfitView.cs` | 一键着装 |
| `TagSwapView.cs` | 一键换装（气泡、权重、收藏） |
| `TranslateKit.cs` | 翻译服务商、设置、HTTP 调用 |
| `Favorites.cs` | 收藏夹存储与窗口 |
| `ListPicker.cs` | 带搜索的列表选择框 |
| `SelfTest.cs` | 数据层自检（`--selftest`） |

---

## 已知限制

- 仅支持 Windows（WinForms + .NET Framework）
- 界面是自绘的，字体用的是系统「微软雅黑 UI」，没有内嵌字体
- 图片解码用 System.Drawing，不支持 WebP / AVIF
- 没有多语言，界面是中文

---

## 关于素材（重要）

**本仓库不包含任何图片素材**，只有代码和一个用于说明目录结构的 `data-sample`（纯文本）。

- 你自己导入的图片，其版权和使用范围由你自行负责
- 如果使用同人角色（如 Fate 系列）的图片，请注意二创分发的合规性
- 本项目不提供、也不鼓励分发成人内容

---

## License

[MIT](LICENSE)

---

<sub>English: A tiny Windows desktop tool for managing persona (character) and outfit prompt tags — browse sets, compose tags, batch-replace outfit tags in an existing prompt. Single executable, no dependencies beyond the built-in .NET Framework. UI is in Chinese.</sub>
