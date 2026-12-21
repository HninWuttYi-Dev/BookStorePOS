namespace BookStorePOS.Shared.Models.Loyalty;

public class LoyaltyAwardPointsRequestModel
{
    public string ExternalUserId { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? Mobile { get; set; }
    public string? Email { get; set; }
    public string EventKey { get; set; } = "PURCHASE";
    public decimal? CustomerAmount { get; set; }
    public string? ReferenceId { get; set; }
}

public class LoyaltyAwardPointsResponseModel
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? CurrentBalance { get; set; }
    public bool IsSkipped { get; set; }
}
