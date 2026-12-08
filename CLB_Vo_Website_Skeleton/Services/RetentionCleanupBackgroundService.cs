using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public sealed class RetentionCleanupBackgroundService : BackgroundService
{
    private const int MemberBatchSize = 500;
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RetentionCleanupBackgroundService> _logger;

    public RetentionCleanupBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<RetentionCleanupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Retention cleanup failed; it will retry on the next scheduled run.");
            }

            try
            {
                await Task.Delay(CleanupInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var cutoff = TimeHelper.NowVN().AddMonths(-6);

        var auditLogsDeleted = await db.AuditLogs
            .Where(log => log.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var productsDeleted = await db.Products
            .IgnoreQueryFilters()
            .Where(product => product.IsDeleted && product.DeletedAt.HasValue && product.DeletedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        var membersDeleted = 0;
        while (true)
        {
            var memberIds = await db.Members
                .IgnoreQueryFilters()
                .Where(member => member.IsDeleted && member.DeletedAt.HasValue && member.DeletedAt < cutoff)
                .OrderBy(member => member.Id)
                .Select(member => member.Id)
                .Take(MemberBatchSize)
                .ToListAsync(cancellationToken);

            if (memberIds.Count == 0)
                break;

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            // Attendance references subscriptions with NO ACTION, so remove those rows first.
            await db.AttendanceRecords
                .Where(record => memberIds.Contains(record.MemberId))
                .ExecuteDeleteAsync(cancellationToken);

            // Pause requests keep their history only while the member remains restorable.
            await db.PauseRequests
                .Where(request => request.MemberId.HasValue && memberIds.Contains(request.MemberId.Value))
                .ExecuteDeleteAsync(cancellationToken);

            await db.Registrations
                .Where(registration => registration.ConvertedMemberId.HasValue
                    && memberIds.Contains(registration.ConvertedMemberId.Value))
                .ExecuteUpdateAsync(update => update.SetProperty(registration => registration.ConvertedMemberId, (int?)null), cancellationToken);

            // Consent records remain immutable except for this scoped privacy unlink.
            await db.Database.ExecuteSqlRawAsync(
                "EXEC sys.sp_set_session_context @key=N'CLBVo.RetentionConsentAnonymization', @value=1;",
                cancellationToken);
            try
            {
                await db.ConsentRecords
                    .Where(consent => consent.MemberId.HasValue && memberIds.Contains(consent.MemberId.Value))
                    .ExecuteUpdateAsync(update => update.SetProperty(consent => consent.MemberId, (int?)null), cancellationToken);
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync(
                    "EXEC sys.sp_set_session_context @key=N'CLBVo.RetentionConsentAnonymization', @value=NULL;",
                    cancellationToken);
            }

            // Optional references (orders, consent records, tournament results and payments)
            // are set to null by their foreign keys, preserving their independent history.
            var deletedInBatch = await db.Members
                .IgnoreQueryFilters()
                .Where(member => memberIds.Contains(member.Id) && member.IsDeleted)
                .ExecuteDeleteAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            membersDeleted += deletedInBatch;
        }

        if (auditLogsDeleted > 0 || productsDeleted > 0 || membersDeleted > 0)
        {
            _logger.LogInformation(
                "Retention cleanup removed {AuditLogs} audit logs, {Products} products and {Members} members older than six months.",
                auditLogsDeleted,
                productsDeleted,
                membersDeleted);
        }

        var inactiveCutoff = TimeHelper.NowVN().AddMonths(-3);
        var inactiveAccounts = await db.UserActivities
            .Where(activity => activity.LastLoginAt < inactiveCutoff && activity.InactivityAlertSentAt == null)
            .ToListAsync(cancellationToken);
        if (inactiveAccounts.Count > 0)
        {
            var admins = await userManager.GetUsersInRoleAsync("Admin");
            var usersById = await userManager.Users
                .Where(user => inactiveAccounts.Select(activity => activity.UserId).Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, cancellationToken);

            foreach (var activity in inactiveAccounts)
            {
                usersById.TryGetValue(activity.UserId, out var inactiveUser);
                foreach (var admin in admins)
                {
                    db.Notifications.Add(new Notification
                    {
                        UserId = admin.Id,
                        Title = "Tài khoản đã lâu không hoạt động",
                        Body = $"Tài khoản {inactiveUser?.Email ?? activity.UserId} đã hơn 3 tháng chưa đăng nhập lần nào.",
                        Url = "/admin/users"
                    });
                }

                activity.InactivityAlertSentAt = TimeHelper.NowVN();
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
