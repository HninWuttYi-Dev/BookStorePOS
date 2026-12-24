using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class NotificationDeleteRequestModel
{
    public int UserId { get; set; }
    public int NotificationId { get; set; }
}

public class NotificationDeleteResponseModel : Result<bool>
{
}
