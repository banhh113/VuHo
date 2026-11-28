using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CLBVo.Hubs;

[Authorize] // Bắt buộc đăng nhập mới được kết nối
public class NotificationHub : Hub
{
    // Hàm này dùng để Server gửi thông báo tới 1 User cụ thể (dựa vào UserId)
    public async Task SendToUser(string userId, string title, string message, string? url = null)
    {
        await Clients.User(userId).SendAsync("ReceiveNotification", title, message, url);
    }

    // Hàm này gửi thông báo cho toàn bộ Admin/Staff đang online
    public async Task SendToAdmins(string title, string message, string? url = null)
    {
        await Clients.Group("Admins").SendAsync("ReceiveNotification", title, message, url);
    }

    // Tự động thêm Admin vào nhóm "Admins" khi kết nối
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("Staff") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
        }
        await base.OnConnectedAsync();
    }
}