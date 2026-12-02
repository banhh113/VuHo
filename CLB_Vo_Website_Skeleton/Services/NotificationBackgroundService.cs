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
                    var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<CLBVo.Hubs.NotificationHub>>();

                    var today = Helpers.TimeHelper.NowVN().Date;
                    var targetDate = today.AddDays(3); // Nhắc trước 3 ngày

                    // Tìm các gói tập sắp hết hạn trong 3 ngày tới và vẫn đang Active
                    var expiringSubs = await db.MemberSubscriptions
                        .Include(s => s.Member)
                        .Include(s => s.Package)
                        .Where(s => s.Status == SubscriptionStatus.Active
                                 && s.EndDate.Date == targetDate
                                 && s.Member != null
                                 && s.Member.UserId != null)
                        .ToListAsync(stoppingToken);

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

                        // Bắn SignalR thông báo real-time
                        await hubContext.Clients.User(member.UserId)
                            .SendAsync("ReceiveNotification", notif.Title, notif.Body, notif.Url, stoppingToken);
                    }

                    await db.SaveChangesAsync(stoppingToken);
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