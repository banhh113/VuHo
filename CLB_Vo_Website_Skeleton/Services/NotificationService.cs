using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Hubs;
using CLBVo.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public static class AdminNotificationUrls
{
    public const string Payments = "/admin/payments";
    public const string Registrations = "/admin/registrations";
    public const string SupportInbox = "/admin/assistant/inbox";
}

public sealed class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IHubContext<NotificationHub> hubContext,
        ILogger<NotificationService> logger)
    {
        _db = db;
        _userManager = userManager;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task NotifyPermissionHoldersAsync(
        string permissionKey,
        string title,
        string body,
        string url,
        CancellationToken cancellationToken = default)
    {
        var recipients = new Dictionary<string, IdentityUser>(StringComparer.Ordinal);

        foreach (var admin in await _userManager.GetUsersInRoleAsync("Admin"))
            recipients[admin.Id] = admin;

        var enabledRoles = await _db.RolePermissions
            .AsNoTracking()
            .Where(permission => permission.IsEnabled
                && permission.PermissionKey == permissionKey
                && permission.RoleName != "Admin")
            .Select(permission => permission.RoleName)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var roleName in enabledRoles)
        {
            foreach (var user in await _userManager.GetUsersInRoleAsync(roleName))
            {
                // Thông báo nghiệp vụ quản trị (đăng ký tập thử, thanh toán...)
                // gắn URL /admin/* và endpoint đích đều yêu cầu permission tương ứng.
                // Role có thể giữ permission này trên DB cũ (vd Coach từng được
                // cấp "registrations") nhưng không thể mở được trang đích nên
                // sẽ gặp AccessDenied — không gửi cho role không vào được URL.
                if (!RolePermissionCatalog.CanAccessUrl(roleName, permissionKey, url))
                    continue;
                recipients[user.Id] = user;
            }
        }

        if (recipients.Count == 0) return;

        var createdAt = TimeHelper.NowVN();
        if (url == AdminNotificationUrls.SupportInbox)
        {
            var recent = await _db.Notifications.AnyAsync(
                n => n.Url == url && n.CreatedAt > createdAt.AddMinutes(-2),
                cancellationToken);
            if (recent) return;
        }
        var notifications = recipients.Values.Select(user => new Notification
        {
            UserId = user.Id,
            Title = title,
            Body = body,
            Url = url,
            CreatedAt = createdAt
        }).ToList();

        _db.Notifications.AddRange(notifications);
        await _db.SaveChangesAsync(cancellationToken);

        foreach (var user in recipients.Values)
        {
            try
            {
                await _hubContext.Clients.User(user.Id)
                    .SendAsync("ReceiveNotification", title, body, url, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Không thể gửi thông báo real-time tới UserId {UserId}.", user.Id);
            }
        }
    }

    public async Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default)
    {
        var exists = await _userManager.FindByIdAsync(userId);
        if (exists == null) return;
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Body = body,
            Url = url,
            CreatedAt = TimeHelper.NowVN()
        });
        await _db.SaveChangesAsync(cancellationToken);
        try
        {
            await _hubContext.Clients.User(userId).SendAsync("ReceiveNotification", title, body, url, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Không thể gửi thông báo real-time tới UserId {UserId}.", userId);
        }
    }

    public async Task MarkUrlAsReadAsync(
        string userId,
        string url,
        CancellationToken cancellationToken = default)
    {
        await _db.Notifications
            .Where(notification => notification.UserId == userId
                && notification.Url == url
                && !notification.IsRead)
            .ExecuteUpdateAsync(
                updates => updates.SetProperty(notification => notification.IsRead, true),
                cancellationToken);
    }
}
