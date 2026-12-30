# LinkDrop

**无需安装手机 App 的 Windows 局域网文件传输工具。**

LinkDrop 允许 Windows 电脑与 Android、iOS 手机在同一局域网中互传文件、图片、链接和文字。手机通过浏览器扫码连接，无需账号和云服务器。

> v1.0 为首个预览版本。已完成编译及内部测试，真实手机扫码、系统托盘和局域网端到端测试仍待验证。

## 下载和运行

在 [dist/LinkDrop.exe](dist/LinkDrop.exe) 下载预编译程序（打开文件后选择 GitHub 的 Download / 下载原始文件），或按下文从源代码构建。程序未签名，系统可能显示未知发布者提示；请确认文件来源，不要关闭安全防护。

1. 在 Windows 上双击 LinkDrop.exe，默认浏览器自动打开电脑端。
2. 手机和电脑连接同一个可信、允许设备互访的局域网。
3. 手机扫描电脑页面二维码，或复制配对地址到手机浏览器。
4. 电脑端点击「允许」，开始双向传输。
5. 手机端收到文件后点击下载。电脑端文件默认保存到用户目录 Downloads\LinkDrop。
6. 在 Windows 系统托盘打开或更改文件保存位置，或者退出软件。

首次使用时，如 Windows 防火墙提示，请仅允许可信专用网络访问。

## 功能

- 二维码配对，电脑端确认连接。
- 双向发送文字、网址及代码。
- 多文件上传、拖拽、上传进度和下载。
- PNG、JPG、GIF、WebP、BMP 图片预览。
- 传输记录和自定义保存位置。
- 中文文件名、同名文件防覆盖。
- 系统托盘运行、退出及断开凭证撤销。
- 无需第三方服务器；单文件最大 2 GB、同时配对一部手机。

## 架构

```mermaid
flowchart LR
    Phone[Android / iOS 浏览器] <-->|局域网 HTTP| Server[Windows 本地 HTTP 服务]
    PC[电脑浏览器] <-->|本机 HTTP| Server
    Tray[WinForms 系统托盘] --> Server
    Server --> Disk[(本地文件与历史)]
```

| 层 | 技术 |
| --- | --- |
| Windows 应用 | C#、.NET Framework 4.x、WinForms |
| 网络 | TcpListener、HTTP、流式文件传输 |
| 前端 | HTML、CSS、原生 JavaScript |
| 配对 | 本地二维码、随机令牌、人工确认 |
| 存储 | 本地文件、JSON 历史记录 |

## 项目结构

```text
LinkDrop/
├── README.md
├── CHANGELOG.md
├── .gitignore
├── docs/
│   └── TESTING.md
├── dist/
│   ├── LinkDrop.exe
│   └── SHA256.txt
└── src/
    ├── LinkDrop.cs    # 本地 HTTP 服务与托盘应用
    ├── Qr.cs          # 二维码生成
    ├── SelfTest.cs    # 内部测试
    ├── index.html    # 响应式界面
    ├── style.css
    ├── app.js        # 配对、上传、轮询、预览及下载
    └── build.ps1     # 构建脚本
```

## 从源代码构建

环境：Windows、.NET Framework 4.x 与系统 C# 编译器。无需 Python、Node.js 或第三方依赖。

克隆仓库后，打开 PowerShell：

```powershell
cd src
.\build.ps1
```

生成的 LinkDrop.exe 位于 src 目录。

运行内部测试：

```powershell
.\build.ps1 -Test
```

## 安全及隐私

- HTTP 传输**未加密**；仅在可信局域网使用，不用于敏感资料。
- 不开放公共 Wi-Fi、不设置路由器端口转发。
- 随机配对令牌，电脑确认后方可访问当前会话。
- 文件与历史数据保存在电脑；退出软件不会删除这些数据。
- 不上传个人文件到 GitHub，也不提交历史记录、配对令牌及构建产生的测试数据。

## 故障排查

- 手机无法连接：检查两端是否同网、访客网络/AP 隔离、VPN 或专用网络防火墙规则。
- 多网卡环境：从电脑页面地址下拉框选取当前局域网地址。
- 配对失败：重新扫码，确认电脑端请求；请求有效期两分钟。
- 手机下载：由手机浏览器处理，不自动写入相册。
- 剪贴板权限：若自动粘贴不可用，请手动复制或粘贴。

## 版本与计划

- v1.0：基础双向传输、配对、图片预览、托盘、记录。
- 后续计划：真机联调、可靠性改进、安全传输、断点续传、多设备等（尚未实现）。

测试范围详见 [docs/TESTING.md](docs/TESTING.md)。

## 许可证

暂未选择开源许可证；公开或授权他人使用前，由仓库所有者决定。
