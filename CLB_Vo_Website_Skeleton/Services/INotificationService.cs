namespace CLBVo.Services;

public interface INotificationService
{
    Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default);

    Task NotifyPermissionHoldersAsync(
        string permissionKey,
        string title,
        string body,
        string url,
        CancellationToken cancellationToken = default);

    Task MarkUrlAsReadAsync(
        string userId,
        string url,
        CancellationToken cancellationToken = default);
}
