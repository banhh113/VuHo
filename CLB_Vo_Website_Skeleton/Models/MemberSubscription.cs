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

    // Snapshot tại thời điểm kích hoạt/cấp (đợt 11/đợt 6): đổi TrainingPackage sau này
    // không làm sai lệch lịch sử quyền lợi đã cấp. Dữ liệu cũ trước đợt này giữ NULL.
    [MaxLength(200)]
    public string? PackageNameAtPurchase { get; set; }

    public string? BenefitsAtPurchase { get; set; }

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();

    /// <summary>Id PackagePayment đã sinh ra gói này (AUD-01 idempotent). Null với gói cấp thủ công cũ.</summary>
    public int? SourcePaymentId { get; set; }
    public PackagePayment? SourcePayment { get; set; }

    /// <summary>Optimistic concurrency token — chống sửa đè khi hai nhân viên cùng thao tác (AUD-09).</summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }
}