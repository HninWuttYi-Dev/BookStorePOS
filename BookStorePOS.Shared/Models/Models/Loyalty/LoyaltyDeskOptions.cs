namespace BookStorePOS.Shared.Models.Loyalty;

public class LoyaltyDeskOptions
{
    public bool IsEnabled { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string SystemId { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string DefaultPurchaseEventKey { get; set; } = "PURCHASE";
}
