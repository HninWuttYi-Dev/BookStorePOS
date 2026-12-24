using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationListRequestModel
{
    public int UserId { get; set; }
    public bool? IsRead { get; set; }
    public int? Cursor { get; set; }
    public int Limit { get; set; } = 20;
}

public class NotificationItemModel
{
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Type { get; set; }
    public int? OrderId { get; set; }
    public string? TargetUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}

public class NotificationListDataModel
{
    public List<NotificationItemModel> Items { get; set; } = new();
    public int? NextCursor { get; set; }
    public bool HasNextPage { get; set; }
    public int UnreadCount { get; set; }
}

public class NotificationListResponseModel : Result<NotificationListDataModel>
{
}
