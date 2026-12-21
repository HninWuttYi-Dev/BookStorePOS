namespace BookStorePOS.Shared.Models.Loyalty;

public class LoyaltySettingUpdateRequestModel
{
    public bool IsEnabled { get; set; }
}

public class LoyaltySettingResponseModel
{
    public bool IsEnabled { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
