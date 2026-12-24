using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class CustomerOrderNotificationRequestModel
{
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Type { get; set; }
    public int? OrderId { get; set; }
    public string? TargetUrl { get; set; }
}

public class CustomerOrderNotificationResponseModel : Result<bool>
{
}
