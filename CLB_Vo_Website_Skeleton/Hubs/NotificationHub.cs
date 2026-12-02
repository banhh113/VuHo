using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CLBVo.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    // XÓA CÁC HÀM SendToUser VÀ SendToAdmins Ở ĐÂY.
    // Lý do: Nếu để các hàm public, Client có thể dùng JS gọi linh tinh.
    // Việc gửi thông báo sẽ do Server thực hiện thông qua IHubContext.

    public override async Task OnConnectedAsync()
    {
        // Tự động thêm Admin/Staff vào Group "Admins" để nhận thông báo
        if (Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("Staff") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
        }
        await base.OnConnectedAsync();
    }
}