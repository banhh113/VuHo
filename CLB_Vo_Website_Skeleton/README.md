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
2. Cấu hình file `appsettings.json` (hoặc dùng User Secrets / Biến môi trường):
   - `ConnectionStrings:DefaultConnection`: Chuỗi kết nối SQL Server.
   - `CloudinarySettings`: CloudName, ApiKey, ApiSecret.
   - `BankSettings`: Cấu hình ngân hàng cho VietQR.
   - `AISettings`: API Key của Google Gemini.
3. Mở Terminal, chạy các lệnh:
   ```bash
   dotnet restore
   dotnet ef database update
   dotnet run
   ```
4. Sau khi chạy ứng dụng, đăng nhập Admin và mở **Hệ thống & Cài đặt → Phân quyền chức năng** để chọn module cho role Staff, HLV hoặc Member. Quyền mặc định được khởi tạo khi ứng dụng chạy lần đầu sau migration; Admin luôn có toàn quyền.