# DSH 桌面 · dsh-desk

发送任务后，DSH 桌面会在小窗中尝试打开本机 Windows 子会话。可以放大、置顶、查看操作记录或随时接管。仅在能创建子会话的 Windows 系统上提供桌面画面。

![子桌面右下角工具条，含断开、最小化、面板路径、操作记录、置顶、接管与放大](assets/desk-toolbar.png)

**[下载 Windows x64 安装包](https://github.com/luhongjun33-blip/dsh-desk/releases/download/v0.2.0-beta.12/dsh-desk.tgz)** · [版本说明及校验文件](https://github.com/luhongjun33-blip/dsh-desk/releases/tag/v0.2.0-beta.12)

## 安装

**0.2.0-beta.12 测试版**，适用于 Windows 11 x64 的 DSH Desktop 0.3.x（从 0.3.0-rc.1 开始）和 0.4.x（从 0.4.0-rc.2 开始）。已使用 DSH 0.4.0-rc.2 验证插件加载、工具调度和小窗。在本机验证了子桌面登录、窗口收起及两次客户端重新接入。真实 Office 界面的完整自动化流程仍待验证。

1. 先运行一次 DSH Desktop。在应用菜单中启用 `dsh` 命令，保存任务后从托盘完全退出应用。升级前先点小窗电源按钮断开旧版。
2. 打开新的 PowerShell 窗口，运行以下命令直接安装。无需解压。

   ```powershell
   dsh plugin --profile desktop add https://github.com/luhongjun33-blip/dsh-desk/releases/download/v0.2.0-beta.12/dsh-desk.tgz
   ```

   已下载文件的用户也可在下载目录运行 `dsh plugin --profile desktop add .\dsh-desk.tgz`。

3. 重新启动 DSH，发送任务。输入 `/vdp status` 可检查状态。小窗已连接时点 ×、减号或输入 /vdp park 即可暂停 AI 并最小化。下一条同一对话的用户任务或 /vdp 会恢复窗口。

仓库和市场条目使用短名 `dsh-desk`。为兼容已有配置，安装后的包名仍为 `dsh-virtual-desktop-pro`，命令仍为 `/vdp`。卸载前先在工具条点电源按钮确认断开，再退出 DSH，再运行 `dsh plugin --profile desktop remove dsh-virtual-desktop-pro`。

## 第一次使用

1. 向 DSH 发送一条任务，按 Windows 提示验证身份。主桌面与子桌面共享同一用户的磁盘，建议使用单独的工作文件夹。
2. 点击工具条的文件夹图标查看面板路径。在子桌面打开该文件，选择工作文件夹并配对，确认后再点「交给 AI」。
3. 若要看鼠标操作，先在子桌面打开资源管理器或 Office，在面板点击「授权窗口」。每次激活控件前请核对窗口和控件名称。

![选择工作文件夹并配对](assets/desk-workspace.png)

## 保留已登录的 Windows 桌面

正常退出 DSH 后小窗会保留连接，暂停 AI 并解除文件夹配对。下次使用 DSH 将尝试接回原来的窗口，需要重新配对并授权。保留期间子桌面应用仍在运行，可从任务栏恢复小窗。点右下角电源按钮可手动断开连接。程序不会保存密码。首次登录、实际断线、退出 Windows 或系统策略要求时，仍可能出现 Windows 验证。

## 纯桌面小窗

登录后，放大或切回小窗、置顶、查看操作记录、面板路径和接管都在桌面右下角。点工具条最左侧的箭头可收起，点省略号展开。AI 已授权时，收起后仍可直接接管。

按住小窗四周任意一条黑边拖动即可移动桌面。黑边在画面外侧，宽度随系统缩放调整。将鼠标停在黑边内侧的画面上沿或下沿约 0.2 秒可临时显示标题栏、控制按钮和 Windows 任务栏。可拖动标题栏移动小窗。鼠标离开工具栏约两秒后自动收起。输入 /vdp 也可临时显示控制按钮。放大和查看操作记录时保留完整界面。/vdp pause 可直接接管。

![操作记录界面，文件名和任务均为示例数据](assets/desk-activity.png)

## 直接看 Windows 桌面与鼠标

用 `/vdp` 手动显示窗口，`/vdp mini` 返回置顶小窗，`/vdp expand` 放大。拖动标题栏可移动窗口。插件不录制主屏，也不会控制其他插件。

小窗打开后自动尝试连接。若有提示，可按提示登录微软的 [Windows 子会话](https://learn.microsoft.com/windows/win32/termserv/child-sessions)。配对并授权后，可通过工作面板处理选定文件夹和单独批准的 Office 或资源管理器控件。点击「立即接管」或输入 `/vdp pause` 会停止后续子桌面任务，已提交的操作可能继续完成。其他插件的任务仍需在对话中停止。

工作面板验证子会话后，绿色圆圈跟随手动鼠标。AI 移动时显示蓝色箭头，激活控件后显示橙色波纹。若要看鼠标操作，先在工作面板选择「授权窗口」，再向同一对话发送以下任务。

> 只用 vdp_controls 和 vdp_press，在已授权的资源管理器窗口移动鼠标并点击「查看」。找不到就停下，别在主屏尝试。

每次动作都需要确认。插件会先定位子会话真实鼠标，再通过 Windows UI Automation 操作已核验的控件。文件读写、Office COM 和普通 DSH 工具没有鼠标动作时，只展示实际窗口变化或进度。普通工具不会自动转移进子会话。

### 可选的自动工作面板

仅当当前用户主动启用时，连接期间会在用户启动目录创建一次性快捷方式。仅通过本机子会话验证的面板才能启动。启动成功、断开、失败或等待 90 秒后清理。通过以下 PowerShell 命令启用，删除该设置文件可停用。

```powershell
New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\DSH-Desk"
New-Item -ItemType File -Force "$env:LOCALAPPDATA\DSH-Desk\auto-panel.enabled"
```

## 适用范围

| 任务 | AI 可以做什么 |
| --- | --- |
| 整理文件 | 在选定文件夹内列目录、新建子目录、打开资源管理器，读取常见文档和新建文本 |
| 跨软件办公 | 读取已有 Word、Excel、PowerPoint 的文字，用子桌面里的 Office 编写并保存新文件 |
| 查看界面 | 从你选定的一个窗口读取有名称的按钮、菜单和选项卡。每次请求操作控件都需你在子桌面内确认 |
| 接管 | 预览窗点「立即接管」或在同一对话输入 `/vdp pause`。在子桌面点「解除配对」可断开文件操作 |

完整 Windows 画面由你查看。模型接收结构化文件和控件信息，无法任意截屏、输入系统快捷键、执行终端命令或控制任意第三方软件。遇到自绘界面或受保护弹窗，请手动接管。已提交的文件或 Office 操作可能继续完成。

## 使用 Windows 子桌面的前提

- Windows 必须允许创建新的本地子会话，且没有其他占用者。系统已启用开关仍可能因版本、策略、许可或登录要求失败。Windows 家庭版的实际兼容性待验证。插件不调整系统服务、组策略或防火墙，不收集密码，只恢复此前已核实、仍处于断开状态的本机 DSH 子桌面。恢复后需重新配对和授权。
- 子桌面会使用同一账户和磁盘，登录可能启动用户的常驻应用。子桌面不是安全沙盒。请选择无敏感内容的本机普通项目文件夹。
- 新建 Office 文件需要对应的已授权桌面版 Microsoft Office。仅提取现有文档的文字不需要启动 Office。开发版未对 WPS 兼容性作保证。
- 登录完成后，若工作面板没有自动打开，按「面板路径」提示，在**新桌面的资源管理器**里打开同一份 `DesktopPro.exe`，选择本次工作目录。回到预览窗点击「交给 AI」。
- 需要操作界面时，在子桌面工作面板点「授权窗口」。选择一个已打开的 Office 文档或资源管理器。窗口标题改变后请重新选择。
- 结束前保存工作，在子桌面开始菜单中**注销该子桌面**。手动断开后可能需要重新验证。保留会话时下次打开可尝试恢复，若没有工作面板，请按「面板路径」提示手动打开。不要注销自己的主桌面。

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
