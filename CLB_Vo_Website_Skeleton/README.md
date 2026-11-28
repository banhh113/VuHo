# CLB Võ thuật Vũ Hổ — Website quản lý

ASP.NET Core MVC (.NET 10), EF Core + SQL Server, ASP.NET Identity (Admin / Staff / HLV / Member), ảnh lưu trên Cloudinary.

## Cấu hình (bắt buộc, KHÔNG ghi khóa vào file appsettings.json)

| Khóa | Dùng cho |
|---|---|
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối SQL Server |
| `CloudinarySettings__CloudName`, `CloudinarySettings__ApiKey`, `CloudinarySettings__ApiSecret` | Upload ảnh |
| `Seed__AdminPassword`, `Seed__StaffPassword` (tùy chọn) | Mật khẩu tài khoản mẫu khi tạo mới; bỏ trống thì hệ thống sinh ngẫu nhiên và ghi 1 lần vào log |

- **Máy dev:** dùng User Secrets, ví dụ  
  `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<chuỗi kết nối>"`
- **Production (Render, Docker…):** đặt các biến môi trường ở trên. Thiếu cấu hình ở Production thì ứng dụng báo lỗi và dừng khi khởi động.
- Mẫu cấu hình: `appsettings.example.json`.

## Chạy

```
dotnet run
```

Database được quản lý bằng EF Core migrations (thư mục `Migrations/`); các nâng cấp gần đây **không thêm migration**.

## Cấu trúc đáng chú ý

- `TagHelpers/IconTagHelper.cs` + `Helpers/IconData.cs`: thẻ `<icon name="save" size="16" />` hiển thị icon Lucide (SVG inline, đơn sắc).
- `Helpers/MedalHelper.cs`: phân loại / hiển thị huy chương (xử lý cả dữ liệu cũ có emoji).
- `Helpers/TimeHelper.cs`: giờ Việt Nam (`NowVN()`); mọi chỗ lưu/so sánh thời gian dùng helper này.
- `Helpers/CloudinaryUrl.cs`, `Helpers/SeoHelper.cs`: tối ưu URL ảnh, tạo mô tả SEO.
- `wwwroot/css/`: `site.css` (cũ) + `tokens.css`, `components.css`, `admin.css`, `chat.css` (hệ thiết kế mới, nạp sau `site.css`).
- `/sitemap.xml`, `/robots.txt`: sinh động trong `HomeController`.
