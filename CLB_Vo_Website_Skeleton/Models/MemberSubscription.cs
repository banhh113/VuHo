using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CLBVo.Helpers;

namespace CLBVo.Models;

public enum SubscriptionStatus
{
    Active = 0,     // Đang hoạt động
    Expired = 1,    // Hết hạn
    Paused = 2,     // Tạm ngưng (bảo lưu)
    Cancelled = 3   // Đã hủy
}

public class MemberSubscription
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public int PackageId { get; set; }
    public TrainingPackage? Package { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    
    public int TotalSessions { get; set; } // Tổng số buổi (VD: 12)
    public int RemainingSessions { get; set; } // Số buổi còn lại

    [Column(TypeName = "decimal(18,0)")]
    public decimal PriceAtPurchase { get; set; } // Lưu giá tại thời điểm mua

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}