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
- **AI:** Trợ lý AI Vũ Hổ dùng Google Gemini API với dữ liệu CLB theo quyền (xem mục 6)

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
   Tạo `JwtSecret` ngẫu nhiên đủ độ dài bằng `openssl rand -base64 48` rồi đặt kết quả vào User Secrets; ứng dụng yêu cầu khóa có ít nhất 32 ký tự:
   ```bash
   dotnet user-secrets set "JwtSecret" "<JWT_SECRET_TU_LENH_OPENSSL>"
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
   # Luôn tạo và xác minh backup trước khi áp dụng migration
   powershell -ExecutionPolicy Bypass -File .\ops\Backup-SqlServer.ps1
   dotnet ef database update
   dotnet run
   ```
5. Sau khi chạy ứng dụng, đăng nhập Admin và mở **Hệ thống & Cài đặt → Phân quyền chức năng** để chọn module cho role Staff, HLV hoặc Member. Quyền mặc định được khởi tạo khi ứng dụng chạy lần đầu sau migration; Admin luôn có toàn quyền.

### Cấu hình bí mật
- Bắt buộc khi khởi động: `ConnectionStrings:DefaultConnection` và `JwtSecret` (ít nhất 32 ký tự). Production/Staging còn yêu cầu `CloudinarySettings:CloudName`, `CloudinarySettings:ApiKey` và `CloudinarySettings:ApiSecret`.
- Các tính năng tương ứng cần thêm `AISettings:ApiKey`, `EmailSettings:SmtpServer`, `EmailSettings:SmtpPort`, `EmailSettings:SenderName`, `EmailSettings:SenderEmail`, `EmailSettings:Username` và `EmailSettings:Password`.
- Dùng `dotnet user-secrets set "<KEY>" "<GIÁ_TRỊ>"` cho từng khóa ở môi trường phát triển; các lệnh cụ thể có trong bước cài đặt phía trên. Trên Render, khai báo các biến `ConnectionStrings__DefaultConnection`, `JwtSecret`, `CloudinarySettings__CloudName`, `CloudinarySettings__ApiKey`, `CloudinarySettings__ApiSecret`, `AISettings__ApiKey`, `EmailSettings__SmtpServer`, `EmailSettings__SmtpPort`, `EmailSettings__SenderName`, `EmailSettings__SenderEmail`, `EmailSettings__Username` và `EmailSettings__Password`. Không đưa giá trị thật vào Git hoặc README.

## 5. Migration và vận hành
- Ứng dụng **không tự chạy migration khi khởi động**. Sau khi lấy phiên bản mới, áp dụng schema bằng một trong hai cách sau (chọn cách phù hợp với môi trường):
  ```powershell
  dotnet ef database update
  # Hoặc chạy script SQL đã tạo bằng sqlcmd:
  sqlcmd -S <SERVER> -d <DATABASE> -E -i .\Migrations\CLBVo-idempotent.sql
  ```
- **Bắt buộc trước khi migration:** tạo BACPAC bằng `ops/Backup-SqlServer.ps1`, kiểm tra file hoàn tất và tuân theo quy trình `ops/RESTORE.md`. Chạy script mỗi ngày; chạy thêm lịch tuần với `-Weekly`. Script giữ 7 bản daily và 4 bản weekly. Cấu hình `SQL_CONNECTION_STRING` và `CLBVO_BACKUP_DIR` qua secret store của scheduler; không commit backup hoặc thông tin kết nối.
- Tạo script SQL idempotent để triển khai bằng lệnh:
  ```bash
  dotnet ef migrations script --idempotent -o Migrations/CLBVo-idempotent.sql
  ```
