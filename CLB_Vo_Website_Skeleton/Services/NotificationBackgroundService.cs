using CLBVo.Data;
using CLBVo.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public class NotificationBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<NotificationBackgroundService> _logger;

    public NotificationBackgroundService(IServiceProvider serviceProvider, ILogger<NotificationBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    // Đợt 11/đợt 5: hết kỳ bảo lưu đã duyệt thì mở lại gói Paused -> Active
                    // (EndDate đã được cộng ngày khi duyệt nên không bị chốt hết hạn nhầm).
                    var todayForPause = Helpers.TimeHelper.NowVN().Date;
                    var resumed = await db.PauseRequests
                        .Where(p => p.Status == PauseStatus.Approved && p.EndDate.Date < todayForPause
                            && p.MemberSubscription != null
                            && p.MemberSubscription.Status == SubscriptionStatus.Paused)
                        .Select(p => p.MemberSubscription!)
                        .Distinct()
                        .ToListAsync(stoppingToken);
                    foreach (var sub in resumed) sub.Status = SubscriptionStatus.Active;
                    if (resumed.Count > 0)
                    {
                        await db.SaveChangesAsync(stoppingToken);
                        _logger.LogInformation("Đã mở lại {Count} gói sau bảo lưu.", resumed.Count);
                    }

                    // AUD-02: chốt hết hạn gói trước khi nhắc gia hạn (gói Paused/Cancelled giữ nguyên).
                    var expireService = scope.ServiceProvider.GetRequiredService<SubscriptionActivationService>();
                    var expiredCount = await expireService.ExpireOverdueSubscriptionsAsync(null, stoppingToken);
                    if (expiredCount > 0)
                        _logger.LogInformation("Đã chốt hết hạn {Count} gói tập.", expiredCount);

                    var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<CLBVo.Hubs.NotificationHub>>();

                    var today = Helpers.TimeHelper.NowVN().Date;
                    var reminderWindowEnd = today.AddDays(3); // Nhắc trước tối đa 3 ngày

                    // Tìm gói Active hết hạn trong cửa sổ [hôm nay, hôm nay+3].
                    // Điều kiện khoảng thay vì đúng 1 ngày (EndDate.Date == today+3):
                    // service tắt đúng ngày đích sẽ không bỏ lỡ nhắc cho các gói còn lại trong cửa sổ.
                    // Chống gửi trùng nằm ở kiểm tra "đã gửi hôm nay" bên dưới.
                    var expiringSubs = await db.MemberSubscriptions
                        .Include(s => s.Member)
                        .Include(s => s.Package)
                        .Where(s => s.Status == SubscriptionStatus.Active
                                 && s.EndDate.Date >= today
                                 && s.EndDate.Date <= reminderWindowEnd
                                 && s.Member != null
                                 && s.Member.UserId != null)
                        .ToListAsync(stoppingToken);

                    var pendingRealtime = new List<(string UserId, Notification Notif)>();

                    foreach (var sub in expiringSubs)
                    {
                        // Lấy ra biến local + null-check 1 lần để compiler biết chắc non-null
                        var member = sub.Member;
                        var package = sub.Package;

                        if (member is null || string.IsNullOrEmpty(member.UserId) || package is null)
                        {
                            _logger.LogWarning(
                                "Subscription {SubId} thiếu Member/Package/UserId, bỏ qua.",
                                sub.Id);
                            continue;
                        }

                        // Kiểm tra xem hôm nay đã gửi thông báo cho gói này chưa (tránh gửi trùng)
                        var alreadySent = await db.Notifications.AnyAsync(n =>
                            n.UserId == member.UserId &&
                            n.Title.Contains(package.Name) &&
                            n.CreatedAt.Date == today,
                            stoppingToken);

                        if (alreadySent) continue;

                        var notif = new Notification
                        {
                            UserId = member.UserId,
                            Title = "Nhắc nhở gia hạn gói tập",
                            Body = $"Gói '{package.Name}' của bạn sẽ hết hạn vào ngày {sub.EndDate:dd/MM/yyyy}. " +
                                   "Vui lòng gia hạn để không gián đoạn tập luyện.",
                            Url = "/portal"
                        };
                        db.Notifications.Add(notif);
                        pendingRealtime.Add((member.UserId, notif));
                    }

                    // Lưu DB trước, bắn realtime sau: nếu SaveChanges lỗi thì không gửi
                    // thông báo "ma" chưa có bản ghi nào; lần chạy sau sẽ thử lại.
                    await db.SaveChangesAsync(stoppingToken);

                    foreach (var (userId, notif) in pendingRealtime)
                    {
                        try
                        {
                            await hubContext.Clients.User(userId)
                                .SendAsync("ReceiveNotification", notif.Title, notif.Body, notif.Url, stoppingToken);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Bắn SignalR cảnh báo hết hạn gói cho user {UserId} thất bại (DB đã lưu).", userId);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // App đang shutdown — thoát êm, không log error
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy NotificationBackgroundService");
            }

            // Chạy lại sau 24 giờ
            try
            {
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}