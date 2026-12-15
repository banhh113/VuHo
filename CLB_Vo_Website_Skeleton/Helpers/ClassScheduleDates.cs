using CLBVo.Models;

namespace CLBVo.Helpers;

/// <summary>
/// Mô hình lịch theo NGÀY (thay cho "lặp theo thứ"):
/// - Mẫu ngày hằng tháng (ClassSchedule.MonthDayPattern, vd "3,7,10,19") lặp mỗi tháng.
/// - Ngoại lệ theo tháng (ClassScheduleMonthOverride): tháng đó KHÔNG dùng mẫu
///   mà dùng đúng tập ngày đã lưu; tháng không có ngoại lệ thì theo mẫu hằng tháng.
/// <see cref="ClassSchedule.DayOfWeek"/> chỉ còn là dữ liệu hiển thị tương thích
/// (ngày học đầu tiên của mẫu), không quyết định ngày học nữa.
/// Thứ luôn suy ra từ ngày cụ thể qua <see cref="DateTime.DayOfWeek"/>.
/// </summary>
public static class ClassScheduleDates
{
    /// <summary>Định dạng/đọc chuỗi mẫu ngày "3,7,10,19" (1..31, tăng dần, không trùng).</summary>
    public static string FormatPattern(IEnumerable<int> days)
        => string.Join(",", days.Where(d => d is >= 1 and <= 31).Distinct().OrderBy(d => d));

    public static List<int> ParsePattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return new List<int>();
        return pattern.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var d) ? d : 0)
            .Where(d => d is >= 1 and <= 31)
            .Distinct().OrderBy(d => d).ToList();
    }

    /// <summary>Ngày bắt đầu áp dụng mẫu: tháng của StartDate (nếu có), ngược lại tháng hiện tại của mốc tra cứu.</summary>
    public static DateTime PatternStartMonth(ClassSchedule cls, DateTime reference)
        => cls.StartDate.HasValue
            ? new DateTime(cls.StartDate.Value.Year, cls.StartDate.Value.Month, 1)
            : new DateTime(reference.Year, reference.Month, 1);

    /// <summary>Ngày học thật của lớp trong một tháng (năm/tháng cho trước), đã gồm ngoại lệ nếu có.</summary>
    public static List<DateTime> SessionDatesInMonth(
        ClassSchedule cls, int year, int month,
        IReadOnlyList<ClassScheduleMonthOverride>? overrides = null)
    {
        var monthStart = new DateTime(year, month, 1);
        var daysInMonth = DateTime.DaysInMonth(year, month);

        // Cả mẫu lẫn ngoại lệ chỉ áp dụng từ tháng bắt đầu (StartDate) trở đi:
        // ngoại lệ ở tháng trước ngày bắt đầu không tạo buổi học.
        if (monthStart < PatternStartMonth(cls, monthStart)) return new List<DateTime>();

        var monthOverride = overrides?.FirstOrDefault(o => o.MonthStart == monthStart);
        var dayNumbers = monthOverride != null
            ? ParsePattern(monthOverride.DayPattern)
            : ParsePattern(cls.MonthDayPattern);

        return dayNumbers
            .Where(d => d <= daysInMonth)
            .Select(d => new DateTime(year, month, d))
            .ToList();
    }

    /// <summary>Ngày học thật trong khoảng [from, to] (bao gồm hai đầu).</summary>
    public static List<DateTime> SessionDatesBetween(
        ClassSchedule cls, DateTime from, DateTime to,
        IReadOnlyList<ClassScheduleMonthOverride>? overrides = null)
    {
        var result = new List<DateTime>();
        var cursor = new DateTime(from.Year, from.Month, 1);
        var last = new DateTime(to.Year, to.Month, 1);
        while (cursor <= last)
        {
            result.AddRange(SessionDatesInMonth(cls, cursor.Year, cursor.Month, overrides)
                .Where(d => d >= from.Date && d <= to.Date));
            cursor = cursor.AddMonths(1);
        }
        return result;
    }

    /// <summary>Lớp có buổi học vào đúng ngày này không (theo mẫu + ngoại lệ tháng đó)?</summary>
    public static bool HasSessionOn(
        ClassSchedule cls, DateTime date,
        IReadOnlyList<ClassScheduleMonthOverride>? overrides = null)
        => SessionDatesInMonth(cls, date.Year, date.Month, overrides).Contains(date.Date);

    /// <summary>Ngày học kế tiếp kể từ mốc (bao gồm mốc), tối đa 370 ngày tới.</summary>
    public static DateTime? NextSessionDate(
        ClassSchedule cls, DateTime from,
        IReadOnlyList<ClassScheduleMonthOverride>? overrides = null)
        => SessionDatesBetween(cls, from.Date, from.Date.AddDays(370), overrides).FirstOrDefault();

    /// <summary>Nhãn thứ tiếng Việt suy ra từ ngày cụ thể.</summary>
    public static string WeekdayLabel(DateTime date) => date.DayOfWeek switch
    {
        DayOfWeek.Monday => "Thứ 2",
        DayOfWeek.Tuesday => "Thứ 3",
        DayOfWeek.Wednesday => "Thứ 4",
        DayOfWeek.Thursday => "Thứ 5",
        DayOfWeek.Friday => "Thứ 6",
        DayOfWeek.Saturday => "Thứ 7",
        _ => "Chủ nhật"
    };

    /// <summary>Mô tả ngắn lịch của lớp, vd: "Ngày 3, 7, 10, 19 hằng tháng · 18:00–19:30".</summary>
    public static string Describe(ClassSchedule cls)
    {
        var days = ParsePattern(cls.MonthDayPattern);
        var times = $"{cls.StartTime:hh\\:mm}–{cls.EndTime:hh\\:mm}";
        return days.Count == 0
            ? $"{WeekdayLabel(cls.StartDate?.Date ?? new DateTime(2024, 1, 1).AddDays((int)cls.DayOfWeek))} · {times}"
            : $"Ngày {string.Join(", ", days)} hằng tháng · {times}";
    }

    /// <summary>
    /// Đồng bộ thứ hiển thị (DayOfWeek) = thứ của ngày học mẫu đầu tiên (so với tháng
    /// bắt đầu áp dụng). Ngày 31 có thể không tồn tại ở tháng bắt đầu — khi đó dùng
    /// ngày 1 của tháng kế tiếp làm mốc thứ.
    /// </summary>
    public static void SyncDisplayWeekday(ClassSchedule cls)
    {
        var days = ParsePattern(cls.MonthDayPattern);
        if (days.Count == 0) return;
        var anchor = cls.StartDate?.Date ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var monthStart = new DateTime(anchor.Year, anchor.Month, 1);
        var first = days[0];
        cls.DayOfWeek = first <= DateTime.DaysInMonth(monthStart.Year, monthStart.Month)
            ? new DateTime(monthStart.Year, monthStart.Month, first).DayOfWeek
            : monthStart.AddMonths(1).AddDays(first - DateTime.DaysInMonth(monthStart.Year, monthStart.Month) - 1).DayOfWeek;
    }
}
