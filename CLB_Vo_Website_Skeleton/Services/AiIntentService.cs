using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CLBVo.Services;

/// <summary>
/// Kết quả phân tích ý định (intent) một câu hỏi theo phạm vi quyền.
/// Router chạy tại backend và chỉ quyết định công cụ nào được phép thực thi;
/// Gemini không tự chọn công cụ và không tự truyền UserId.
/// </summary>
public sealed record AiIntentResult(
    string Intent,
    IReadOnlyList<string> Tools,
    string? DenyReason,
    int? MentionedMemberId,
    int? MentionedClassId);

/// <summary>
/// Bộ phân tích ý định dùng chung cho mọi phạm vi AI.
/// - Chuẩn hoá bỏ dấu tiếng Việt (kể cả đ/Đ) + viết tắt phổ biến để bắt
///   câu hỏi không dấu/viết tắt: "bn võ sinh", "hip có bn hlv", "t7 tuần này".
/// - Nhận diện ý định nghiệp vụ và ánh xạ sang danh sách IAiToolService
///   được phép theo AiScope đã xác thực phía server.
/// - Blacklist quyền mạnh: Coach bị cấm tài chính/kho/toàn CLB; Staff bị cấm
///   tổng tài chính+tổng hội viên toàn CLB (giữ ngữ nghĩa AdminAiService cũ);
///   Member/Guest bị cấm dữ liệu người khác và dữ liệu nội bộ.
/// Lịch sử follow-up ("còn lớp kia thì sao") được xử lý bằng cách truyền
/// previousQuestion (lượt user trước trong DB) vào Classify.
/// </summary>
public static class AiIntentService
{
    // Tên intent ổn định (cũng là giá trị ghi vào AiAuditLogs.Intent).
    public const string IntentClubOverview = "club-overview";
    public const string IntentClubMemberCount = "club-member-count";
    public const string IntentClubCoachCount = "club-coach-count";
    public const string IntentClubClassCount = "club-class-count";
    public const string IntentClassMemberCounts = "class-member-counts";
    public const string IntentClassCoachCount = "class-coach-count";
    public const string IntentRevenue = "club-revenue";
    public const string IntentFinancialSummary = "club-financial-summary";
    public const string IntentInventory = "club-inventory";
    public const string IntentBestSellers = "club-best-sellers";
    public const string IntentExpiringSubscriptions = "club-expiring-subscriptions";
    public const string IntentActiveSubscriptions = "club-active-subscriptions";
    public const string IntentAttendanceClub = "club-attendance";
    public const string IntentPendingOps = "club-pending-ops";

    public const string IntentCoachSchedule = "coach-schedule";
    public const string IntentCoachClasses = "coach-classes";
    public const string IntentCoachClassMembers = "coach-class-members";
    public const string IntentCoachClassStatistics = "coach-class-statistics";
    public const string IntentCoachAttendance = "coach-attendance";
    public const string IntentCoachAbsent = "coach-absent";
    public const string IntentCoachMemberAttendance = "coach-member-attendance";
    public const string IntentCoachMemberProgress = "coach-member-progress";
    public const string IntentCoachMemberPackage = "coach-member-package";
    public const string IntentCoachTeachingStatistics = "coach-teaching-statistics";
    public const string IntentCoachOwnProfile = "coach-own-profile";

    public const string IntentMemberPackage = "member-package";
    public const string IntentMemberAttendance = "member-attendance";
    public const string IntentMemberBookings = "member-bookings";
    public const string IntentMemberOther = "member-other-data";

    public const string IntentPublicCatalog = "public-catalog";
    public const string IntentPublicEvents = "public-events";
    public const string IntentStaffOwn = "staff-own";

    public const string IntentGeneral = "general";
    public const string IntentUnknown = "unknown";

