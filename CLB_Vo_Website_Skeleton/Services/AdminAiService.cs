
using System.Globalization;
using System.Text;
using CLBVo.Data;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// AI Assistant dành cho Admin và Staff.
/// Admin được xem báo cáo tổng hợp.
/// Staff chỉ được xem dữ liệu do chính mình tạo.
/// </summary>
public sealed class AdminAiService
{
    private readonly AppDbContext _db;
    private readonly AiChatService _aiChat;

    public AdminAiService(
        AiChatService aiChat,
        AppDbContext db)
    {
        _db = db;
        _aiChat = aiChat;
    }

    // =====================================================
    // 1. AI DÀNH CHO ADMIN
    // =====================================================

    public async Task<string> AskAsync(
        string question,
        IReadOnlyList<ChatHistoryMessage> history,
        CancellationToken cancellationToken)
    {
        var now = CLBVo.Helpers.TimeHelper.NowVN();

        var monthStart = new DateTime(
            now.Year, now.Month, 1);

        var nextMonthStart = monthStart.AddMonths(1);

        var yearStart = new DateTime(
            now.Year, 1, 1);

        var tomorrow = now.Date.AddDays(1);

        var todayIncome = await GetIncomeAsync(
            now.Date,
            tomorrow,
            cancellationToken);

        var yearIncome = await GetIncomeAsync(
            yearStart,
            yearStart.AddYears(1),
            cancellationToken);

        var paidOrders = _db.Orders
            .AsNoTracking()
            .Where(order =>
                (order.Status == OrderStatus.Paid
                 || order.Status == OrderStatus.Completed)
                && order.PaidAt >= monthStart
                && order.PaidAt < nextMonthStart);

        var orderIncome = await paidOrders
            .SumAsync(
                order => (decimal?)order.TotalAmount,
                cancellationToken) ?? 0m;

        var packageIncome = await _db.PackagePayments
            .AsNoTracking()
            .Where(payment =>
                payment.Status == PackagePaymentStatus.Confirmed
                && payment.LinkedOrderId == null
                && (payment.ReviewedAt ?? payment.CreatedAt) >= monthStart
                && (payment.ReviewedAt ?? payment.CreatedAt) < nextMonthStart)
            .SumAsync(
                payment => (decimal?)payment.Amount,
                cancellationToken) ?? 0m;

        var pendingOrders = await _db.Orders
            .AsNoTracking()
            .CountAsync(
                order => order.Status == OrderStatus.Pending,
                cancellationToken);

        var totalMembers = await _db.Members
            .AsNoTracking()
            .CountAsync(
                member => member.Category != "HLV"
                    && member.Category != "Trợ giảng",
                cancellationToken);

        var activeMembers = await _db.MemberSubscriptions
            .AsNoTracking()
            .Where(subscription =>
                subscription.Status == SubscriptionStatus.Active
                && subscription.EndDate >= now.Date)
            .Select(subscription => subscription.MemberId)
            .Distinct()
            .CountAsync(cancellationToken);

        var pausedSubscriptions = await _db.MemberSubscriptions
            .AsNoTracking()
            .CountAsync(
                subscription =>
                    subscription.Status == SubscriptionStatus.Paused,
                cancellationToken);

        var newMembers = await _db.Members
            .AsNoTracking()
            .CountAsync(
                member =>
                    member.JoinDate >= monthStart
                    && member.JoinDate < nextMonthStart
                    && member.Category != "HLV"
                    && member.Category != "Trợ giảng",
                cancellationToken);

        var attendanceThisMonth = await _db.AttendanceRecords
            .AsNoTracking()
            .CountAsync(
                attendance =>
                    attendance.CheckInTime >= monthStart
                    && attendance.CheckInTime < nextMonthStart,
                cancellationToken);

        var bestSellingProducts = await _db.OrderItems
            .AsNoTracking()
            .Join(
                _db.Orders.AsNoTracking(),
                item => item.OrderId,
                order => order.Id,
                (item, order) => new
                {
                    item.ProductName,
                    item.Quantity,
                    order.Status,
                    order.PaidAt
                })
            .Where(item =>
                (item.Status == OrderStatus.Paid
                 || item.Status == OrderStatus.Completed)
                && item.PaidAt >= monthStart
                && item.PaidAt < nextMonthStart)
            .GroupBy(item => item.ProductName)
            .Select(group => new
            {
                Name = group.Key,
                Quantity = group.Sum(item => item.Quantity)
            })
            .OrderByDescending(item => item.Quantity)
            .Take(5)
            .ToListAsync(cancellationToken);

        var totalStock = await _db.Products
            .AsNoTracking()
            .Where(product =>
                product.IsActive && !product.IsDeleted)
            .SumAsync(
                product => (long?)product.Stock,
                cancellationToken) ?? 0L;

        var lowStockRows = await _db.Products
            .AsNoTracking()
            .Where(product =>
                product.IsActive
                && !product.IsDeleted
                && product.Stock <= product.MinimumStock)
            .OrderBy(product => product.Stock)
            .ThenBy(product => product.Name)
            .Select(product => new
            {
                product.Name,
                product.Stock,
                product.UnitName,
                product.MinimumStock
            })
            .Take(20)
            .ToListAsync(cancellationToken);

        var lowStock = lowStockRows
            .Select(item => (
                Name: item.Name,
                Stock: item.Stock))
            .ToArray();

        var pendingExpenses = await _db.FinancialEntries
            .AsNoTracking()
            .Where(entry =>
                entry.Type == FinancialEntryType.Expense
                && entry.Status == FinancialEntryStatus.Pending)
            .SumAsync(
                entry => (decimal?)entry.Amount,
                cancellationToken) ?? 0m;

        var approvedExpenseMonth = await _db.FinancialEntries
            .AsNoTracking()
            .Where(entry =>
                entry.Type == FinancialEntryType.Expense
                && entry.Status == FinancialEntryStatus.Approved
                && entry.OccurredAt >= monthStart
                && entry.OccurredAt < nextMonthStart)
            .SumAsync(
                entry => (decimal?)entry.Amount,
                cancellationToken) ?? 0m;

        var expenseCategories = await _db.FinancialEntries
            .AsNoTracking()
            .Where(entry =>
                entry.Type == FinancialEntryType.Expense
                && entry.Status == FinancialEntryStatus.Approved
                && entry.OccurredAt >= monthStart
                && entry.OccurredAt < nextMonthStart)
            .GroupBy(entry => entry.Category)
            .Select(group => new
            {
                Category = group.Key,
                Amount = group.Sum(entry => entry.Amount)
            })
            .OrderByDescending(item => item.Amount)
            .Take(10)
            .ToListAsync(cancellationToken);

        var facts = new StringBuilder()
            .AppendLine(
                $"Tháng hiện tại: {now.ToString("yyyy-MM", CultureInfo.InvariantCulture)}")
            .AppendLine(
                $"Thu bán hàng đã thanh toán: {orderIncome:N0} VND")
            .AppendLine(
                $"Thu gói tập đã xác nhận: {packageIncome:N0} VND")
            .AppendLine(
                $"Tổng thu đã xác nhận: {orderIncome + packageIncome:N0} VND")
            .AppendLine(
                $"Tổng thu hôm nay: {todayIncome:N0} VND")
            .AppendLine(
                $"Tổng thu từ đầu năm: {yearIncome:N0} VND")
            .AppendLine(
                $"Tổng hồ sơ hội viên: {totalMembers}")
            .AppendLine(
                $"Võ sinh mới trong tháng: {newMembers}")
            .AppendLine(
                $"Số võ sinh có gói còn hạn: {activeMembers}")
            .AppendLine(
                $"Số gói đang bảo lưu: {pausedSubscriptions}")
            .AppendLine(
                $"Lượt điểm danh tháng này: {attendanceThisMonth}")
            .AppendLine(
                $"Tổng tồn kho: {totalStock}")
            .AppendLine(
                $"Top sản phẩm bán trong tháng: " +
                (bestSellingProducts.Count == 0
                    ? "Chưa có đơn đã thanh toán."
                    : string.Join("; ",
                        bestSellingProducts.Select(item =>
                            $"{item.Name}: {item.Quantity}"))))
            .AppendLine(
                $"Đơn hàng đang chờ: {pendingOrders}")
            .AppendLine(
                $"Chi phí đã duyệt tháng này: {approvedExpenseMonth:N0} VND")
            .AppendLine(
                $"Chênh lệch thu chi: " +
                $"{orderIncome + packageIncome - approvedExpenseMonth:N0} VND")
            .AppendLine(
                $"Chi phí theo danh mục: " +
                (expenseCategories.Count == 0
                    ? "Chưa có."
                    : string.Join("; ",
                        expenseCategories.Select(item =>
                            $"{item.Category}: {item.Amount:N0} VND"))))
            .AppendLine(
                $"Đề xuất chi đang chờ duyệt: {pendingExpenses:N0} VND")
            .AppendLine("Sản phẩm sắp hết hàng:")
            .AppendLine(
                lowStockRows.Count == 0
                    ? "Không có."
                    : string.Join("; ",
                        lowStockRows.Select(item =>
                            $"{item.Name}: {item.Stock} {item.UnitName} " +
                            $"(ngưỡng {item.MinimumStock})")))
            .ToString();

        const string systemInstruction =
            """
            Bạn là trợ lý AI nội bộ của CLB Võ thuật Vũ Hổ.

            Trả lời bằng tiếng Việt ngắn gọn, dễ hiểu.

            QUY ĐỊNH:
            1. Chỉ sử dụng số liệu được cung cấp.
            2. Không tự bịa số liệu.
            3. Không tạo hoặc chạy SQL.
            4. Không tiết lộ thông tin cá nhân.
            5. Không tự ý sửa hoặc xóa dữ liệu.
            6. Có thể hỗ trợ viết thông báo và quảng cáo.
            7. Không tự bịa ngày, giá, lịch tập hoặc chính sách.
            """;

        var result = await _aiChat.GetAdminReplyAsync(
            systemInstruction,
            $"SỐ LIỆU ĐƯỢC PHÉP DÙNG:\n{facts}\n\nCÂU HỎI:\n{question}",
            history,
            cancellationToken);

        return string.IsNullOrWhiteSpace(result)
            ? BuildLocalReply(
                question,
                orderIncome + packageIncome,
                todayIncome,
                yearIncome,
                totalMembers,
                activeMembers,
                newMembers,
                pendingOrders,
                pendingExpenses,
                approvedExpenseMonth,
                attendanceThisMonth,
                string.Join(", ",
                    bestSellingProducts.Select(item =>
                        $"{item.Name} ({item.Quantity})")),
                lowStock)
            : result.Trim();
    }

