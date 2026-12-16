# FileTool

**Tiếng Việt** · [English](#english) · [中文](#中文)

Công cụ miễn phí, mã nguồn mở (MIT) chạy trên **Windows / macOS / Linux**, giải nén là chạy, không cần cài .NET hay phần mềm thứ ba.

- **Tìm & Copy/Move**: quét nhiều thư mục (vài triệu file vẫn chạy), vừa quét vừa copy/move; tìm file, folder hoặc cả hai (folder trước, file sau); khớp tên chính xác / chứa / wildcard / theo ID (prefix + độ dài); lọc theo ngày tạo/sửa; xử lý trùng tên; ghi nhật ký CSV để hoàn tác.
- **LogQuery**: nhập danh sách SN/ID, quét file csv/txt/xlsx/xls trong nhiều thư mục gốc (theo folder hoặc theo file, lọc ngày), lấy **nguyên dòng** chứa dữ liệu; xuất Excel/CSV đúng như dòng gốc.
- Giao diện 3 ngôn ngữ: Tiếng Việt, English, 中文.

## Tải về và chạy
Vào [Releases](../../releases), tải file zip theo hệ điều hành, giải nén rồi chạy `FileTool`.

| Hệ điều hành | Lưu ý lần đầu |
|---|---|
| Windows 10+ | SmartScreen báo "unknown publisher" (bản chia sẻ không mua chữ ký số): bấm **More info → Run anyway** |
| macOS | Chuột phải `FileTool` → **Open**; nếu bị chặn: `xattr -d com.apple.quarantine FileTool` |
| Linux | `chmod +x FileTool`; cần môi trường desktop X11/Wayland |

## Dữ liệu demo để thử
Tạo vài trăm nghìn file (folder lồng nhau, nhiều đuôi, ngày khác nhau, có csv/xlsx) rồi thử ngay:
```
dotnet run --project tools/DemoData -c Release -- D:\FileTool_Demo 300000
```
Thư mục demo có `Production/LINE_x/Station_FCT_<ngày>/Batch_xx/...`, `Photos`, `Docs`, và 2 file danh sách: `demo_sn_list.txt` (SN thật + vài SN không tồn tại, dùng cho LogQuery), `demo_folder_names.txt`. Gợi ý thử:
- Tab Tìm & Copy: nguồn = thư mục demo, Tìm = Cả hai, tên chứa `Station_FCT` và `FCT`, lọc theo ngày, Copy sang thư mục khác.
- Tab LogQuery: thư mục gốc = `<demo>/Production`, Tìm theo Folder, tên `Station_FCT`, nạp `demo_sn_list.txt`.
(300.000 file chiếm khoảng 1–1,5 GB ổ đĩa.)

## Tự sửa giao diện / build
Cần [.NET 8 SDK](https://dotnet.microsoft.com/download).
```
dotnet run --project src/FileTool.App      # chạy thử
dotnet test                                # chạy test lõi
```
- Giao diện: `src/FileTool.App/MainWindow.axaml` (Avalonia XAML)
- Chuỗi đa ngôn ngữ: `src/FileTool.App/Loc.cs` (thêm 1 dòng cho vi/en/zh)
- Logic: `src/FileTool.Core` (không phụ thuộc UI, có unit test)

Phát hành: `git tag v1.0.0 && git push origin v1.0.0` → GitHub Actions build 4 bản và đính vào Release.

Mọi đóng góp (PR) đều được hoan nghênh. Giấy phép MIT.

---

## English
Free, open-source (MIT) tool for **Windows / macOS / Linux**. Unzip and run, nothing else to install (self-contained .NET 8).

- **Find & Copy/Move**: scans several folders (millions of files OK) and copies/moves while scanning; files, folders or both (folders first); name match exact / contains / wildcard / by ID; created/modified date filter; duplicate policy; CSV log for undo.
- **LogQuery**: paste SN/IDs, scan csv/txt/xlsx/xls under many roots (by folder or by file, date filter) and get the **whole matching line**; export to Excel/CSV as the original lines.
- UI languages: Vietnamese, English, Chinese.

Download from [Releases](../../releases), unzip, run `FileTool`. Windows: SmartScreen → *More info → Run anyway* (unsigned build). macOS: right-click → Open. Linux: `chmod +x FileTool`.

Build/edit: install the .NET 8 SDK, then `dotnet run --project src/FileTool.App`. UI is in `MainWindow.axaml`, strings in `Loc.cs`. PRs welcome.

## 中文
免费开源(MIT)工具,支持 **Windows / macOS / Linux**,解压即用,无需安装任何其他软件(自带 .NET 8 运行时)。

- **查找与复制/移动**:同时扫描多个文件夹(百万级文件也可),边扫描边复制/移动;可查文件、文件夹或两者(先文件夹后文件);名称完全匹配/包含/通配符/按ID;按创建或修改日期筛选;重名处理;生成CSV日志以便撤销。
- **日志查询(LogQuery)**:输入 SN/ID 列表,在多个根目录下扫描 csv/txt/xlsx/xls(按文件夹或按文件,可按日期筛选),提取**整行**数据;可按原始行导出 Excel/CSV。
- 界面语言:越南语、English、中文。

从 [Releases](../../releases) 下载对应系统的 zip,解压后运行 `FileTool`。Windows 提示 SmartScreen 时点击"更多信息 → 仍要运行"(未购买代码签名);macOS 右键 → 打开;Linux 先 `chmod +x FileTool`。

自行修改:安装 .NET 8 SDK 后执行 `dotnet run --project src/FileTool.App`;界面在 `MainWindow.axaml`,多语言文本在 `Loc.cs`。欢迎提交 PR。