    /// <summary>
    /// Chuẩn hoá câu hỏi để so khớp: bỏ dấu (gồm đ/Đ), chữ thường, thu gọn
    /// khoảng trắng/dấu câu, đồng thời mở rộng viết tắt hay gặp.
    /// "BN võ sinh?" -&gt; "bao nhieu vo sinh"; "hip" -&gt; "clb".
    /// </summary>
    public static string NormalizeForIntent(string? text)
    {
        var baseText = AiFaqService.Normalize(text);
        if (baseText.Length == 0) return baseText;

        // Mở rộng viết tắt theo từng token để không phá các cụm dài.
        var tokens = baseText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < tokens.Length; i++)
        {
            tokens[i] = tokens[i] switch
            {
                "bn" => "bao nhieu",
                "hip" => "clb",
                "hlv" => "huan luyen vien",
                "hs" => "hoc sinh",
                "tt" => "thong tin",
                "t7" => "thu 7",
                "t2" => "thu 2",
                "t3" => "thu 3",
                "t4" => "thu 4",
                "t5" => "thu 5",
                "t6" => "thu 6",
                "cn" => "chu nhat",
                "ds" => "danh sach",
                "tk" => "thong ke",
                _ => tokens[i]
            };
        }
        return string.Join(' ', tokens);
    }

    /// <summary>
    /// Phân loại câu hỏi theo phạm vi đã xác thực. previousUserQuestion là
    /// lượt hỏi trước trong hội thoại đã lưu ở DB (chỉ dùng để nối ngữ cảnh
    /// follow-up như "còn lớp kia thì sao"); null/không liên quan thì bỏ qua.
    /// </summary>
    public static AiIntentResult Classify(string question, AiScope scope, string? previousUserQuestion = null)
    {
        var q = NormalizeForIntent(question);
        var memberId = ExtractMentionedMemberId(question);
        var classId = ExtractMentionedClassId(question);

        // Follow-up: câu ngắn nối tiếp không tự chứa ý định rõ thì kế thừa ý định của lượt trước cùng phạm vi.
        if (LooksLikeFollowUp(q) && !string.IsNullOrWhiteSpace(previousUserQuestion))
        {
            var prev = ClassifyCore(NormalizeForIntent(previousUserQuestion), scope);
            if (prev.Intent != IntentUnknown && prev.Intent != IntentGeneral)
            {
                return new AiIntentResult(
                    prev.Intent,
                    prev.Tools,
                    prev.DenyReason,
                    memberId ?? prev.MentionedMemberId,
                    classId ?? prev.MentionedClassId);
            }
        }

        return ClassifyCore(q, scope, memberId, classId);
    }

    private static bool LooksLikeFollowUp(string normalized)
    {
        if (normalized.Length > 60) return false;
        return ContainsAny(normalized,
            "con lop kia", "lop kia thi sao", "con lop do", "lop do thi sao",
            "vay huan luyen vien do", "huan luyen vien do la ai", "con nguoi do", "nguoi do thi sao",
            "con nguoi kia", "ca hai lop", "the con", "con ban nua");
    }

    private static AiIntentResult ClassifyCore(string q, AiScope scope, int? memberId = null, int? classId = null)
    {
        memberId ??= ExtractMentionedMemberId(q);
        classId ??= ExtractMentionedClassId(q);

        var isCoachDeniedTopic = ContainsAny(q,
            "doanh thu", "tai chinh", "loi nhuan", "tong thu", "tien thu", "chi phi toan",
            "ton kho", "hang hoa ton", "nhap hang", "kho hang",
            "tong so vo sinh toan", "tong so hoi vien toan", "bao nhieu hoi vien toan clb");
        var isAdminOnlyTopic = ContainsAny(q,
            "doanh thu", "tai chinh", "loi nhuan", "tong thu toan", "bao nhieu hoi vien",
            "tong so hoi vien", "thong ke hoi vien", "bao nhieu vo sinh toan");

        return scope switch
        {
            AiScope.Admin => ClassifyAdmin(q, memberId, classId),
            AiScope.Coach => isCoachDeniedTopic
                ? Denied(IntentGeneral, "HLV không được truy cập dữ liệu tài chính, kho hàng hoặc thống kê toàn CLB; chỉ xem được dữ liệu thuộc các lớp mình phụ trách.")
                : ClassifyCoach(q, memberId, classId),
            AiScope.Staff => isAdminOnlyTopic && ContainsAny(q, "doanh thu", "loi nhuan", "tong thu toan", "tong so hoi vien", "bao nhieu hoi vien")
                ? Denied(IntentGeneral, "Tài khoản Staff không xem được thống kê tài chính hoặc tổng hội viên toàn CLB. Bạn xem được dữ liệu do chính bạn xử lý; nếu cần số liệu toàn CLB, vui lòng nhờ Admin.")
                : ClassifyStaff(q, memberId, classId),
            AiScope.Member => ClassifyMember(q, memberId, classId),
            _ => ClassifyPublic(q, memberId, classId),
        };
    }

    // =====================================================
    // ADMIN
    // =====================================================
    private static AiIntentResult ClassifyAdmin(string q, int? memberId, int? classId)
    {
        // Hỏi số HLV CỦA MỘT LỚP phải xét trước hỏi tổng số HLV toàn CLB,
        // nếu không cụm "bao nhieu hlv" sẽ nuốt mất ngữ cảnh lớp.
        if (ContainsClassCoachCountAsk(q))
            return new AiIntentResult(IntentClassCoachCount, new[] { nameof(IAiToolService.GetClassCoachCountAsync) }, null, memberId, classId);

        if (ContainsAny(q, "bao nhieu huan luyen vien", "so luong huan luyen vien", "huan luyen vien toan clb", "may huan luyen vien", "so huan luyen vien"))
            return new AiIntentResult(IntentClubCoachCount, new[] { nameof(IAiToolService.GetClubCoachCountAsync) }, null, memberId, classId);

        if (ContainsAny(q, "vo sinh tung lop", "hoc vien tung lop", "si so tung lop", "moi lop co bao nhieu", "lop nao nhieu vo sinh", "theo tung lop", "tat ca cac lop co bao nhieu"))
            return new AiIntentResult(IntentClassMemberCounts, new[] { nameof(IAiToolService.GetClassMemberCountsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "bao nhieu vo sinh", "tong so vo sinh", "so luong vo sinh", "bao nhieu hoi vien", "tong so hoi vien", "so hoi vien"))
            return new AiIntentResult(IntentClubMemberCount, new[] { nameof(IAiToolService.GetClubMemberCountAsync) }, null, memberId, classId);

        if (ContainsAny(q, "bao nhieu lop", "tong so lop", "so lop dang hoc", "so lop hien tai"))
            return new AiIntentResult(IntentClubClassCount, new[] { nameof(IAiToolService.GetClubClassCountAsync) }, null, memberId, classId);

        if (ContainsAny(q, "doanh thu thang nay", "doanh thu hom nay", "doanh thu tu dau nam", "doanh thu thang", "doanh thu hom", "doanh thu nam", "tong thu"))
            return new AiIntentResult(IntentRevenue, new[] { nameof(IAiToolService.GetRevenueStatisticsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "thu chi", "bao cao tai chinh", "loi nhuan", "chi phi thang nay", "tai chinh thang"))
            return new AiIntentResult(IntentFinancialSummary, new[] { nameof(IAiToolService.GetFinancialSummaryAsync) }, null, memberId, classId);

        if (ContainsAny(q, "ton kho", "hang sap het", "het hang", "nhap hang", "kho hang"))
            return new AiIntentResult(IntentInventory, new[] { nameof(IAiToolService.GetInventoryStatisticsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "ban chay", "ban nhieu nhat", "san pham ban"))
            return new AiIntentResult(IntentBestSellers, new[] { nameof(IAiToolService.GetBestSellersAsync) }, null, memberId, classId);

        if (ContainsAny(q, "sap het han", "het han trong", "goi sap het"))
            return new AiIntentResult(IntentExpiringSubscriptions, new[] { nameof(IAiToolService.GetExpiringSubscriptionsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "con han bao nhieu", "dang hoat dong bao nhieu goi", "goi dang hoat dong"))
            return new AiIntentResult(IntentActiveSubscriptions, new[] { nameof(IAiToolService.GetActiveSubscriptionsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "diem danh thang nay", "luot diem danh", "thong ke diem danh toan"))
            return new AiIntentResult(IntentAttendanceClub, new[] { nameof(IAiToolService.GetAttendanceStatisticsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "cho duyet", "cho xu ly", "dang ky moi", "don hang cho"))
            return new AiIntentResult(IntentPendingOps, new[] { nameof(IAiToolService.GetPendingRegistrationsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "tong hop", "bao cao tong", "tinh hinh clb", "hoat dong clb thang nay", "tong quan"))
            return new AiIntentResult(IntentClubOverview, new[] { nameof(IAiToolService.GetClubOverviewAsync) }, null, memberId, classId);

        return new AiIntentResult(IntentGeneral, Array.Empty<string>(), null, memberId, classId);
    }

    private static bool ContainsClassCoachCountAsk(string q) =>
        ContainsAny(q, "lop kickboxing co bao nhieu huan luyen vien", "lop boxing co bao nhieu huan luyen vien",
            "lop nay co bao nhieu huan luyen vien", "lop do co bao nhieu huan luyen vien", "co bao nhieu huan luyen vien phan cong",
            "huan luyen vien cua lop", "lop co may huan luyen vien", "huan luyen vien phan cong vao lop",
            "huan luyen vien phan cong cho lop", "huan luyen vien cua lop nay", "huan luyen vien phu trach lop",
            "lop co bao nhieu huan luyen vien", "lop nao co bao nhieu huan luyen vien");

    // =====================================================
    // COACH
    // =====================================================
    private static AiIntentResult ClassifyCoach(string q, int? memberId, int? classId)
    {
        var wantsProgress = ContainsAny(q, "tien do", "nhan xet", "trinh do", "ky nang", "co tien bo khong");
        var wantsAttendance = ContainsAny(q, "diem danh", "chuyen can", "co mat", "attendance");
        var wantsPackage = ContainsAny(q, "goi tap con han khong", "con han khong", "du dieu kien tap", "goi tap cua", "vo sinh con han", "con buoi khong", "goi co con han", "goi tap cua vo sinh")
            && ContainsAny(q, "goi", "han", "buoi");
        var wantsAbsent = ContainsAny(q, "vang", "ai vang", "vang hom qua", "vang hom nay", "chua diem danh", "chua co mat");
        var wantsMembers = ContainsAny(q, "vo sinh lop", "hoc vien lop", "danh sach vo sinh", "danh sach hoc vien", "lop toi co nhung ai", "ai trong lop");
        var wantsSchedule = ContainsAny(q, "lich day", "lich trinh", "hom nay toi day", "hom nay co lop", "hom nay co lich day", "buoi day hom nay", "tuan nay toi day", "lich cua toi", "toi day lop nao");
        var wantsClasses = ContainsAny(q, "lop cua toi", "phu trach bao nhieu lop", "may lop", "bao nhieu lop toi phu trach", "danh sach lop toi", "cac lop toi day");
        var wantsClassStats = ContainsAny(q, "thong ke lop", "lop toi co bao nhieu vo sinh", "bao nhieu vo sinh lop toi", "si so lop toi");
        var wantsTeaching = ContainsAny(q, "thong ke day", "hoat dong day", "da day bao nhieu", "gan nhat day", "lan gan nhat day");
        var wantsOwnProfile = ContainsAny(q, "ho so cua toi", "thong tin cua toi", "toi la huan luyen vien nao", "chuyen mon cua toi", "trinh do cua toi");

        if (wantsOwnProfile && !wantsProgress)
            return new AiIntentResult(IntentCoachOwnProfile, new[] { nameof(IAiToolService.GetCoachOwnProfileAsync) }, null, memberId, classId);

        if (wantsMembers && (wantsPackage || memberId != null || ContainsAny(q, "goi cua", "con han cua")))
            return new AiIntentResult(IntentCoachMemberPackage, new[] { nameof(IAiToolService.GetMemberPackageStatusForCoachAsync) }, null, memberId, classId);

        if (wantsPackage && (memberId != null || ContainsAny(q, "vo sinh", "hoc vien")))
            return new AiIntentResult(IntentCoachMemberPackage, new[] { nameof(IAiToolService.GetMemberPackageStatusForCoachAsync) }, null, memberId, classId);

        if (wantsProgress)
            return new AiIntentResult(IntentCoachMemberProgress, new[] { nameof(IAiToolService.GetMemberProgressAsync), nameof(IAiToolService.GetClassMembersAsync) }, null, memberId, classId);

        if (wantsAbsent)
            return new AiIntentResult(IntentCoachAbsent, new[] { nameof(IAiToolService.GetAbsentMembersAsync) }, null, memberId, classId);

        if (wantsAttendance && memberId != null)
            return new AiIntentResult(IntentCoachMemberAttendance, new[] { nameof(IAiToolService.GetMemberAttendanceAsync) }, null, memberId, classId);

        if (wantsAttendance)
            return new AiIntentResult(IntentCoachAttendance, new[] { nameof(IAiToolService.GetMyAttendanceStatisticsAsync) }, null, memberId, classId);

        if (wantsMembers)
            return new AiIntentResult(IntentCoachClassMembers, new[] { nameof(IAiToolService.GetClassMembersAsync) }, null, memberId, classId);

        if (wantsClassStats)
            return new AiIntentResult(IntentCoachClassStatistics, new[] { nameof(IAiToolService.GetMyClassStatisticsAsync) }, null, memberId, classId);

        if (wantsSchedule)
            return new AiIntentResult(IntentCoachSchedule, new[] { nameof(IAiToolService.GetMyScheduleAsync) }, null, memberId, classId);

        if (wantsTeaching)
            return new AiIntentResult(IntentCoachTeachingStatistics, new[] { nameof(IAiToolService.GetMyTeachingStatisticsAsync) }, null, memberId, classId);

        if (wantsClasses)
            return new AiIntentResult(IntentCoachClasses, new[] { nameof(IAiToolService.GetMyClassesAsync) }, null, memberId, classId);

        return new AiIntentResult(IntentGeneral, Array.Empty<string>(), null, memberId, classId);
    }

    // =====================================================
    // STAFF
    // =====================================================
    private static AiIntentResult ClassifyStaff(string q, int? memberId, int? classId)
    {
        var ownAsk = ContainsAny(q, "cua toi", "do toi", "toi tao", "toi xu ly", "don cua toi", "chi cua toi", "thu cua toi", "de xuat chi", "cong viec cua toi");
        if (ownAsk)
            return new AiIntentResult(IntentStaffOwn, new[] { nameof(IAiToolService.GetStaffOwnSummaryAsync) }, null, memberId, classId);

        if (ContainsAny(q, "ton kho", "kho", "het hang", "nhap hang", "san pham"))
            return new AiIntentResult(IntentInventory, new[] { nameof(IAiToolService.GetInventoryStatisticsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "cho duyet", "cho xu ly", "dang ky moi", "yeu cau cho"))
            return new AiIntentResult(IntentPendingOps, new[] { nameof(IAiToolService.GetPendingRegistrationsAsync) }, null, memberId, classId);

        if (ContainsAny(q, "goi tap", "hoc phi", "lich tap", "khung gio", "su kien"))
            return new AiIntentResult(IntentPublicCatalog, new[] { nameof(IAiToolService.GetPublicCatalogAsync) }, null, memberId, classId);

        return new AiIntentResult(IntentGeneral, Array.Empty<string>(), null, memberId, classId);
    }

    // =====================================================
    // MEMBER / PUBLIC
    // =====================================================
    private static AiIntentResult ClassifyMember(string q, int? memberId, int? classId)
    {
        var asksOther = ContainsAny(q, "nguoi khac", "hoi vien khac", "vo sinh khac", "cua ban khac", "nguoi kia", "ho ten khac");
        if (asksOther)
            return Denied(IntentMemberOther, "Trợ lý chỉ truy xuất được dữ liệu của chính hội viên đang đăng nhập nên không xem được thông tin của hội viên khác.");

        var wantsPackage = ContainsAny(q, "goi", "buoi con", "so buoi", "het han", "gia han", "con lai", "subscription", "package")
            || ContainsAny(q, "con han khong", "goi cua toi");
        var wantsAttendance = ContainsAny(q, "diem danh", "di tap", "buoi tap da", "lich su tap", "attendance", "check in");
        var wantsBookings = ContainsAny(q, "tap thu", "dang ky lop", "don dang ky", "dat lop", "booking", "trial");

        if (wantsPackage)
            return new AiIntentResult(IntentMemberPackage, new[] { nameof(IAiToolService.GetMySubscriptionAsync) }, null, memberId, classId);
        if (wantsAttendance)
            return new AiIntentResult(IntentMemberAttendance, new[] { nameof(IAiToolService.GetMyAttendanceAsync) }, null, memberId, classId);
        if (wantsBookings)
            return new AiIntentResult(IntentMemberBookings, new[] { nameof(IAiToolService.GetMyBookingsAsync) }, null, memberId, classId);
        if (ContainsAny(q, "su kien", "event"))
            return new AiIntentResult(IntentPublicEvents, new[] { nameof(IAiToolService.GetUpcomingEventsAsync) }, null, memberId, classId);

        return new AiIntentResult(IntentPublicCatalog, new[] { nameof(IAiToolService.GetPublicCatalogAsync) }, null, memberId, classId);
    }

    private static AiIntentResult ClassifyPublic(string q, int? memberId, int? classId)
    {
        if (ContainsAny(q, "hoi vien khac", "nguoi khac", "thong tin ca nhan", "diem danh cua", "goi tap cua")
            && !ContainsAny(q, "hoc phi", "gia goi"))
        {
            // Khách chưa đăng nhập không có dữ liệu cá nhân nào để truy xuất.
            return Denied(IntentMemberOther, "Bạn chưa đăng nhập nên trợ lý chỉ tư vấn thông tin công khai của CLB, không tra cứu được gói tập/điểm danh cá nhân.");
        }
        if (ContainsAny(q, "su kien", "event"))
            return new AiIntentResult(IntentPublicEvents, new[] { nameof(IAiToolService.GetUpcomingEventsAsync) }, null, memberId, classId);
        return new AiIntentResult(IntentPublicCatalog, new[] { nameof(IAiToolService.GetPublicCatalogAsync) }, null, memberId, classId);
    }

    private static AiIntentResult Denied(string intent, string reason) =>
        new(intent, Array.Empty<string>(), reason, null, null);

    /// <summary>Chỉ nhận "#123" hoặc "võ sinh 123" tường minh (không đoán theo tên ở tầng router).</summary>
    public static int? ExtractMentionedMemberId(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = Regex.Match(text, @"#\s*(\d{1,9})\b");
        if (match.Success && int.TryParse(match.Groups[1].Value, out var id1)) return id1;
        match = Regex.Match(text, @"(?:học viên|vo sinh|võ sinh|member)\s*#?\s*(\d{1,9})\b", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var id2)) return id2;
        return null;
    }

    /// <summary>Chỉ nhận "#Lớp..." dạng số lớp tường minh: "lớp 12", "#12" khi ngữ cảnh lớp.</summary>
    public static int? ExtractMentionedClassId(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var normalized = NormalizeForIntent(text);
        var match = Regex.Match(normalized, @"lop\s+#?\s*(\d{1,9})\b");
        if (match.Success && int.TryParse(match.Groups[1].Value, out var id)) return id;
        return null;
    }

    public static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var needle in needles)
            if (haystack.Contains(needle, StringComparison.Ordinal)) return true;
        return false;
    }
}