    // =====================================================
    // 2. AI DÀNH CHO STAFF
    // =====================================================

    public async Task<string> AskStaffAsync(
        string userId,
        string question,
        IReadOnlyList<ChatHistoryMessage> history,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException(
                "Không xác định được tài khoản Staff.",
                nameof(userId));

        // Quan trọng:
        // Không truy vấn doanh thu, hội viên, đơn hàng,
        // kho hoặc dữ liệu của Staff khác.

        var entries = await _db.FinancialEntries
            .AsNoTracking()
            .Where(entry =>
                entry.CreatedByUserId == userId
                && entry.Type == FinancialEntryType.Expense)
            .OrderByDescending(entry => entry.OccurredAt)
            .Take(500)
            .ToListAsync(cancellationToken);

        var pending = entries
            .Where(entry =>
                entry.Status == FinancialEntryStatus.Pending)
            .Sum(entry => entry.Amount);

        var approved = entries
            .Where(entry =>
                entry.Status == FinancialEntryStatus.Approved)
            .Sum(entry => entry.Amount);

        var rejected = entries
            .Where(entry =>
                entry.Status == FinancialEntryStatus.Rejected)
            .Sum(entry => entry.Amount);

        var facts = new StringBuilder()
            .AppendLine("DỮ LIỆU RIÊNG CỦA STAFF:")
            .AppendLine($"Số đề xuất chi: {entries.Count}")
            .AppendLine($"Đang chờ duyệt: {pending:N0} VND")
            .AppendLine($"Đã được duyệt: {approved:N0} VND")
            .AppendLine($"Bị từ chối: {rejected:N0} VND")
            .AppendLine("Một số đề xuất gần đây:");

        foreach (var entry in entries.Take(10))
        {
            facts.AppendLine(
                $"- {entry.Title}; " +
                $"Danh mục: {entry.Category}; " +
                $"Số tiền: {entry.Amount:N0} VND; " +
                $"Trạng thái: {entry.Status}; " +
                $"Ngày: {entry.OccurredAt:dd/MM/yyyy}");
        }

        const string systemInstruction =
            """
            Bạn là trợ lý AI hỗ trợ nhân viên CLB Võ thuật Vũ Hổ.

            Người đang sử dụng là STAFF, không phải ADMIN.

            QUY ĐỊNH BẮT BUỘC:

            1. Chỉ sử dụng dữ liệu riêng được cung cấp.
            2. Không tiết lộ doanh thu tổng của CLB.
            3. Không tiết lộ thông tin hội viên khác.
            4. Không tiết lộ dữ liệu tài chính của nhân viên khác.
            5. Không tự tạo số liệu.
            6. Không tạo hoặc thực thi SQL.
            7. Không tự ý duyệt khoản chi.
            8. Không tự ý sửa hoặc xóa dữ liệu.
            9. Có thể hỗ trợ soạn thông báo và nội dung quảng cáo.
            10. Nếu người dùng hỏi dữ liệu ngoài quyền,
                hãy giải thích rằng Staff không có quyền xem.
            11. Trả lời bằng tiếng Việt dễ hiểu.
            """;

        var result = await _aiChat.GetAdminReplyAsync(
            systemInstruction,
            $"DỮ LIỆU ĐƯỢC PHÉP SỬ DỤNG:\n{facts}\n\nCÂU HỎI:\n{question}",
            history,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(result))
            return result.Trim();

        // Dự phòng khi Gemini không khả dụng.
        return BuildStaffLocalReply(
            question,
            entries.Count,
            pending,
            approved,
            rejected);
    }

