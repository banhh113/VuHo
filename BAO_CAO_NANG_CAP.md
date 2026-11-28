# Báo cáo nâng cấp website CLB Vũ Hổ — Giai đoạn 1

## 1. Kết quả kiểm tra
- Build bằng .NET SDK 10: **0 lỗi, 0 cảnh báo** (có biên dịch toàn bộ Razor view).
- Chạy thử ứng dụng: khởi động bình thường, `/health`, `/robots.txt`, file CSS/JS mới trả 200.
- Rate limit thử thực tế: một IP gửi POST `/dang-ky` lần thứ 6 trong 1 phút bị chặn (429), IP khác (qua `X-Forwarded-For`) không bị ảnh hưởng.
- Thẻ `<icon>` kiểm tra riêng: sinh đúng SVG Lucide; 47 view đã nhận diện thẻ này.
- **Chưa kiểm tra được:** giao diện trên trình duyệt và các trang cần database (môi trường kiểm tra không có SQL Server/trình duyệt) — xem checklist ở mục 5.

## 2. Đã làm
**Bảo mật**
- Bỏ chuỗi kết nối và khóa Cloudinary khỏi `appsettings.json` (dùng biến môi trường / User Secrets); Production thiếu cấu hình thì báo lỗi rõ ràng.
- Không còn mật khẩu hard-code: tài khoản mẫu lấy từ cấu hình hoặc sinh ngẫu nhiên; mật khẩu mặc định theo công thức cố định của hội viên đã bỏ — dùng mật khẩu ngẫu nhiên (`RandomNumberGenerator`), hiển thị 1 lần, không ghi vào `AdminNote`.
- Form đăng ký dùng `RegistrationInputModel` (validate phía server, chống over-posting); chuẩn hóa SĐT; tra cứu so khớp SĐT chính xác.
- Rate limit theo IP cho đăng ký / tra cứu; `ForwardedHeaders` để lấy đúng IP sau proxy Render.
- Đăng nhập có khóa tạm (5 lần sai / 10 phút).
- Sửa phân quyền: Staff vào được Dashboard + Đăng ký; `ChangeRole` chặn tự đổi quyền, role không tồn tại, gỡ Admin cuối cùng.
- Chatbot dùng `textContent` (không chèn HTML thô).

**Dữ liệu & logic (không đổi database, không migration)**
- Thống nhất giờ Việt Nam (`TimeHelper.NowVN()`), không còn `DateTime.Now`.
- `MedalHelper` thay các đoạn đếm huy chương trùng lặp (kể cả 7 view); hiển thị tên huy chương không emoji.
- Tạo thành viên: upload ảnh trước, rollback ảnh + tài khoản khi lỗi, không báo thành công giả; sửa lỗi `Edit` mất dữ liệu phụ khi form lỗi.

**Giao diện & trải nghiệm**
- Thay toàn bộ emoji làm icon bằng icon Lucide đơn sắc (thẻ `<icon>`), gỡ 88 dòng CSS "che emoji".
- Hệ token thiết kế (`tokens.css`): bỏ font Bungee, giảm bóng/phát sáng, bo góc, khoảng cách, chuyển động; `components.css`: focus ring cho bàn phím, skip link, hỗ trợ giảm chuyển động; `admin.css` tinh chỉnh nhẹ.
- Truy cập: 109 label đã liên kết với ô nhập, nút icon có `aria-label`, chatbot có `aria-expanded`, đóng bằng Esc.
- Bỏ file JS hero trùng (`hero-cinematic.js`).

**SEO & hiệu năng**
- Meta description, canonical, Open Graph; trang riêng tư (đăng nhập, portal, tra cứu) `noindex`; admin `noindex`.
- `/sitemap.xml`, `/robots.txt`; mô tả và ảnh OG riêng cho bài viết, sự kiện, thành viên, giải đấu.
- Social links chuyển sang ViewComponent bất đồng bộ + cache 5 phút (xóa cache khi admin sửa); trang chủ lấy 6 bài / 5 sự kiện, `AsNoTracking`, chỉ đọc cột huy chương.
- Ảnh Cloudinary hiển thị với `f_auto,q_auto` và giới hạn chiều rộng (URL trong database không đổi).
- Pin phiên bản glightbox; tách CSS/JS chatbot ra file riêng.

## 3. Việc cần làm trước khi deploy
1. **Xoay khóa DB và Cloudinary** (khóa cũ từng nằm trong file và thư mục `.git`): tạo khóa mới → đặt biến môi trường trên Render → deploy → thu hồi khóa cũ.
2. Đặt các biến môi trường ở `README.md` (thiếu thì Production không khởi động).
3. **Đổi mật khẩu** tài khoản `admin@vuhoclb.vn`, `staff@vuhoclb.vn` đã có sẵn trong DB (code không tự đổi), và reset mật khẩu các tài khoản hội viên tạo bằng công thức cũ.

## 4. Chưa làm (cần migration — Giai đoạn 2, 3)
Gói tập & thanh toán, lịch tập có cấu trúc (thứ/giờ/HLV), trang riêng Tin tức/Sự kiện/Thư viện, portal hội viên mở rộng, dashboard thống kê đăng ký, xuất Excel, audit log, bắt đổi mật khẩu lần đầu, giao diện admin nền sáng (hiện admin vẫn nền tối vì nhiều view dùng màu inline).

## 5. Checklist kiểm thử thủ công trước khi nộp
- Trang chủ: hero, icon, thẻ thành tích, thư viện ảnh (lightbox), nút mạng xã hội nổi, chatbot mở/đóng.
- `/dang-ky`: gửi form hợp lệ; để trống tên / SĐT sai; gửi nhiều lần liên tiếp; `/dang-ky/tra-cuu` với SĐT có khoảng trắng.
- Đăng nhập Admin và Staff (Staff chỉ thấy Dashboard + Đăng ký); sai mật khẩu 5 lần.
- Admin: thêm thành viên (email mới và email trùng), sửa thành viên, thêm giải đấu / thành tích với các mức huy chương, tạo bài viết (giờ mặc định đúng giờ VN).
- `/robots.txt`, `/sitemap.xml`, `/thanh-tich`, một trang chi tiết bài viết (xem nguồn trang có meta description).
