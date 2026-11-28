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

                    // VÍ DỤ: Tìm các gói tập sắp hết hạn (Trong thực tế sẽ query từ bảng MemberSubscription)
                    // Ở đây mình giả lập tạo thông báo cho toàn bộ võ sinh đang hoạt động
                    var members = await db.Members.Where(m => m.UserId != null).Take(1).ToListAsync(); // Chỉ test 1 người

                    foreach (var m in members)
                    {
                        var notif = new Notification
                        {
                            UserId = m.UserId,
                            Title = "Nhắc nhở gia hạn gói tập",
                            Body = "Gói tập của bạn sắp hết hạn trong 3 ngày. Vui lòng gia hạn để không gián đoạn việc tập luyện.",
                            Url = "/portal"
                        };
                        db.Notifications.Add(notif);
                        await db.SaveChangesAsync();

                        // Bắn SignalR thông báo real-time nếu user đang online
                        await hubContext.Clients.User(m.UserId).SendAsync("ReceiveNotification", notif.Title, notif.Body, notif.Url);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy NotificationBackgroundService");
            }

            // Chạy lại sau 24 giờ. (Để test, bạn có thể đổi thành 1 phút: TimeSpan.FromMinutes(1))
            await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
        }
    }
}