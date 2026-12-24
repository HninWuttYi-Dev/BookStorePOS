using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationDeleteAllRequestModel
{
    public int UserId { get; set; }
}

public class NotificationDeleteAllResponseModel : Result<int>
{
}
