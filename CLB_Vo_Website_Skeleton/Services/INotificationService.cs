namespace CLBVo.Services;

public interface INotificationService
{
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
