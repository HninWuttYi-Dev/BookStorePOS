using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationMarkReadRequestModel
{
    public int UserId { get; set; }
    public int NotificationId { get; set; }
}

public class NotificationMarkReadResponseModel : Result<NotificationItemModel>
{
}
