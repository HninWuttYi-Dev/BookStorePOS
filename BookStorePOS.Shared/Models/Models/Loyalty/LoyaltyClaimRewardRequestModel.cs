namespace BookStorePOS.Shared.Models.Loyalty;

public class LoyaltyClaimRewardRequestModel
{
    public string ExternalUserId { get; set; } = string.Empty;
    public string RewardId { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;
}

public class LoyaltyClaimRewardResponseModel
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public bool IsSkipped { get; set; }
}
