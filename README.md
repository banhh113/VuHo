<div align="center">

# 🥋 CLB Võ Vũ Hổ — Website quản lý câu lạc bộ võ thuật

**Số hóa toàn bộ vòng đời một võ sinh: đăng ký → duyệt → mua gói → điểm danh QR → theo dõi tiến độ.**

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4?logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-10.0-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?logo=microsoftsqlserver&logoColor=white)
![ASP.NET Identity](https://img.shields.io/badge/ASP.NET-Identity-0078D4?logo=microsoft&logoColor=white)
![SignalR](https://img.shields.io/badge/SignalR-Realtime-512BD4?logo=dotnet&logoColor=white)
![Cloudinary](https://img.shields.io/badge/Cloudinary-Media-3448C5?logo=cloudinary&logoColor=white)
![Gemini](https://img.shields.io/badge/Google%20Gemini-AI%20Chat-8E75B2?logo=googlegemini&logoColor=white)
![Sentry](https://img.shields.io/badge/Sentry-Monitoring-362D59?logo=sentry&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Ready-2496ED?logo=docker&logoColor=white)

![Controllers](https://img.shields.io/badge/Controllers-44-blue)
![Services](https://img.shields.io/badge/Services-31-blue)
![Models](https://img.shields.io/badge/Models-47-blue)
![Tables](https://img.shields.io/badge/B%E1%BA%A3ng%20CSDL-46-blue)
![Migrations](https://img.shields.io/badge/Migrations-52-blue)
![Roles](https://img.shields.io/badge/Vai%20tr%C3%B2-Admin%20%7C%20Staff%20%7C%20Coach%20%7C%20Member-orange)
![Môn học](https://img.shields.io/badge/M%C3%B4n%20h%E1%BB%8Dc-NET108-success)
![Loại](https://img.shields.io/badge/Lo%E1%BA%A1i-%C4%90%E1%BB%93%20%C3%A1n%20m%C3%B4n%20h%E1%BB%8Dc-lightgrey)

</div>

---

## 📌 Mục lục

1. [Website này là gì?](#1--website-này-là-gì)
2. [Bài toán và người dùng](#2--bài-toán-và-người-dùng)
3. [Tính năng](#3--tính-năng)
4. [Luồng nghiệp vụ chính](#4--luồng-nghiệp-vụ-chính)
5. [Vai trò và phân quyền](#5--vai-trò-và-phân-quyền)
6. [Kiến trúc](#6--kiến-trúc)
7. [Quyết định kiến trúc (ADR)](#7--quyết-định-kiến-trúc-adr)
8. [Công nghệ sử dụng](#8--công-nghệ-sử-dụng)
9. [Cài đặt và chạy](#9--cài-đặt-và-chạy)
10. [Bảo mật](#10--bảo-mật)
11. [Đánh giá chất lượng mã nguồn](#11--đánh-giá-chất-lượng-mã-nguồn)
12. [Hạn chế và hướng phát triển](#12--hạn-chế-và-hướng-phát-triển)
13. [Cấu trúc thư mục](#13--cấu-trúc-thư-mục)
14. [Thành viên nhóm](#14--thành-viên-nhóm)

> **Phạm vi tài liệu.** README này được viết dựa trên việc đọc mã nguồn C# (Controllers, Services, Models, Data, Filters, Middleware, Hubs, Migrations, `Program.cs`). Các phần **Views, wwwroot, Helpers, `CLBVo.csproj`, Dockerfile, tests** không nằm trong bản được phân tích; mục nào phụ thuộc vào chúng đều được đánh dấu **⚠️ cần xác nhận**.

---

## 1. 🥋 Website này là gì?

**CLB Võ Vũ Hổ** là website vừa **giới thiệu câu lạc bộ** (cho khách bên ngoài) vừa là **hệ thống quản lý nội bộ** (cho võ sinh, huấn luyện viên, nhân viên và quản trị viên).

| Nhìn nhanh | |
|---|---|
| **Loại ứng dụng** | Web ASP.NET Core MVC, render phía server (Razor Views) |
| **Đối tượng** | CLB võ thuật (Boxing, Kickboxing…) quy mô nhỏ và vừa |
| **Giá trị cốt lõi** | Gắn **tiền** (thanh toán gói tập) với **quyền lợi tập luyện** (số buổi, thời hạn) bằng quy trình có trạng thái và có dấu vết |
| **Quy mô mã nguồn** | 44 controller · 31 service · 47 model · 46 bảng CSDL · 52 migration · khoảng 21.500 dòng C# (không tính migration) |
| **Giao diện** | Khoảng 83 màn hình theo tài liệu đồ án (⚠️ thư mục Views không có trong bản phân tích) |

---

## 2. 🎯 Bài toán và người dùng

> **Phương pháp:** phân tích từ thiết kế và hành vi của hệ thống, **chưa phải khảo sát người dùng thật**. Các "nhu cầu" dưới đây là giả thuyết thiết kế, cần đối chiếu với CLB thực tế trước khi dùng làm số liệu.

### 2.1 Bài toán chung

Một CLB võ nhỏ thường nhận học viên qua tin nhắn, thu học phí bằng chuyển khoản và điểm danh bằng sổ. Hậu quả: khó biết **ai đã trả tiền, còn bao nhiêu buổi, ai bảo lưu hay chuyển nhượng, và ai đã sửa dữ liệu**.

Hệ thống giải quyết bằng cách biến mỗi việc đó thành **một quy trình có trạng thái, có người chịu trách nhiệm và có nhật ký**.

### 2.2 Các nhóm người dùng

| Nhóm | Đặc điểm | Nhu cầu chính |
|---|---|---|
| **Khách quan tâm** | Chưa đăng nhập | Xem thông tin, đăng ký tập thử, biết đơn của mình tới đâu |
| **Võ sinh** (Member) | Có tài khoản, đã được duyệt | Biết tiền đã được ghi nhận chưa, còn bao nhiêu buổi, bận thì xử lý thế nào |
| **Huấn luyện viên** (Coach) | Có tài khoản | Biết lớp mình có ai, điểm danh nhanh, ghi nhận xét tiến độ |
| **Nhân viên** (Staff) | Có tài khoản, quyền do Admin cấp | Xử lý đăng ký, xác nhận thanh toán, hỗ trợ khách |
| **Quản trị viên** (Admin) | Toàn quyền | Kiểm soát tiền, duyệt các yêu cầu nhạy cảm, truy vết thao tác |

### 2.3 Vấn đề → Giải pháp

| Vấn đề (giả thuyết) | Hệ thống xử lý | Ảnh hưởng |
|---|---|---|
| Đăng ký qua tin nhắn nên dễ sót, khách không biết đơn tới đâu | Mã đăng ký, 6 trạng thái xử lý, trang tra cứu, email xác nhận | Cao |
| Đối chiếu chuyển khoản thủ công, dễ quên cộng buổi | Mã tham chiếu VietQR; xác nhận xong **gói tự kích hoạt** | Cao |
| Điểm danh bằng sổ, trừ buổi sai hoặc bị gian lận | Quét QR, tự trừ đúng 1 buổi, **khóa dữ liệu khi quét đồng thời** | Cao |
| Xin nghỉ, chuyển nhượng, hoàn tiền xử lý miệng nên dễ tranh cãi | Mỗi việc là một yêu cầu `Pending` → Admin duyệt | Trung bình |
| Nhiều người quản lý nhưng không biết ai sửa gì | Phân quyền theo vai trò, Audit Log, thùng rác | Trung bình |

### 2.4 Câu hỏi cần nghiên cứu thêm

- CLB hiện đang quản lý bằng công cụ gì (sổ giấy, Excel, Zalo)? Cần số liệu thật về thời gian xử lý.
- Võ sinh có cần xem nhận xét tiến độ của HLV trên cổng của mình không? (⚠️ chưa xác nhận được màn hình phía võ sinh)
- Có cần tích hợp thanh toán tự động không, hay đối chiếu thủ công là đủ với quy mô CLB?

---

## 3. ✨ Tính năng

### 3.1 Sáu nhóm tính năng nổi bật

| # | Tính năng | Điểm đáng chú ý |
|---|---|---|
| 1 | **Đăng ký tập thử → duyệt thành võ sinh** | CAPTCHA, giới hạn 5 lượt/phút/IP, người dưới 18 tuổi bắt buộc có người giám hộ, ghi nhận đồng ý xử lý dữ liệu và miễn trừ trách nhiệm |
| 2 | **Mua gói tập, thanh toán VietQR, hoàn tiền** | Tự tính số buổi, kích hoạt gói trong 1 transaction, chống kích hoạt trùng, lưu giá và tên gói tại thời điểm mua |
| 3 | **Điểm danh bằng mã QR** | Mã QR của CLB đổi được bất kỳ lúc nào, trừ đúng 1 buổi, chống điểm danh trùng trong ngày |
| 4 | **Cổng võ sinh và HLV** | Đặt/hủy lớp, bảo lưu, chuyển nhượng gói, nhận xét tiến độ, tác vụ nền tự mở lại gói |
| 5 | **Phân quyền linh hoạt + truy vết** | Admin bật/tắt quyền cho từng vai trò trên giao diện, Audit Log, thùng rác |
| 6 | **Trợ lý AI và chat nhân viên** | Trả lời theo quyền người hỏi, hiểu tiếng Việt không dấu, chuyển sang nhân viên thật |

### 3.2 Chức năng theo vai trò

<details>
<summary><b>👤 Khách truy cập</b></summary>

- Xem giới thiệu CLB, bộ môn, đội ngũ, tin tức, sự kiện, giải đấu, thành tích, thư viện ảnh, gói tập, cửa hàng
- Đăng ký tập thử và **tra cứu đơn bằng mã đăng ký**
- Chat với trợ lý AI (chỉ thông tin công khai)
- Đọc chính sách và điều khoản

</details>

<details>
<summary><b>🥋 Võ sinh (Member)</b></summary>

- Mua gói tập, chuyển khoản qua VietQR, theo dõi trạng thái thanh toán
- Yêu cầu hoàn tiền
- Đặt và hủy lịch lớp (kiểm tra gói còn hạn, còn buổi, lớp còn chỗ)
- Điểm danh bằng QR, xem mã QR cá nhân
- Xin bảo lưu gói, xin chuyển nhượng gói cho người khác
- Mua hàng tại cửa hàng, xem đơn hàng
- Gửi phản hồi, nhận thông báo thời gian thực (SignalR)

</details>

<details>
<summary><b>🧑‍🏫 Huấn luyện viên (Coach)</b></summary>

- Xem lớp phụ trách, lịch dạy, danh sách võ sinh
- Điểm danh thủ công (không trừ buổi) và quét QR điểm danh thay võ sinh trong lớp mình
- Ghi nhận xét tiến độ cho từng võ sinh

</details>

<details>
<summary><b>🧾 Nhân viên (Staff) và 🛡️ Quản trị viên (Admin)</b></summary>

- Xử lý đơn đăng ký, tạo tài khoản võ sinh từ đơn
- Xác nhận hoặc từ chối thanh toán
- Quản lý lớp học, xếp, chuyển, gỡ võ sinh
- Quản lý thành viên, HLV, gói tập, môn võ, địa điểm, khung giờ
- Quản lý nội dung: bài viết, sự kiện, thư viện ảnh, giải đấu, thành tích, mạng xã hội
- Bán hàng: sản phẩm, đơn hàng, POS tại quầy, mã giảm giá, kho
- Thu chi, báo cáo, xuất Excel (điểm danh, hội viên, đơn hàng)
- **Chỉ Admin:** duyệt hoàn tiền, duyệt bảo lưu và chuyển nhượng, quản lý tài khoản và phân quyền, xem Audit Log, khôi phục từ thùng rác

</details>

### 3.3 Tác vụ chạy nền

| Tác vụ | Chu kỳ | Việc làm |
|---|---|---|
| `NotificationBackgroundService` | 24 giờ | Chốt gói hết hạn, nhắc gia hạn trước 3 ngày (qua SignalR), mở lại gói hết kỳ bảo lưu |
| `RetentionCleanupBackgroundService` | Định kỳ | Dọn dữ liệu cũ (nhật ký, hồ sơ đã xóa mềm quá hạn) |

---

## 4. 🔄 Luồng nghiệp vụ chính

### 4.1 Hành trình một võ sinh

```mermaid
flowchart LR
A["Khách điền form đăng ký<br/>CAPTCHA + giới hạn 5 lượt/phút"] --> B["Admin cập nhật trạng thái<br/>New → Contacting → Confirmed"]
B --> C{"Khách đồng ý<br/>tham gia?"}
C -- Không --> X["Archived hoặc Cancelled"]
C -- Có --> D["Admin bấm Tạo tài khoản<br/>sinh Member + hồ sơ, đơn → Joined"]
D --> E["Mua gói tập<br/>(4.2)"]
E --> F["Gói Active"]
F --> G["Điểm danh QR<br/>(4.3)"]
G --> H["HLV ghi nhận xét tiến độ"]
```

### 4.2 Mua gói, thanh toán VietQR, hoàn tiền

```mermaid
flowchart TD
A["Võ sinh chọn gói"] --> B["Tạo giao dịch + mã tham chiếu + QR VietQR<br/>AwaitingTransfer"]
B --> C["Võ sinh chuyển khoản, bấm Báo đã chuyển<br/>AwaitingReview"]
C --> D{"Admin/Staff<br/>đối chiếu sao kê"}
D -- Từ chối --> R["Rejected"]
D -- Xác nhận --> E["Confirmed"]
E --> F["Kích hoạt gói trong 1 transaction<br/>buổi = số buổi/tuần × 4 × số tháng"]
F --> G["Gói Active"]
G --> H["Võ sinh yêu cầu hoàn tiền<br/>RefundRequested"]
H --> I{"Chỉ Admin duyệt"}
I -- Duyệt --> J["Refunded: hủy đúng gói do giao dịch này kích hoạt"]
I -- Từ chối --> G
```

### 4.3 Điểm danh QR và trừ buổi

```mermaid
flowchart TD
A["Admin hiển thị QR của CLB<br/>(đổi mã bất kỳ lúc nào)"] --> B["Võ sinh quét<br/>hoặc HLV/Admin/Staff quét thay"]
B --> C{"Token khớp<br/>mã hiện hành?"}
C -- Không --> X["Từ chối: mã hết hiệu lực"]
C -- Có --> D["Transaction + khóa dòng võ sinh<br/>UPDLOCK, HOLDLOCK"]
D --> E{"Chưa điểm danh hôm nay?<br/>Gói Active còn hạn, còn buổi?"}
E -- Không --> Y["Báo lỗi, không ghi nhận"]
E -- Có --> F["Trừ 1 buổi + ghi AttendanceRecord"]
F --> G{"Còn buổi?"}
G -- Hết --> H["Gói → Expired"]
G -- Còn --> I["Commit"]
H --> I
```

### 4.4 Bảo lưu và chuyển nhượng gói

```mermaid
flowchart LR
A["Võ sinh gửi yêu cầu"] --> B["Pending"]
B --> C{"Admin duyệt"}
C -- Từ chối --> D["Ghi chú lý do"]
C -- Bảo lưu --> E["Gói Paused + cộng bù ngày vào hạn"]
E --> F["Tác vụ nền: hết kỳ → Active"]
C -- Chuyển nhượng --> G["Gói đổi sang tên người nhận"]
```

### 4.5 Bảng trạng thái chính

| Đối tượng | Các trạng thái |
|---|---|
| Đơn đăng ký | `New` → `Contacting` → `Confirmed` → `Joined` · `Archived` · `Cancelled` |
| Thanh toán | `AwaitingTransfer` → `AwaitingReview` → `Confirmed` / `Rejected` → `RefundRequested` → `Refunded` |
| Gói tập | `Active` · `Paused` · `Expired` |
| Yêu cầu bảo lưu, chuyển nhượng | `Pending` → duyệt hoặc từ chối |
| Đặt lớp | `Booked` · `Cancelled` |

> Ghi chú: `Joined` do hệ thống tự đặt khi Admin bấm **Tạo tài khoản**; đơn đã `Joined` không đổi trạng thái được nữa.

---

## 5. 🔐 Vai trò và phân quyền

Hệ thống dùng **hai lớp** kiểm soát truy cập:

1. **Lớp 1 — Vai trò cố định (ASP.NET Identity):** `Admin`, `Staff`, `Coach`, `Member`.
2. **Lớp 2 — Quyền chi tiết (`[RequireRolePermission("khóa-quyền")]`):** Admin bật/tắt từng quyền cho từng vai trò ngay trên giao diện, dữ liệu lưu trong bảng `RolePermissions`. Admin luôn có toàn quyền.

### 5.1 Việc chỉ Admin làm được (khóa cứng bằng `[Authorize(Roles = "Admin")]`)

Quản lý tài khoản và phân quyền · Audit Log · Thùng rác · Mã giảm giá · Duyệt hoàn tiền · Duyệt bảo lưu và chuyển nhượng · Một số thao tác tài chính và đơn hàng.

### 5.2 Quyền chi tiết theo module

| Khóa quyền | Module | Võ sinh | HLV | Staff |
|---|---|:---:|:---:|:---:|
| `member-portal` | Cổng võ sinh: đặt lớp, bảo lưu, mã QR | ✅ | – | – |
| `member-payments` | Mua gói, chuyển khoản, hoàn tiền | ✅ | ✅ | ⚙️ |
| `member-feedback` | Gửi phản hồi | ✅ | ✅ | ⚙️ |
| `shop-use` | Mua hàng, giỏ hàng, đơn của tôi | ✅ | ✅ | ⚙️ |
| `check-in` | Quét QR điểm danh | ✅ | ✅ | ⚙️ |
| `coach-schedule` | Lớp dạy, điểm danh tay, nhận xét tiến độ | – | ✅ | ⚙️ |
| `registrations` | Đơn đăng ký tập thử | – | – | ⚙️ |
| `payment-management` | Xác nhận thanh toán, tài khoản ngân hàng | – | – | ⚙️ |
| `class-management`, `training-management` | Lớp, gói tập, môn võ, địa điểm, khung giờ, giải đấu | – | – | ⚙️ |
| `shop-management`, `inventory-management` | Sản phẩm, đơn hàng, POS, kho | – | – | ⚙️ |
| `financial-management` | Sổ thu chi, báo cáo | – | – | ⚙️ |
| `club-content`, `club-settings` | Bài viết, sự kiện, ảnh, thông tin CLB | – | – | ⚙️ |
| `ai-assistant`, `support-inbox` | Trợ lý AI nội bộ, hộp thư hỗ trợ | – | ⚙️ | ⚙️ |
| `feedback-management`, `dashboard` | Xử lý phản hồi, trang tổng quan | – | – | ⚙️ |

✅ có sẵn mặc định · ⚙️ Admin tự bật/tắt trên màn Phân quyền · – không có.

> ⚠️ **Cần xác nhận:** bảng mặc định quyền được định nghĩa trong `RolePermissionCatalog` (thư mục `Helpers/`, không có trong bản phân tích). Cột HLV được xác nhận qua `DbSeeder`; cột Võ sinh và Staff suy ra từ cách gắn quyền vào controller. Hãy đối chiếu với màn **Phân quyền** trên bản chạy thật.

---

## 6. 🏗️ Kiến trúc

### 6.1 Tổng quan

```mermaid
flowchart TB
subgraph Client["Trình duyệt"]
UI["Razor Views + JS"]
end
subgraph App["ASP.NET Core MVC (CLBVo)"]
MW["Middleware<br/>GlobalException · RequestLogging · AccountSecurity"]
FL["Filters<br/>RequireRolePermission · RequireCurrentPolicies"]
CT["Controllers (44)"]
SV["Services (31)<br/>Attendance · SubscriptionActivation · Discount · AI · Notification…"]
HUB["SignalR Hub<br/>/notificationHub"]
BG["Hosted Services<br/>Notification · RetentionCleanup"]
end
DB[("SQL Server<br/>46 bảng · EF Core")]
EXT1["Cloudinary<br/>(ảnh)"]
EXT2["Google Gemini<br/>(chatbot)"]
EXT3["Email"]
EXT4["Sentry"]
UI --> MW --> FL --> CT --> SV --> DB
CT --> HUB
BG --> SV
SV --> EXT1
SV --> EXT2
SV --> EXT3
MW -.-> EXT4
```

**Mô hình:** MVC nhiều lớp, logic nghiệp vụ tập trung ở `Services/` với các nghiệp vụ nhạy cảm (kích hoạt gói, điểm danh, chấm điểm AI), còn `Controllers/` điều phối request và kiểm tra quyền.

### 6.2 Nhóm dữ liệu chính (46 bảng)

| Nhóm | Thực thể (DbSet trong `AppDbContext`) |
|---|---|
| Người dùng, quyền, đồng ý | `Member`, `RolePermission`, `ConsentRecord`, `UserActivity` (kèm các bảng ASP.NET Identity) |
| Đăng ký | `Registration` |
| Gói tập và thanh toán | `TrainingPackage`, `MemberSubscription`, `PackagePayment`, `BankAccount`, `PauseRequest`, `SubscriptionTransferRequest` |
| Lớp học và điểm danh | `ClassSchedule`, `ClassScheduleMonthOverride`, `ClassEnrollment`, `ClassEnrollmentHistory`, `ClassBooking`, `AttendanceRecord`, `AttendanceQrState`, `ProgressNote`, `TimeSlot` |
| Cửa hàng và tài chính | `Product`, `ProductCategory`, `Order`, `OrderItem`, `DiscountCode`, `DiscountRedemption`, `InventoryMovement`, `FinancialEntry` |
| Nội dung CLB | `Post`, `ClubEvent`, `GalleryImage`, `Tournament`, `TournamentResult`, `Achievement`, `MartialArt`, `ClubLocation`, `SocialLink`, `ClubInfo` |
| Trợ lý AI | `AiConversation`, `AiChatMessage`, `AiFaq`, `AiAuditLog` |
| Hệ thống | `AuditLog`, `Notification`, `Feedback`, `DataProtectionKey` |

> Một số thực thể (ví dụ hồ sơ võ sinh) dùng xóa mềm và xuất hiện trong thùng rác của Admin để khôi phục.

---

## 7. 🧭 Quyết định kiến trúc (ADR)

Các quyết định then chốt được ghi lại theo mẫu ADR (bối cảnh, phương án, đánh đổi, hệ quả).

<details>
<summary><b>ADR-001 — Khóa bi quan khi điểm danh và đặt lớp</b> · <i>Trạng thái: Đã áp dụng</i></summary>

**Bối cảnh.** Hai lượt quét QR (hoặc đặt lớp) đến cùng lúc có thể cùng thấy "còn buổi/còn chỗ" rồi cùng trừ, dẫn tới sai số buổi hoặc vượt sức chứa.

| Phương án | Độ phức tạp | Chống đua | Đánh đổi |
|---|---|---|---|
| A. Khóa lạc quan (RowVersion, thử lại) | Trung bình | Tốt | Phải xử lý thử lại khi xung đột |
| **B. Khóa bi quan `UPDLOCK, HOLDLOCK` trong transaction** | Thấp | Rất tốt | Các request cùng một dòng phải xếp hàng |
| C. Khóa ở tầng ứng dụng (lock/queue) | Cao | Kém khi chạy nhiều instance | Không an toàn khi mở rộng ngang |

**Quyết định.** Chọn **B**, dùng `FromSqlInterpolated` (tham số hóa, an toàn injection) trên bảng `Members` và `ClassSchedules` (xem `QrController`, `MemberPortalController`, `AdminClassesController`).

**Hệ quả.** Dễ → đúng số buổi dù quét đồng thời. Khó → tranh chấp trên cùng một dòng làm chậm nhẹ. Cần xem lại → nếu tải rất lớn.

</details>

<details>
<summary><b>ADR-002 — Xác nhận thanh toán thủ công kèm VietQR</b> · <i>Trạng thái: Đã áp dụng (có thể nâng cấp)</i></summary>

**Bối cảnh.** CLB nhỏ nhận chuyển khoản trực tiếp vào tài khoản ngân hàng, cần kiểm soát tiền chặt chẽ.

| Phương án | Độ phức tạp | Chi phí | Đánh đổi |
|---|---|---|---|
| **A. VietQR + Admin/Staff đối chiếu sao kê** | Thấp | Không phí cổng | Không tức thì, cần người xác nhận |
| B. Webhook ngân hàng / cổng thanh toán | Cao | Có phí, cần hợp đồng | Tự động nhưng phụ thuộc bên thứ ba |

**Quyết định.** Chọn **A**: tạo giao dịch kèm mã tham chiếu và QR, người có quyền `payment-management` xác nhận, sau đó **gói tự kích hoạt** trong cùng transaction.

**Hệ quả.** Dễ → triển khai nhanh, CLB nắm quyền kiểm soát. Khó → độ trễ xác nhận. Cần xem lại → tích hợp webhook khi lượng giao dịch tăng.

</details>

<details>
<summary><b>ADR-003 — Phân quyền hai lớp, lưu trong cơ sở dữ liệu</b> · <i>Trạng thái: Đã áp dụng</i></summary>

| Phương án | Linh hoạt | Đánh đổi |
|---|---|---|
| A. Chỉ vai trò cố định (`[Authorize(Roles=…)]`) | Thấp | Đổi quyền phải sửa code và deploy lại |
| B. Policy định nghĩa trong code | Trung bình | Vẫn cần deploy khi đổi |
| **C. Vai trò + bảng quyền chi tiết trong DB** | Cao | Thêm một bảng và bộ lọc kiểm tra mỗi request |

**Quyết định.** Chọn **C**: `RolePermissionFilter` kiểm tra khóa quyền; Admin bỏ qua kiểm tra; một số thao tác nhạy cảm vẫn khóa cứng ở lớp vai trò.

**Hệ quả.** Dễ → Admin chỉnh quyền không cần dev. Khó → cần seed đầy đủ khóa quyền (đã có trong `DbSeeder`).

</details>

<details>
<summary><b>ADR-004 — Trợ lý AI chỉ gọi công cụ có kiểm soát</b> · <i>Trạng thái: Đã áp dụng</i></summary>

| Phương án | An toàn dữ liệu | Đánh đổi |
|---|---|---|
| A. Cho AI tự sinh truy vấn SQL | Thấp | Nguy cơ lộ dữ liệu, khó kiểm soát |
| **B. Phân tích ý định rồi gọi công cụ (tool) định sẵn theo quyền** | Cao | Phải viết từng công cụ |
| C. Chỉ FAQ tĩnh | Rất cao | Kém linh hoạt |

**Quyết định.** Chọn **B** kết hợp FAQ: phạm vi dữ liệu xác định **ở server** từ phiên đăng nhập (`AiIntentService`, `AiToolService`, `AiFaqService`); Gemini chỉ soạn câu trả lời; có luồng chuyển sang nhân viên thật.

**Hệ quả.** Dễ → khách chỉ thấy dữ liệu công khai, võ sinh chỉ thấy dữ liệu của mình. Khó → mỗi loại câu hỏi mới cần công cụ mới.

</details>

<details>
<summary><b>ADR-005 — Vận hành an toàn: migration thủ công và khóa mã hóa lưu DB</b> · <i>Trạng thái: Đã áp dụng</i></summary>

**Quyết định.**
- Khi có migration chưa áp dụng, ứng dụng **dừng và báo lỗi**, trừ khi bật `Database:ApplyMigrationsOnStartup=true`. Mục đích: buộc sao lưu CSDL trước khi đổi cấu trúc. Có sẵn `Migrations/CLBVo-idempotent.sql` để áp dụng thủ công.
- `DataProtection` lưu khóa vào CSDL để cookie đăng nhập không mất hiệu lực khi khởi động lại hoặc chạy nhiều instance.
- Ứng dụng từ chối khởi động nếu thiếu `JwtSecret` hoặc cấu hình Cloudinary (ngoài môi trường Development).

**Hệ quả.** Dễ → tránh làm hỏng dữ liệu vì migration tự chạy. Khó → thêm bước thủ công khi triển khai.

</details>

---

## 8. 🧰 Công nghệ sử dụng

| Lớp | Công nghệ | Ghi chú |
|---|---|---|
| Nền tảng | **.NET 10**, ASP.NET Core MVC | ⚠️ Suy ra từ EF Core 10.0.16 trong snapshot migration, xác nhận lại trong `CLBVo.csproj` |
| ORM / CSDL | Entity Framework Core, **SQL Server** | 52 migration |
| Xác thực | ASP.NET Core Identity | Mật khẩu ≥ 10 ký tự, khóa 10 phút sau 5 lần sai, cookie HttpOnly |
| Thời gian thực | SignalR | Hub `/notificationHub` |
| Lưu ảnh | Cloudinary | Bắt buộc cấu hình ngoài môi trường Development |
| Trợ lý AI | Google Gemini API (`generateContent`) | Model đặt qua `AISettings:Model` |
| Giám sát | Sentry, Health Checks | `/health/live`, `/health/ready`, `/health` |
| Bảo vệ | Rate Limiting, AntiForgery, DataProtection (lưu DB), HSTS, Forwarded Headers | |
| Đóng gói | Docker | Cổng đọc từ biến môi trường `PORT` |

---

## 9. 🚀 Cài đặt và chạy

### 9.1 Yêu cầu

- **.NET SDK 10**
- **SQL Server** (LocalDB, Express hoặc container Docker)
- Tài khoản **Cloudinary** (bắt buộc khi chạy ngoài Development)
- Khóa **Gemini API** (tùy chọn, để bật chatbot)

### 9.2 Cấu hình

Không đưa mật khẩu và khóa API vào Git. Dùng **User Secrets** khi phát triển hoặc biến môi trường khi triển khai (dùng `__` thay cho `:`, ví dụ `CloudinarySettings__CloudName`).

| Khóa cấu hình | Bắt buộc | Mô tả |
|---|:---:|---|
| `ConnectionStrings:DefaultConnection` | ✅ | Chuỗi kết nối SQL Server |
| `JwtSecret` | ✅ | Khóa ký mã QR điểm danh; ứng dụng từ chối chạy nếu thiếu hoặc còn là giá trị mẫu |
| `Seed:AdminPassword`, `Seed:StaffPassword`, `Seed:MemberPassword` | ✅ lần đầu | Mật khẩu tài khoản mẫu do `DbSeeder` tạo |
| `CloudinarySettings:CloudName`, `ApiKey`, `ApiSecret` | ✅ (ngoài Development) | Lưu ảnh |
| `AISettings:ApiKey`, `AISettings:Model` | ➖ | Chatbot Gemini |
| `EmailSettings:*` | ➖ | Gửi email xác nhận đăng ký, kết quả thanh toán |
| `Sentry:Dsn` | ➖ | Phải là URL HTTPS hợp lệ |
| `Database:ApplyMigrationsOnStartup` | ➖ | `true` để tự áp migration khi khởi động |
| `PORT` | ➖ | Cổng lắng nghe (Docker/PaaS) |

> Có sẵn `appsettings.example.json` và `appsettings.Staging.example.json` trong repo gốc (⚠️ không nằm trong bản phân tích). Sao chép thành file thật rồi điền giá trị.

### 9.3 Chạy trên máy

```bash
git clone <địa-chỉ-repo>
cd VuHo-main/CLB_Vo_Website_Skeleton

# 1. Khai báo bí mật cho môi trường phát triển
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\\MSSQLLocalDB;Database=CLBVo;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "JwtSecret" "<chuỗi-ngẫu-nhiên-dài>"
dotnet user-secrets set "Seed:AdminPassword" "<mật-khẩu-mạnh>"
dotnet user-secrets set "Seed:StaffPassword" "<mật-khẩu-mạnh>"
dotnet user-secrets set "Seed:MemberPassword" "<mật-khẩu-mạnh>"

# 2. Tạo cơ sở dữ liệu
dotnet ef database update

# 3. Chạy
dotnet run
```

Mật khẩu phải thỏa chính sách: **≥ 10 ký tự, có chữ hoa, chữ thường, số và ký tự đặc biệt**.

### 9.4 Tài khoản mẫu (do `DbSeeder` tạo)

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Admin | `admin@vuhoclb.vn` | Giá trị `Seed:AdminPassword` |
| Staff | `staff@vuhoclb.vn` | Giá trị `Seed:StaffPassword` |
| Member | `member@vuhoclb.vn` | Giá trị `Seed:MemberPassword` |

Ngoài ra `DbSeeder` tạo bốn vai trò, bộ quyền mặc định và các **gói tập mẫu**.

### 9.5 Triển khai production

- Sao lưu CSDL, sau đó áp migration: `dotnet ef database update` hoặc chạy `Migrations/CLBVo-idempotent.sql`.
- Đặt cấu hình qua biến môi trường; không bật `ApplyMigrationsOnStartup` nếu chưa sao lưu.
- Kiểm tra sức khỏe: `GET /health/live`, `GET /health/ready`.
- Ứng dụng đặt `UseForwardedHeaders` ngay đầu pipeline nên chạy được sau reverse proxy.

---

## 10. 🛡️ Bảo mật

| Hạng mục | Biện pháp |
|---|---|
| Mật khẩu | ≥ 10 ký tự, đủ 4 loại ký tự; email duy nhất |
| Chống dò mật khẩu | Khóa 10 phút sau 5 lần sai |
| Phiên và cookie | HttpOnly, SameSite=Lax, `Secure` ngoài Development; session timeout 30 phút |
| CSRF | Cả 140 endpoint `[HttpPost]` đều có `[ValidateAntiForgeryToken]` (136 gắn trên từng action, 4 endpoint của `AIChatController` gắn ở mức class) |
| Injection | EF Core tham số hóa; SQL thô chỉ dùng `FromSqlInterpolated` (tham số hóa) cho khóa dòng |
| Chống spam | CAPTCHA toán học, giới hạn 5 yêu cầu/phút/IP (`RegistrationPolicy`) |
| Phân quyền | Hai lớp (vai trò + quyền chi tiết), kiểm tra ở server |
| Dữ liệu cá nhân | Ghi nhận đồng ý xử lý dữ liệu và miễn trừ trách nhiệm kèm phiên bản chính sách |
| Truy vết | Audit Log, xóa mềm và thùng rác |
| Cấu hình | Từ chối khởi động nếu thiếu `JwtSecret`, Cloudinary (ngoài Development) hoặc Sentry DSN sai định dạng |
| Mã QR | Token ký bằng khóa bí mật, đổi được bất kỳ lúc nào làm mã cũ vô hiệu |
| Vận hành | Middleware xử lý lỗi toàn cục, ghi log request, kiểm tra trạng thái tài khoản mỗi request |

---

## 11. 🔍 Đánh giá chất lượng mã nguồn

> Rà soát nhanh theo các tiêu chí bảo mật, hiệu năng, đúng đắn và khả năng bảo trì trên phần mã C# đã đọc. **Đây không phải kiểm toán bảo mật đầy đủ.**

### Tóm tắt

Mã nguồn có **ý thức rõ về an toàn** (tham số hóa SQL, AntiForgery, khóa dòng khi xử lý đồng thời, kiểm tra cấu hình khi khởi động). Điểm cần cải thiện chủ yếu nằm ở **kích thước controller** và **một vài quyết định thiết kế** đã nêu ở ADR. Trong phạm vi đã đọc, **chưa thấy lỗ hổng mức nghiêm trọng**.

### Điểm tốt

- Dùng `FromSqlInterpolated` (tham số hóa) cho truy vấn khóa dòng, không nối chuỗi SQL.
- `[ValidateAntiForgeryToken]` phủ hầu hết endpoint ghi, kể cả API chat ở mức class.
- Xử lý đồng thời có chủ đích: transaction và khóa dòng cho điểm danh, đặt lớp, kích hoạt gói.
- Fail-fast khi thiếu bí mật hoặc cấu hình, tránh chạy "nửa vời" với cấu hình mẫu.
- Có health check, middleware xử lý lỗi toàn cục, giám sát Sentry.
- Giá và tên gói được lưu tại thời điểm mua nên đổi giá sau này không ảnh hưởng gói cũ.

### Đề xuất cải thiện

| # | Vị trí | Đề xuất | Nhóm |
|---|---|---|---|
| 1 | `AdminClassesController` (1.021 dòng), `MemberPortalController` (738), `QrController` (495) | Tách logic nghiệp vụ sang service để controller mỏng, dễ kiểm thử | Bảo trì |
| 2 | `QrController` (đọc `JwtSecret` lặp 4 lần) | Gom vào một helper; cân nhắc đổi tên khóa thành `QrSigningKey` vì không dùng cho JWT | Bảo trì |
| 3 | Luồng tạo tài khoản võ sinh | Hiện mật khẩu ngẫu nhiên cho Admin chuyển lại. Nên gửi liên kết đặt mật khẩu qua email | Bảo mật |
| 4 | Thanh toán | Xác nhận thủ công nên có độ trễ; cân nhắc webhook ngân hàng khi tăng quy mô (ADR-002) | Vận hành |
| 5 | `AIChatController` | Đang dùng chung `RegistrationPolicy` (5/phút) với form đăng ký; nên tách policy riêng cho chat | Bảo mật, hiệu năng |
| 6 | Cookie đăng nhập | Thời hạn 30 ngày; cân nhắc rút ngắn cho tài khoản Admin, Staff | Bảo mật |
| 7 | Kiểm thử | Thư mục `tests/` có trong repo gốc nhưng không nằm trong bản phân tích. Nên có kiểm thử cho điểm danh đồng thời, kích hoạt gói và hoàn tiền | Kiểm thử |

### Kết luận

**Cần thảo luận thêm (Needs Discussion)** ở mức cải tiến, chưa có mục chặn phát hành. Với đồ án môn học, chất lượng ở mức tốt.

---

## 12. 🗺️ Hạn chế và hướng phát triển

| Hạn chế hiện tại | Hướng phát triển |
|---|---|
| Xác nhận thanh toán còn thủ công | Tích hợp webhook ngân hàng hoặc cổng thanh toán, đối soát tự động |
| Mật khẩu võ sinh mới tạo do Admin chuyển lại | Gửi liên kết đặt mật khẩu qua email |
| Chưa chắc võ sinh tự xem được nhận xét tiến độ của HLV (⚠️ cần xác nhận) | Màn hình tiến độ cá nhân cho võ sinh |
| Điểm danh phụ thuộc quét mã QR trên màn hình CLB | Giới hạn theo vị trí hoặc thời gian để chống quét từ xa |
| Chưa có ứng dụng di động riêng | PWA hoặc ứng dụng di động cho võ sinh và HLV |
| Báo cáo ở mức cơ bản | Dashboard doanh thu, tỉ lệ gia hạn, tỉ lệ vắng |

---

## 13. 📂 Cấu trúc thư mục

```
CLB_Vo_Website_Skeleton/
├── Controllers/        44 controller (công khai, cổng võ sinh, HLV, Admin*)
├── Services/           31 service (điểm danh, kích hoạt gói, giảm giá, AI, thông báo, nền…)
├── Models/             47 thực thể
├── ViewModels/         36 view model
├── Data/               AppDbContext (46 DbSet)
├── Migrations/         52 migration + CLBVo-idempotent.sql
├── Filters/            RequireRolePermission, RequireCurrentPolicies
├── Middleware/         GlobalException, RequestLogging, AccountSecurity
├── Hubs/               NotificationHub (SignalR)
├── Program.cs          Cấu hình dịch vụ, bảo mật, pipeline
│
├── Views/              ⚠️ giao diện Razor (không có trong bản phân tích)
├── wwwroot/            ⚠️ tài nguyên tĩnh
├── Helpers/ · TagHelpers/ · ViewComponents/   ⚠️
├── tests/ · ops/       ⚠️
├── CLBVo.csproj · Dockerfile · appsettings.example.json · appsettings.Staging.example.json
```

---

## 14. 👥 Thành viên nhóm

Mỗi thành viên phụ trách một mắt xích của cùng một bài toán (vòng đời võ sinh):

| Thành viên | MSSV | Luồng phụ trách |
|---|---|---|
| _(Điền tên)_ | _(MSSV)_ | Đăng ký tập thử → duyệt thành võ sinh, bảo mật và phân quyền |
| _(Điền tên)_ | _(MSSV)_ | Mua gói tập, VietQR, hoàn tiền, báo cáo tài chính |
| _(Điền tên)_ | _(MSSV)_ | Điểm danh QR, trừ buổi, cổng HLV |
| _(Điền tên)_ | _(MSSV)_ | Cổng võ sinh: đặt lớp, bảo lưu, chuyển nhượng, cửa hàng |
| _(Điền tên)_ | _(MSSV)_ | Trợ lý AI và chat nhân viên |

**Giảng viên hướng dẫn:** _(Điền tên)_ · **Môn học:** NET108

---

<div align="center">

Made with ☕ cho môn **NET108** · Nếu thấy hữu ích, hãy ⭐ repo này

</div>
