using CLBVo.Models;

namespace CLBVo.ViewModels;

public class AdminDashboardViewModel
{
    // Thống kê chung
    public int TotalMembers { get; set; }
    public int ActiveMembers { get; set; }
    public int ExpiringSubscriptionsCount { get; set; } // Sắp hết hạn (trong 7 ngày)
    public int PendingRegistrationsCount { get; set; } // Khách chờ tư vấn
    public int PendingOrdersCount { get; set; } // Đơn hàng chờ xử lý
    public int TotalSessionsThisMonth { get; set; } // Số buổi tập đã diễn ra trong tháng

    // Tài chính
    public decimal TotalRevenue { get; set; } // Tổng doanh thu toàn thời gian
    public decimal RevenueThisMonth { get; set; } // Doanh thu tháng này

    // Dữ liệu gần đây
    public List<Registration> RecentRegistrations { get; set; } = new();
    public List<Order> RecentOrders { get; set; } = new();
    public List<MemberSubscription> ExpiringSubscriptions { get; set; } = new(); // Danh sách sắp hết hạn

    // Biểu đồ doanh thu
    public List<string> ChartMonths { get; set; } = new();
    public List<decimal> ChartRevenues { get; set; } = new();

    // Admin info
    public string AdminName { get; set; } = "Admin";
    public string CurrentDate { get; set; } = "";
}