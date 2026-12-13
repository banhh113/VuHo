using CLBVo.Helpers;

namespace CLBVo.Models;

/// <summary>Lịch sử thay đổi lớp của võ sinh: Enrolled / Transferred / Removed.</summary>
public class ClassEnrollmentHistory
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    /// <summary>Lớp cũ (null nếu lần đầu xếp lớp).</summary>
    public int? FromClassId { get; set; }
    public ClassSchedule? FromClass { get; set; }

    /// <summary>Lớp mới (null nếu gỡ khỏi lớp).</summary>
    public int? ToClassId { get; set; }
    public ClassSchedule? ToClass { get; set; }

    /// <summary>Enrolled / Transferred / Removed</summary>
    public string Action { get; set; } = "Enrolled";

    public string? Note { get; set; }

    /// <summary>Người thực hiện (IdentityUser.Id hoặc tên hiển thị).</summary>
    public string? PerformedBy { get; set; }

    public DateTime CreatedAt { get; set; } = TimeHelper.NowVN();
}
