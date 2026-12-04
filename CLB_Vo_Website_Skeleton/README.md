# CLB Võ thuật Vũ Hổ - Hệ thống Quản lý

## 1. Giới thiệu
Dự án website quản lý câu lạc bộ võ thuật Vũ Hổ, cung cấp giải pháp toàn diện từ đăng ký tập thử, quản lý hội viên, gói tập, điểm danh QR, đến bán hàng và thống kê doanh thu.

## 2. Công nghệ sử dụng
- **Backend:** ASP.NET Core MVC (.NET 10), C#
- **Database:** Entity Framework Core, SQL Server
- **Authentication:** ASP.NET Core Identity
- **Realtime:** SignalR
- **Cloud Storage:** Cloudinary (Lưu trữ ảnh)
- **Frontend:** HTML5, CSS3, JavaScript, Bootstrap 5.3, Chart.js, Lucide Icons.
- **Thanh toán:** VietQR
- **AI:** Tích hợp Google Gemini API (Chatbot)

## 3. Yêu cầu hệ thống
- .NET 10 SDK
- SQL Server 2019 trở lên
- Tài khoản Cloudinary (để upload ảnh)

## 4. Hướng dẫn cài đặt
1. Clone project về máy.
2. Tạo `appsettings.json` cục bộ từ `appsettings.example.json` nếu file chưa có. `appsettings.json` bị Git bỏ qua; không commit file này hoặc lưu bí mật thật trong đó. Khi phát triển, cấu hình bằng User Secrets:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=...;Database=...;User Id=...;Password=...;TrustServerCertificate=True"
   dotnet user-secrets set "CloudinarySettings:CloudName" "..."
   dotnet user-secrets set "CloudinarySettings:ApiKey" "..."
   dotnet user-secrets set "CloudinarySettings:ApiSecret" "..."
   dotnet user-secrets set "JwtSecret" "..."
   dotnet user-secrets set "AISettings:ApiKey" "..."
   dotnet user-secrets set "EmailSettings:SmtpServer" "smtp.gmail.com"
   dotnet user-secrets set "EmailSettings:SmtpPort" "587"
   dotnet user-secrets set "EmailSettings:SenderName" "..."
   dotnet user-secrets set "EmailSettings:SenderEmail" "..."
   dotnet user-secrets set "EmailSettings:Username" "..."
   dotnet user-secrets set "EmailSettings:Password" "..."
   dotnet user-secrets set "Seed:AdminPassword" "..."
   dotnet user-secrets set "Seed:StaffPassword" "..."
   dotnet user-secrets set "Seed:MemberPassword" "..."
   ```
   Có thể cấu hình thêm `BankSettings:BankId`, `BankSettings:BankName`, `BankSettings:AccountNo` và `BankSettings:AccountName` khi muốn seed tài khoản ngân hàng mặc định.
3. Với môi trường Production, khai báo các biến môi trường tương ứng (dùng `__` thay dấu `:`):
   - `ConnectionStrings__DefaultConnection`
   - `CloudinarySettings__CloudName`, `CloudinarySettings__ApiKey`, `CloudinarySettings__ApiSecret`
   - `JwtSecret`, `AISettings__ApiKey`
   - `EmailSettings__SmtpServer`, `EmailSettings__SmtpPort`, `EmailSettings__SenderName`
   - `EmailSettings__SenderEmail`, `EmailSettings__Username`, `EmailSettings__Password`
   - `Seed__AdminPassword`, `Seed__StaffPassword`, `Seed__MemberPassword`
   - Tùy chọn: `BankSettings__BankId`, `BankSettings__BankName`, `BankSettings__AccountNo`, `BankSettings__AccountName`
   Nếu không đặt các mật khẩu `Seed:*`, ứng dụng sinh mật khẩu ngẫu nhiên cho tài khoản seed mới và ghi một lần vào log khởi động. Đổi mật khẩu trong log ngay sau lần đăng nhập đầu tiên.
4. Mở Terminal, chạy:
   ```bash
   dotnet restore
   dotnet ef database update
   dotnet run
   ```
4. Sau khi chạy ứng dụng, đăng nhập Admin và mở **Hệ thống & Cài đặt → Phân quyền chức năng** để chọn module cho role Staff, HLV hoặc Member. Quyền mặc định được khởi tạo khi ứng dụng chạy lần đầu sau migration; Admin luôn có toàn quyền.

## 5. Migration và vận hành
- Sau khi lấy phiên bản mới, áp dụng schema bằng `dotnet ef database update`.
- Tạo script SQL idempotent để triển khai bằng lệnh:
  ```bash
  dotnet ef migrations script --idempotent -o Migrations/CLBVo-idempotent.sql
  ```
- Báo cáo doanh thu, sản phẩm, gia hạn, điểm danh và hội viên nằm tại `/admin/reports`; trang này yêu cầu quyền `dashboard` hoặc `training-management`. Các tệp xuất dùng CSV UTF-8 BOM.
- Nhật ký thao tác và thùng rác hội viên/sản phẩm chỉ dành cho Admin. Xóa hội viên/sản phẩm là xóa mềm; lịch sử đơn hàng và điểm danh được giữ lại.
- Võ sinh đặt/hủy chỗ lớp tại `/portal/booking`; cần gói tập đang hoạt động, còn buổi và đúng hạn sử dụng.