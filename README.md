# DSH 桌面 · dsh-desk

在 Windows 上向 DeepSeek Harness 发送任务，右下角会自动打开小窗。你可以查看本轮对话正在用什么工具、用了多久，以及最近三项操作。点「收起」只保留状态条，点「展开」恢复。查看工具进度无需登录 Windows 子桌面。

<img src="https://raw.githubusercontent.com/luhongjun33-blip/dsh-desk/main/assets/DSH-mini.png" width="490" alt="测试数据示例，DSH 正在转换文档，上方显示状态，下方列出近期工具活动">

<img src="https://raw.githubusercontent.com/luhongjun33-blip/dsh-desk/main/assets/DSH-strip.png" width="490" alt="小桌面收起后的状态条">

截图使用测试数据。普通工具只展示名称和状态。子桌面的文件操作还可显示相对路径。

## 安装

**0.2.0-beta.4 测试版**，适用于 Windows 11 x64 的 DSH Desktop 0.3.x（从 0.3.0-rc.1 开始）和 0.4.x（从 0.4.0-rc.2 开始）。已使用 DSH 0.4.0-rc.2 验证插件加载、工具调度和小窗。Windows 子会话登录和 Office 实机联动仍待验收。

1. 先运行一次 DSH Desktop。在应用菜单中启用 `dsh` 命令，保存任务后从托盘完全退出应用。
2. 打开新的 PowerShell 窗口，运行以下命令安装[预编译插件包](https://github.com/luhongjun33-blip/dsh-desk/releases/download/v0.2.0-beta.4/dsh-desk.tgz)。无需解压或单独启动 EXE。

   ```powershell
   dsh plugin --profile desktop add https://github.com/luhongjun33-blip/dsh-desk/releases/download/v0.2.0-beta.4/dsh-desk.tgz
   ```

3. 重新启动 DSH，发送任务。输入 `/vdp status` 可检查状态。手动关闭小窗后，本轮任务不会再次弹窗，下一条用户消息会重新打开它。

仓库和市场条目使用短名 `dsh-desk`。为兼容已有配置，安装后的包名仍为 `dsh-virtual-desktop-pro`，命令仍为 `/vdp`。卸载前退出 DSH，再运行 `dsh plugin --profile desktop remove dsh-virtual-desktop-pro`。

## 小窗与可选的 Windows 子桌面

用 `/vdp` 手动显示窗口，`/vdp mini` 返回置顶小窗，`/vdp expand` 放大。拖动标题栏可移动窗口。插件不录制主屏，也不会控制其他插件。

点击「连接本机」后，可按提示登录微软的 [Windows 子会话](https://learn.microsoft.com/windows/win32/termserv/child-sessions)。配对并授权后，可通过工作面板处理选定文件夹和单独批准的 Office 或资源管理器控件。点击「立即接管」或输入 `/vdp pause` 会停止后续子桌面任务，已提交的操作可能继续完成。其他插件的任务仍需在对话中停止。

## 适用范围

| 任务 | AI 可以做什么 |
| --- | --- |
| 整理文件 | 在选定文件夹内列目录、新建子目录、打开资源管理器，读取常见文档和新建文本 |
| 跨软件办公 | 读取已有 Word、Excel、PowerPoint 的文字，用子桌面里的 Office 编写并保存新文件 |
| 查看界面 | 从你选定的一个窗口读取有名称的按钮、菜单和选项卡。每次请求操作控件都需你在子桌面内确认 |
| 接管 | 预览窗点「立即接管」或在同一对话输入 `/vdp pause`。在子桌面点「解除配对」可断开文件操作 |

完整 Windows 画面由你查看。模型接收结构化文件和控件信息，无法任意截屏、输入系统快捷键、执行终端命令或控制任意第三方软件。遇到自绘界面或受保护弹窗，请手动接管。已提交的文件或 Office 操作可能继续完成。

## 使用 Windows 子桌面的前提

- Windows 必须允许创建新的本地子会话，且没有其他占用者。系统已启用开关仍可能因版本、策略、许可或登录要求失败。Windows 家庭版的实际兼容性待验证。插件不调整系统服务、组策略或防火墙，不收集密码，不尝试接入其他程序已有的子会话。
- 子桌面会使用同一账户和磁盘，登录可能启动用户的常驻应用。子桌面不是安全沙盒。请选择无敏感内容的本机普通项目文件夹。
- 新建 Office 文件需要对应的已授权桌面版 Microsoft Office。仅提取现有文档的文字不需要启动 Office。开发版未对 WPS 兼容性作保证。
- 需要 Windows 画面时，点击「连接本机」。登录完成后，按「面板路径」提示，在**新桌面的资源管理器**里打开同一份 `DesktopPro.exe`，选择本次工作目录。回到预览窗点击「交给 AI」。
- 需要操作界面时，在子桌面工作面板点「授权窗口」。选择一个已打开的 Office 文档或资源管理器。窗口标题改变后请重新选择。
- 结束前保存工作，在子桌面开始菜单中**注销该子桌面**。直接关闭预览只会断开，可能占用 Windows 的唯一子会话。不要注销自己的主桌面。

可尝试的任务

> 仅使用 vdp 工具。读取工作目录中的“销售数据.xlsx”，创建“本月汇总”文件夹，把按品类汇总的数据做成新的 Excel 文件，并用 Word 写一份说明。保存后读回检查。遇到未连接、权限不足或超时就暂停。

## 从源码开发与验收

```powershell
npm run check
node pro/build.js --probe
```

使用系统 .NET Framework 4.x 的 64 位编译器。仓库不提交新版可执行文件。开发版若没有预构建程序，会在首次打开小桌面时编译到 `pro/bin`。检查和预检不发起 Windows 登录、不改变 DSH 配置。详细约束、验收清单和已知限制见 [开发说明](docs/PRO.md)。

## 代码范围

新入口为 [pro/index.js](pro/index.js)。包清单只纳入当前源码、原生面板、说明与许可等明确列出的文件。旧版根目录的 `index.js`、`client.js`、`tools/`、历史图片、变更记录及其 [DISCLOSURE](DISCLOSURE) 留作上游历史参考，不应作为本版启动入口。旧版的截图不代表新窗口的外观。

源仓库基于 [Jackson-118/dsh-virtual-desktop](https://github.com/Jackson-118/dsh-virtual-desktop)，保留原始 [MIT 许可](LICENSE) 和署名。与 Microsoft、DeepSeek 及豆包无官方关联。
