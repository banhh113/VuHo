using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

/// <summary>
/// Võ sinh thuộc một lớp học cố định (xếp lớp dài hạn).
/// Khác với ClassBooking (đặt chỗ theo từng buổi): Enrollment là quan hệ thành viên của lớp.
/// Một võ sinh chỉ có tối đa 1 enrollment đang hiệu lực tại một thời điểm (index lọc Active).
/// </summary>
public class ClassEnrollment
{
    public int Id { get; set; }

    public int ClassId { get; set; }
    public ClassSchedule? ClassSchedule { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public DateTime EnrolledAt { get; set; } = TimeHelper.NowVN();

    /// <summary>Active / Transferred / Removed — lý do chuyển/gỡ nằm ở ClassEnrollmentHistory.</summary>
    public string Status { get; set; } = "Active";

    /// <summary>Người xếp lớp (IdentityUser.Id hoặc tên hiển thị).</summary>
    public string? EnrolledBy { get; set; }

    public DateTime? EndedAt { get; set; }

    /// <summary>Optimistic concurrency token (AUD-09).</summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
