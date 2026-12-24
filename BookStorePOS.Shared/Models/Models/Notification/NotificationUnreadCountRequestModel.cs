using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationUnreadCountRequestModel
{
    public int UserId { get; set; }
}

public class NotificationUnreadCountResponseModel : Result<int>
{
}