    // =====================================================
    // 3. TRẢ LỜI DỰ PHÒNG CHO STAFF
    // =====================================================

    private static string BuildStaffLocalReply(
        string question,
        int total,
        decimal pending,
        decimal approved,
        decimal rejected)
    {
        var q = question.ToLowerInvariant();

        if (q.Contains("chờ duyệt")
            || q.Contains("đang chờ"))
        {
            return $"Bạn có {total} đề xuất chi đã tạo. " +
                   $"Tổng tiền đang chờ duyệt là {pending:N0} VND.";
        }

        if (q.Contains("đã duyệt"))
        {
            return $"Tổng đề xuất chi của bạn đã được duyệt: " +
                   $"{approved:N0} VND.";
        }

        if (q.Contains("từ chối"))
        {
            return $"Tổng đề xuất chi của bạn bị từ chối: " +
                   $"{rejected:N0} VND.";
        }

        if (q.Contains("tổng")
            || q.Contains("thống kê")
            || q.Contains("báo cáo"))
        {
            return
                $"""
                Thống kê đề xuất chi của bạn:

                - Tổng số đề xuất: {total}
                - Đang chờ duyệt: {pending:N0} VND
                - Đã được duyệt: {approved:N0} VND
                - Bị từ chối: {rejected:N0} VND
                """;
        }

        if (q.Contains("doanh thu")
            || q.Contains("hội viên")
            || q.Contains("tồn kho")
            || q.Contains("đơn hàng"))
        {
            return "Bạn không có quyền xem báo cáo quản trị tổng hợp. " +
                   "Vui lòng liên hệ Admin nếu cần truy cập thông tin này.";
        }

        if (q.Contains("thông báo")
            || q.Contains("quảng cáo")
            || q.Contains("bài đăng"))
        {
            return
                """
                Bản nháp:

                CLB Võ thuật Vũ Hổ trân trọng thông báo đến toàn thể hội viên.
                Mọi thông tin về lịch tập và hoạt động sẽ được cập nhật
                qua các kênh thông báo chính thức của CLB.

                Cảm ơn mọi người đã đồng hành cùng Vũ Hổ!
                """;
        }

        return
            "Trợ lý AI trực tuyến hiện không khả dụng. " +
            "Bạn có thể hỏi về đề xuất chi cá nhân, trạng thái duyệt " +
            "hoặc nhờ hỗ trợ soạn thông báo.";
    }

