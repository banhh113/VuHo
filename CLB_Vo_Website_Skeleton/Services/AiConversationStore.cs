using CLBVo.Data;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

/// <summary>
/// Lưu trữ hội thoại AI trong DB theo đúng chủ sở hữu phía server:
/// người đã đăng nhập theo UserId, khách theo SessionKey trong cookie httpOnly ngẫu nhiên.
/// Không bao giờ chấp nhận UserId/MemberId từ client.
/// </summary>
public sealed class AiConversationStore
{
    public const string SessionCookieName = "VhAiSession";
    public const int MaxStoredMessagesPerConversation = 100;
    public const int GuestRetentionDays = 7;

    private readonly AppDbContext _db;

    public AiConversationStore(AppDbContext db) => _db = db;

    /// <summary>
    /// Lấy hội thoại hiện tại của đúng người dùng; không có thì tạo mới.
    /// Với khách, SessionKey phải do server phát hành (cookie httpOnly) — nếu không khớp thì tạo hội thoại mới.
    /// </summary>
    public async Task<AiConversation> GetOrCreateAsync(
        AiUserContext context,
        string? guestSessionKey,
        string? pageContext,
        CancellationToken cancellationToken = default)
    {
        var query = _db.AiConversations.AsQueryable();

        AiConversation? existing;
        if (context.IsAuthenticated && !string.IsNullOrWhiteSpace(context.UserId))
        {
            existing = await query
                .Where(c => c.UserId == context.UserId)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(guestSessionKey))
                existing = null;
            else
                existing = await query
                    .Where(c => c.SessionKey == guestSessionKey && c.UserId == null)
                    .OrderByDescending(c => c.UpdatedAt)
                    .FirstOrDefaultAsync(cancellationToken);
        }

        if (existing != null)
            return existing;

