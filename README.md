# FileTool

Công cụ miễn phí, mã nguồn mở (MIT) để **tìm và copy/move file hàng loạt** và **tra SN/ID trong log CSV/TXT/Excel**. Viết bằng C# / .NET 8, chạy Windows, macOS, Linux.

> Đang phát triển: phần lõi (`src/FileTool.Core`) đã xong và có test; giao diện (Avalonia) đang làm.

## Tính năng
- Tìm file/folder theo tên chính xác, chứa, wildcard `*?`, hoặc theo ID (prefix + độ dài); lọc theo ngày tạo/sửa.
- Quét và copy/move **song song, vừa quét vừa làm**, chịu được vài triệu file; chọn cả folder và file thì xong folder rồi mới đến file.
- Mọi thao tác ghi vào file nhật ký CSV (nguồn → đích) để tra lại hoặc hoàn tác.
- LogQuery: đọc CSV, TXT, Excel (xlsx/xls) nhiều luồng; dòng nào có ID cần tìm thì lấy nguyên dòng; xuất đúng như file gốc.

## Build và test
```
dotnet test
```

## License
MIT, xem [LICENSE](LICENSE).