    // =====================================================
    // 4. LẤY DOANH THU CHO ADMIN
    // =====================================================

    private async Task<decimal> GetIncomeAsync(
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(order =>
                (order.Status == OrderStatus.Paid
                 || order.Status == OrderStatus.Completed)
                && order.PaidAt >= start
                && order.PaidAt < end)
            .SumAsync(
                order => (decimal?)order.TotalAmount,
                cancellationToken) ?? 0m;

        var packages = await _db.PackagePayments
            .AsNoTracking()
            .Where(payment =>
                payment.Status == PackagePaymentStatus.Confirmed
                && payment.LinkedOrderId == null
                && (payment.ReviewedAt ?? payment.CreatedAt) >= start
                && (payment.ReviewedAt ?? payment.CreatedAt) < end)
            .SumAsync(
                payment => (decimal?)payment.Amount,
                cancellationToken) ?? 0m;

        return orders + packages;
    }

    // =====================================================
    // 5. TRẢ LỜI DỰ PHÒNG CHO ADMIN
    // =====================================================

    private static string BuildLocalReply(
        string question,
        decimal revenue,
        decimal todayRevenue,
        decimal yearRevenue,
        int totalMembers,
        int activeMembers,
        int newMembers,
        int pendingOrders,
        decimal pendingExpenses,
        decimal approvedExpenses,
        int attendance,
        string bestSellers,
        IReadOnlyCollection<(string Name, int Stock)> lowStock)
    {
        var q = question.ToLowerInvariant();

        string answer;

        if (q.Contains("kho")
            || q.Contains("hết hàng")
            || q.Contains("sắp hết"))
        {
            answer = lowStock.Count == 0
                ? "Hiện không có sản phẩm nào chạm ngưỡng tồn kho tối thiểu."
                : "Sản phẩm sắp hết: " +
                  string.Join(", ",
                      lowStock.Select(item =>
                          $"{item.Name} ({item.Stock})")) + ".";
        }
        else if (q.Contains("bán chạy")
                 || q.Contains("bán nhiều"))
        {
            answer = string.IsNullOrWhiteSpace(bestSellers)
                ? "Tháng này chưa có đơn đã thanh toán để thống kê."
                : $"Sản phẩm bán nhiều trong tháng: {bestSellers}.";
        }
        else if (q.Contains("hôm nay")
                 || q.Contains("theo ngày"))
        {
            answer = $"Tổng thu hôm nay là {todayRevenue:N0} VND.";
        }
        else if (q.Contains("năm"))
        {
            answer = $"Tổng thu từ đầu năm là {yearRevenue:N0} VND.";
        }
        else if (q.Contains("chi phí")
                 || q.Contains("đề xuất chi"))
        {
            answer =
                $"Chi phí đã duyệt tháng này: {approvedExpenses:N0} VND. " +
                $"Đề xuất chi đang chờ: {pendingExpenses:N0} VND.";
        }
        else if (q.Contains("điểm danh")
                 || q.Contains("hoạt động"))
        {
            answer = $"Tháng này ghi nhận {attendance} lượt điểm danh.";
        }
        else if (q.Contains("đơn")
                 || q.Contains("order"))
        {
            answer = $"Có {pendingOrders} đơn hàng đang chờ xử lý.";
        }
        else if (q.Contains("mới")
                 || q.Contains("tháng này có bao nhiêu hội viên"))
        {
            answer = $"Tháng này có {newMembers} võ sinh mới.";
        }
        else if (q.Contains("võ sinh")
                 || q.Contains("hội viên")
                 || q.Contains("thành viên"))
        {
            answer =
                $"CLB có {totalMembers} hồ sơ hội viên; " +
                $"{activeMembers} người có gói tập còn hạn.";
        }
        else if (q.Contains("thông báo")
                 || q.Contains("quảng cáo")
                 || q.Contains("bài đăng"))
        {
            answer =
                "Bản nháp: CLB Võ thuật Vũ Hổ trân trọng thông báo " +
                "đến các hội viên. Lịch hoạt động cụ thể sẽ được CLB " +
                "cập nhật qua kênh chính thức.";
        }
        else
        {
            answer =
                $"Tổng thu tháng hiện tại là {revenue:N0} VND. " +
                $"Có {activeMembers} võ sinh còn hạn, " +
                $"{pendingOrders} đơn chờ xử lý.";
        }

        return
            "AI trực tuyến hiện không khả dụng; " +
            "đây là câu trả lời dựa trên số liệu nội bộ: " + answer;
    }
}
