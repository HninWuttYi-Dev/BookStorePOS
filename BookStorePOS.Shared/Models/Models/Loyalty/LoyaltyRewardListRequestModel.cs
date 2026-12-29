namespace BookStorePOS.Shared.Models.Loyalty;

public class LoyaltyRewardListRequestModel
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 6;
}

public class LoyaltyRewardListResponseModel
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<LoyaltyRewardItem> Rewards { get; set; } = new();
    public int Page { get; set; }
    public int Limit { get; set; }
    public int Count { get; set; }
    public int TotalPages { get; set; }
    public bool IsSkipped { get; set; }
}

public class LoyaltyRewardItem
{
    public string Id { get; set; } = string.Empty;
    public string SystemId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int PointCost { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; }
}