- Báo cáo doanh thu, sản phẩm, gia hạn, điểm danh và hội viên nằm tại `/admin/reports`; trang này yêu cầu quyền `dashboard` hoặc `training-management`. Các tệp xuất dùng CSV UTF-8 BOM.
- Nhật ký thao tác và thùng rác hội viên/sản phẩm chỉ dành cho Admin. Xóa hội viên/sản phẩm là xóa mềm; lịch sử đơn hàng và điểm danh được giữ lại.
- Võ sinh đặt/hủy chỗ lớp tại `/portal/booking`; cần gói tập đang hoạt động, còn buổi và đúng hạn sử dụng.
- **Health monitoring:** `/health/live` chỉ xác nhận tiến trình HTTP đang phản hồi; `/health/ready` xác nhận có thể kết nối SQL Server. `/health` giữ tương thích với probe liveness cũ. Giám sát readiness để rút instance khỏi traffic khi DB không sẵn sàng.
- **Staging:** dùng `ASPNETCORE_ENVIRONMENT=Staging`, tạo `appsettings.Staging.json` cục bộ từ `appsettings.Staging.example.json`, và cấu hình database, tài khoản Cloudinary, key ring cùng secret riêng. Không dùng chung database, Cloudinary account/prefix hoặc Data Protection key ring với Production. Staging tự trả `X-Robots-Tag: noindex, nofollow, noarchive` và `robots.txt` chặn toàn bộ crawl. Không commit file cấu hình staging có secret.
- **Cloudinary:** `CloudinarySettings:FolderPrefix` giữ ảnh dưới root `clb-vo` theo mặc định. Đặt `clb-vo/staging` ở Staging; các thư mục gọi hiện tại đã được chuẩn hóa để không lặp root.
- **Data Protection:** key ring được lưu trong SQL Server qua EF Core Data Protection và `AppDbContext`, dùng chung qua các lần deploy/instance. Migration tạo bảng key ring phải được áp dụng trước khi chạy ứng dụng; giữ database/backup được bảo vệ và dùng database riêng cho Staging. (Model context và migration tương ứng đang được tích hợp riêng.)
- **Di chuyển ảnh local một lần:** chạy lệnh từ thư mục dự án. Mặc định chỉ xem trước; thêm `--execute` để tải ảnh `/uploads/` lên Cloudinary và cập nhật các URL tương ứng trong DB. Lệnh cần database, Cloudinary credentials và tệp trong `wwwroot/uploads`; không có HTTP endpoint cho thao tác này:
  ```powershell
  dotnet run -- --migrate-uploads-to-cloudinary
  dotnet run -- --migrate-uploads-to-cloudinary --execute
  ```
- **Staging banner integration:** partial `Views/Shared/_EnvironmentBanner.cshtml` đã sẵn sàng; hook cần đặt trong `Views/Shared/_Layout.cshtml` ngay sau thẻ `<body>`: `@await Html.PartialAsync("_EnvironmentBanner")`.

## 6. Trợ lý AI Vũ Hổ
- **Mô hình:** Google Gemini qua `AISettings:ApiKey` / `AISettings__ApiKey` (model cấu hình bằng `AISettings:Model`, mặc định trong `appsettings.example.json`). Không có API key thì trợ lý vẫn trả lời bằng dữ liệu nội bộ (fallback cục bộ), không gọi mạng.
- **Phạm vi theo đăng nhập (xử lý phía server, không nhận Role/MemberId từ trình duyệt):** Khách chưa đăng nhập chỉ hỏi thông tin công khai (gói tập, lịch tập, học phí, tập thử). Hội viên đã đăng nhập tra được gói tập/điểm danh/đơn đăng ký **của chính mình** trong Member Portal; trợ lý không tự gia hạn hay thay đổi dữ liệu. Staff chỉ xem dữ liệu do mình xử lý (và tồn kho khi có quyền `inventory`); Admin xem tổng hợp toàn CLB tại trang trợ lý quản trị và panel trên Dashboard.
- **Hội thoại:** widget trên toàn site (kể cả khu vực quản trị) và trang trợ lý quản trị dùng chung một backend (`AiAssistantService`). Lịch sử được lưu trong DB (`AiConversations`/`AiChatMessages`, migration `AddAiConversations`); khách được nhận cookie httpOnly ngẫu nhiên, hội thoại khách tự xóa sau 7 ngày. Bấm **Xóa hội thoại** để xóa phía server.
- **Vận hành:** tạo backup rồi áp dụng migration như mục 5 trước khi chạy bản mới (`dotnet ef database update`). Endpoint: `POST /api/AIChat/ask`, `GET /api/AIChat/history`, `POST /api/AIChat/clear`, `POST /admin/assistant/ask` (Admin/Staff, quyền `ai-assistant`).
