using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationMarkAllReadRequestModel
{
    public int UserId { get; set; }
}

public class NotificationMarkAllReadResponseModel : Result<int>
{
}
