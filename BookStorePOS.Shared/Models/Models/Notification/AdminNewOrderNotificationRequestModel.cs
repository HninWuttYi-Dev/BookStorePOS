using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Notification;

public class AdminNewOrderNotificationRequestModel
{
    public int OrderId { get; set; }
    public string? CustomerName { get; set; }
    public decimal TotalPrice { get; set; }
}

public class AdminNewOrderNotificationResponseModel : Result<bool>
{
}
