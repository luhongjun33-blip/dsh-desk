# DSH Virtual Desktop Pro

这是基于 [Jackson-118/dsh-virtual-desktop](https://github.com/Jackson-118/dsh-virtual-desktop) 的独立增强分支仓库。

## 当前状态

- 已导入上游 JavaScript 主程序、客户端界面、语言文件、补丁配置、变更记录、披露说明和 MIT 许可证。
- 当前版本标记为 0.1.0（开发中），不是可安装发行版。
- **重要：上游依赖的 Windows 辅助程序尚未放入本仓库**，包括 `tools/dsvd.exe`、`tools/guestkey.exe`、`tools/credwpf.exe`、`tools/layout.exe` 及其资源文件。缺少这些文件时插件无法完整运行。
- 上游代码会调用 Windows 子会话和 RDP 能力；目标环境为 Windows 10/11 x64，DSH 0.3.0-rc.2。

## 下一步

1. 从上游 MIT 项目核验并导入所需的辅助程序源码与构建脚本。
2. 在 Windows x64 环境构建辅助程序并进行安全检查。
3. 完成安装、登录、连接、自动化工具和主桌面隔离测试。
4. 通过测试后再打版本标签和发布。

## 上游与许可

上游项目及原作者：Jackson-118。原有文件保留其版权与 MIT 许可声明；本仓库不代表 DSH、DeepSeek 或 Microsoft 官方项目。
