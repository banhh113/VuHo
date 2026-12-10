using CLBVo.Data;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Kiểm thử FAQ cài đặt được + chuyển hội thoại sang người thật trên SQLite in-memory.
/// Không gọi Gemini/network.
/// </summary>
[TestFixture]
public sealed class AiFaqAndHandoffTests
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private AiFaqService _faq = null!;
    private AiConversationStore _store = null!;

    private static readonly AiUserContext Guest = new(null, null, AiScope.Public, false);
    private static readonly AiUserContext MemberCtx = new("member-user-1", 42, AiScope.Member, true);

    [SetUp]
    public async Task SetUp()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        _db = new AppDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _faq = new AiFaqService(_db);
        _store = new AiConversationStore(_db);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public void Normalize_RemovesVietnameseDiacritics()
    {
        Assert.That(AiFaqService.Normalize("Boxing tập sao?"), Is.EqualTo("boxing tap sao"));
        Assert.That(AiFaqService.Normalize("BOXING LÀ GÌ"), Is.EqualTo("boxing la gi"));
    }

    [Test]
    public async Task Faq_MatchesBoxingQuestion_AndRespectsAudience()
    {
        await _faq.CreateAsync(new AiFaq
        {
            Topic = "Boxing là gì?",
            Keywords = "boxing là gì; boxing la gi",
            Answer = "Boxing là môn võ đấm bốc hiện đại.",
            IsActive = true,
            AppliesToPublic = true,
            AppliesToMember = false
        }, "admin-1");

        Assert.That(await _faq.FindAnswerAsync("Boxing la gi?", isMember: false), Does.Contain("đấm bốc"));
        Assert.That(await _faq.FindAnswerAsync("Boxing la gi?", isMember: true), Is.Null);
        Assert.That(await _faq.FindAnswerAsync("Học phí bao nhiêu?", isMember: false), Is.Null);
    }

    [Test]
    public async Task Seed_CreatesBoxingFaqs_OnlyWhenEmpty()
    {
        await _faq.EnsureSeedAsync();
        var seeded = await _faq.ListAsync();
        Assert.That(seeded.Count, Is.EqualTo(2));
        Assert.That(await _faq.FindAnswerAsync("boxing tap sao?", isMember: false), Does.Contain("khởi động"));

        await _faq.EnsureSeedAsync();
        Assert.That((await _faq.ListAsync()).Count, Is.EqualTo(2));
    }

    [Test]
    public async Task Handoff_GuestRequestsHuman_StaffAssignsAndReplies_OwnerReads()
    {
        var conv = await _store.GetOrCreateAsync(Guest, "guest-key-1234567890", "/lien-he");
        var human = await _store.RequestHumanAsync(conv.Id, Guest, "guest-key-1234567890");
        Assert.That(human, Is.Not.Null);
        Assert.That(human!.Mode, Is.EqualTo(AiConversationStore.ModeHuman));

        var assigned = await _store.AssignToStaffAsync(conv.Id, "staff-1", "Chị Lan (Staff)");
        Assert.That(assigned!.AssignedToName, Is.EqualTo("Chị Lan (Staff)"));

        await _store.AppendSingleAsync(conv.Id, "user", "Em muốn hỏi giờ tập tối nay", null);
        await _store.AppendSingleAsync(conv.Id, "staff", "Tối nay tập 19h00 em nhé.", "Chị Lan (Staff)");

        var inbox = await _store.GetInboxAsync("staff-1", onlyHuman: true);
        Assert.That(inbox.Count, Is.EqualTo(1));
        Assert.That(inbox[0].HasCustomerUnread, Is.True);

        var history = await _store.GetHistoryForStaffAsync(conv.Id);
        Assert.That(history.Any(m => m.Role == "staff" && m.Text.Contains("19h00")), Is.True);
        Assert.That(history.Any(m => m.Role == "system"), Is.True);

        var ownedHistory = await _store.GetHistoryAsync(conv.Id, Guest, "guest-key-1234567890");
        Assert.That(ownedHistory.Any(m => m.Role == "staff"), Is.True);
    }

    [Test]
    public async Task Handoff_StrangerCannotReadOrTakeOver()
    {
        var conv = await _store.GetOrCreateAsync(MemberCtx, null, "/portal");
        var stranger = new AiUserContext("member-user-2", 99, AiScope.Member, true);

        Assert.That(await _store.GetOwnedAsync(conv.Id, stranger, null), Is.Null);
        Assert.That(await _store.RequestHumanAsync(conv.Id, stranger, null), Is.Null);
        Assert.That((await _store.GetHistoryAsync(conv.Id, stranger, null)).Count, Is.EqualTo(0));
    }

    [Test]
    public async Task ReturnToAi_ClearsAssignment()
    {
        var conv = await _store.GetOrCreateAsync(Guest, "guest-key-abcdef", "/");
        await _store.RequestHumanAsync(conv.Id, Guest, "guest-key-abcdef");
        await _store.AssignToStaffAsync(conv.Id, "staff-1", "Anh Tuấn");

        var back = await _store.ReturnToAiAsync(conv.Id);
        Assert.That(back!.Mode, Is.EqualTo(AiConversationStore.ModeAi));
        Assert.That(back.AssignedToUserId, Is.Null);
    }
}