        var created = new AiConversation
        {
            UserId = context.IsAuthenticated ? context.UserId : null,
            SessionKey = context.IsAuthenticated ? null : guestSessionKey,
            Scope = context.Scope.ToString().ToLowerInvariant(),
            PageContext = string.IsNullOrWhiteSpace(pageContext) ? null : pageContext.Trim()[..Math.Min(200, pageContext.Trim().Length)],
            CreatedAt = Helpers.TimeHelper.NowVN(),
            UpdatedAt = Helpers.TimeHelper.NowVN()
        };
        _db.AiConversations.Add(created);
        await _db.SaveChangesAsync(cancellationToken);
        return created;
    }

    public async Task<AiConversation?> GetOwnedAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        CancellationToken cancellationToken = default)
    {
        if (!await OwnsAsync(conversationId, context, guestSessionKey, cancellationToken))
            return null;
        return await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public async Task<IReadOnlyList<ChatHistoryMessage>> GetMessagesAfterAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        DateTimeOffset after,
        CancellationToken cancellationToken = default)
    {
        if (!await OwnsAsync(conversationId, context, guestSessionKey, cancellationToken))
            return Array.Empty<ChatHistoryMessage>();
        var rows = await _db.AiChatMessages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.CreatedAt > after)
            .OrderBy(m => m.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows.Select(m => new ChatHistoryMessage
        {
            Role = m.Role,
            Text = m.Text,
            SenderName = m.SenderName,
            CreatedAt = m.CreatedAt
        }).ToList();
    }

    public async Task<int> CountStaffUnreadAsync(
        Guid conversationId,
        DateTimeOffset readAt,
        CancellationToken cancellationToken = default) =>
        await _db.AiChatMessages.CountAsync(
            m => m.ConversationId == conversationId && m.Role == "staff" && m.CreatedAt > readAt,
            cancellationToken);

    public async Task<IReadOnlyList<ChatHistoryMessage>> GetHistoryAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        int maxMessages = 16,
        CancellationToken cancellationToken = default)
    {
        if (!await OwnsAsync(conversationId, context, guestSessionKey, cancellationToken))
            return Array.Empty<ChatHistoryMessage>();

        var rows = await _db.AiChatMessages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(maxMessages)
            .ToListAsync(cancellationToken);
        rows.Reverse();
        return rows.Select(m => new ChatHistoryMessage
        {
            Role = m.Role,
            Text = m.Text,
            SenderName = m.SenderName,
            CreatedAt = m.CreatedAt
        }).ToList();
    }

    public async Task AppendAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        string userText,
        string assistantText,
        CancellationToken cancellationToken = default)
    {
        if (!await OwnsAsync(conversationId, context, guestSessionKey, cancellationToken))
            return;

        var now = Helpers.TimeHelper.NowVN();
        _db.AiChatMessages.Add(new AiChatMessage
        {
            ConversationId = conversationId,
            Role = "user",
            Text = (userText ?? "").Trim(),
            CreatedAt = now
        });
        _db.AiChatMessages.Add(new AiChatMessage
        {
            ConversationId = conversationId,
            Role = "assistant",
            Text = (assistantText ?? "").Trim(),
            CreatedAt = now.AddMilliseconds(1)
        });

        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv != null) conv.UpdatedAt = now;

        await _db.SaveChangesAsync(cancellationToken);

        // Giới hạn 100 tin gần nhất mỗi hội thoại để tránh phình DB.
        var excess = await _db.AiChatMessages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Skip(MaxStoredMessagesPerConversation)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        if (excess.Count > 0)
        {
            var stale = await _db.AiChatMessages.Where(m => excess.Contains(m.Id)).ToListAsync(cancellationToken);
            _db.AiChatMessages.RemoveRange(stale);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<bool> DeleteAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        CancellationToken cancellationToken = default)
    {
        if (!await OwnsAsync(conversationId, context, guestSessionKey, cancellationToken))
            return false;
        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv == null) return false;
        _db.AiConversations.Remove(conv);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Cắt các hội thoại khách (chưa đăng nhập) quá hạn lưu trữ. Gọi định kỳ từ một lần hỏi bất kỳ.</summary>
    public async Task PurgeExpiredGuestsAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = Helpers.TimeHelper.NowVN().AddDays(-GuestRetentionDays);
        var stale = await _db.AiConversations
            .Where(c => c.UserId == null && c.UpdatedAt < cutoff)
            .Take(100)
            .ToListAsync(cancellationToken);
        if (stale.Count > 0)
        {
            _db.AiConversations.RemoveRange(stale);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public const string ModeAi = "ai";
    public const string ModeHuman = "human";

    /// <summary>
    /// Chuyển hội thoại sang chế độ người thật theo yêu cầu của chủ hội thoại.
    /// Trả về hội thoại sau khi chuyển (kèm thông báo hệ thống đã thêm), hoặc null nếu không thuộc quyền sở hữu.
    /// </summary>
    public async Task<AiConversation?> RequestHumanAsync(
        Guid conversationId,
        AiUserContext ownerContext,
        string? guestSessionKey,
        CancellationToken cancellationToken = default)
    {
        var conv = await GetOwnedAsync(conversationId, ownerContext, guestSessionKey, cancellationToken);
        if (conv == null) return null;
        if (string.Equals(conv.Mode, ModeHuman, StringComparison.OrdinalIgnoreCase))
            return conv;

        var now = Helpers.TimeHelper.NowVN();
        conv.Mode = ModeHuman;
        conv.HumanRequestedAt = now;
        conv.UpdatedAt = now;
        _db.AiChatMessages.Add(new AiChatMessage
        {
            ConversationId = conv.Id,
            Role = "system",
            SenderName = "Hệ thống",
            Text = "Bạn đã yêu cầu gặp nhân viên. Hội thoại đã chuyển sang hỗ trợ trực tiếp, AI sẽ tạm dừng trả lời. Nhân viên CLB sẽ phản hồi tại đây trong giờ làm việc.",
            CreatedAt = now
        });
        await _db.SaveChangesAsync(cancellationToken);
        return conv;
    }

    /// <summary>
    /// Admin/Staff tiếp nhận hội thoại: chuyển sang người thật và ghi người tiếp nhận.
    /// Bất kỳ Admin/Staff có quyền ai-assistant nào cũng tiếp nhận được (hộp thư dùng chung của CLB).
    /// senderName lấy từ phiên đăng nhập phía server, không nhận từ client.
    /// </summary>
    public async Task<AiConversation?> AssignToStaffAsync(
        Guid conversationId,
        string staffUserId,
        string? staffDisplayName,
        CancellationToken cancellationToken = default)
    {
        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv == null) return null;

        var now = Helpers.TimeHelper.NowVN();
        var wasAi = !string.Equals(conv.Mode, ModeHuman, StringComparison.OrdinalIgnoreCase);
        conv.Mode = ModeHuman;
        conv.AssignedToUserId = staffUserId;
        conv.AssignedToName = string.IsNullOrWhiteSpace(staffDisplayName) ? "Nhân viên CLB" : staffDisplayName.Trim();
        conv.HumanAssignedAt = now;
        conv.HumanRequestedAt ??= now;
        conv.StaffLastReadAt = now;
        conv.UpdatedAt = now;
        if (wasAi)
        {
            _db.AiChatMessages.Add(new AiChatMessage
            {
                ConversationId = conv.Id,
                Role = "system",
                SenderName = "Hệ thống",
                Text = $"{conv.AssignedToName} đã tiếp nhận hỗ trợ trực tiếp. AI tạm dừng trả lời trong hội thoại này.",
                CreatedAt = now
            });
        }
        await _db.SaveChangesAsync(cancellationToken);
        return conv;
    }

    /// <summary>Đóng phiên người thật, đưa hội thoại về AI. Chỉ Admin/Staff hoặc chủ hội thoại (qua endpoint riêng) mới gọi.</summary>
    public async Task<AiConversation?> ReturnToAiAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv == null) return null;
        if (!string.Equals(conv.Mode, ModeHuman, StringComparison.OrdinalIgnoreCase))
            return conv;

        var now = Helpers.TimeHelper.NowVN();
        conv.Mode = ModeAi;
        conv.AssignedToUserId = null;
        conv.AssignedToName = null;
        conv.UpdatedAt = now;
        _db.AiChatMessages.Add(new AiChatMessage
        {
            ConversationId = conv.Id,
            Role = "system",
            SenderName = "Hệ thống",
            Text = "Phiên hỗ trợ trực tiếp đã kết thúc. Bạn có thể tiếp tục hỏi trợ lý AI tại đây.",
            CreatedAt = now
        });
        await _db.SaveChangesAsync(cancellationToken);
        return conv;
    }

    /// <summary>
    /// Thêm MỘT tin nhắn đơn lẻ (user khi đang ở chế độ người thật, hoặc staff khi Admin/Staff trả lời).
    /// Chủ hội thoại gửi khi Mode=human không qua đây (xem AppendUserMessageInHumanModeAsync ở AiAssistantService, dùng chung AppendSingleAsync với kiểm tra quyền ở tầng service).
    /// </summary>
    public async Task AppendSingleAsync(
        Guid conversationId,
        string role,
        string text,
        string? senderName,
        CancellationToken cancellationToken = default)
    {
        var now = Helpers.TimeHelper.NowVN();
        _db.AiChatMessages.Add(new AiChatMessage
        {
            ConversationId = conversationId,
            Role = role,
            Text = (text ?? "").Trim(),
            SenderName = string.IsNullOrWhiteSpace(senderName) ? null : senderName.Trim(),
            CreatedAt = now
        });
        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv != null) conv.UpdatedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
        await TrimConversationAsync(conversationId, cancellationToken);
    }

    private async Task TrimConversationAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var excess = await _db.AiChatMessages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Skip(MaxStoredMessagesPerConversation)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        if (excess.Count > 0)
        {
            var stale = await _db.AiChatMessages.Where(m => excess.Contains(m.Id)).ToListAsync(cancellationToken);
            _db.AiChatMessages.RemoveRange(stale);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed record InboxItem(
        Guid ConversationId,
        string Scope,
        string? PageContext,
        string Mode,
        string? AssignedToName,
        DateTime UpdatedAt,
        string? LastMessageText,
        string? LastMessageRole,
        DateTime? LastMessageAt,
        bool HasCustomerUnread,
        bool IsMine);

    /// <summary>
    /// Danh sách hộp thư cho Admin/Staff: hội thoại ở chế độ người thật trước (mới cập nhật trước),
    /// AI phía sau. Chỉ lấy hội thoại của khách/Member (không phải hội thoại nội bộ Staff/Admin tự dùng AI).
    /// </summary>
    public async Task<IReadOnlyList<InboxItem>> GetInboxAsync(
        string staffUserId,
        bool onlyHuman,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 100);
        var query = _db.AiConversations.AsNoTracking()
            .Where(c => c.Scope == "public" || c.Scope == "member");
        if (onlyHuman)
            query = query.Where(c => c.Mode == ModeHuman);

        var conversations = await query
            .OrderByDescending(c => c.Mode == ModeHuman)
            .ThenByDescending(c => c.UpdatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
        if (conversations.Count == 0) return Array.Empty<InboxItem>();

        var ids = conversations.Select(c => c.Id).ToList();
        var lastMessages = await _db.AiChatMessages.AsNoTracking()
            .Where(m => ids.Contains(m.ConversationId))
            .OrderByDescending(m => m.CreatedAt)
            .GroupBy(m => m.ConversationId)
            .Select(g => g.First())
            .ToListAsync(cancellationToken);
        var lastById = lastMessages.ToDictionary(m => m.ConversationId, m => m);

        // Tin khách/Member chưa được nhân viên đọc: tin user mới nhất sau mốc StaffLastReadAt
        // (không xét tin staff/system cuối cùng, nếu không badge sẽ sai khi nhân viên vừa trả lời).
        var unreadCustomerMessages = await _db.AiChatMessages.AsNoTracking()
            .Where(m => ids.Contains(m.ConversationId) && m.Role == "user")
            .OrderByDescending(m => m.CreatedAt)
            .GroupBy(m => m.ConversationId)
            .Select(g => g.First())
            .ToListAsync(cancellationToken);
        var unreadById = unreadCustomerMessages.ToDictionary(m => m.ConversationId, m => m);

        return conversations.Select(c =>
        {
            lastById.TryGetValue(c.Id, out var last);
            unreadById.TryGetValue(c.Id, out var lastCustomer);
            var hasCustomerUnread = lastCustomer != null
                && (c.StaffLastReadAt == null || lastCustomer.CreatedAt > c.StaffLastReadAt);
            return new InboxItem(
                c.Id, c.Scope, c.PageContext, c.Mode, c.AssignedToName, c.UpdatedAt,
                last?.Text, last?.Role, last?.CreatedAt,
                hasCustomerUnread,
                string.Equals(c.AssignedToUserId, staffUserId, StringComparison.Ordinal));
        }).ToList();
    }

    /// <summary>Đọc hội thoại bất kỳ cho Admin/Staff (hộp thư): toàn bộ tin trong giới hạn, không lọc theo chủ sở hữu.</summary>
    public async Task<IReadOnlyList<ChatHistoryMessage>> GetHistoryForStaffAsync(
        Guid conversationId,
        int maxMessages = 100,
        CancellationToken cancellationToken = default)
    {
        var exists = await _db.AiConversations.AsNoTracking()
            .AnyAsync(c => c.Id == conversationId, cancellationToken);
        if (!exists) return Array.Empty<ChatHistoryMessage>();
        var rows = await _db.AiChatMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(maxMessages)
            .ToListAsync(cancellationToken);
        rows.Reverse();
        return rows.Select(m => new ChatHistoryMessage
        {
            Role = m.Role, Text = m.Text, SenderName = m.SenderName, CreatedAt = m.CreatedAt
        }).ToList();
    }

    /// <summary>Đánh dấu Admin/Staff đã đọc hội thoại (tin của khách).</summary>
    public async Task MarkStaffReadAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conv = await _db.AiConversations.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conv == null) return;
        conv.StaffLastReadAt = Helpers.TimeHelper.NowVN();
        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Đánh dấu chủ hội thoại đã đọc tin người thật (để hộp thư hết báo chờ).</summary>
    public async Task MarkOwnerReadAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        CancellationToken cancellationToken = default)
    {
        var conv = await GetOwnedAsync(conversationId, context, guestSessionKey, cancellationToken);
        if (conv == null) return;
        conv.OwnerLastReadAt = Helpers.TimeHelper.NowVN();
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> OwnsAsync(
        Guid conversationId,
        AiUserContext context,
        string? guestSessionKey,
        CancellationToken cancellationToken)
    {
        if (context.IsAuthenticated && !string.IsNullOrWhiteSpace(context.UserId))
            return await _db.AiConversations.AsNoTracking()
                .AnyAsync(c => c.Id == conversationId && c.UserId == context.UserId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(guestSessionKey))
            return await _db.AiConversations.AsNoTracking()
                .AnyAsync(c => c.Id == conversationId && c.UserId == null && c.SessionKey == guestSessionKey, cancellationToken);
        return false;
    }
}
