namespace BookStorePOS.Shared.Models.Order;

public class OrderReviewRequestModel
{
    public int OrderId { get; set; }
    public OrderReviewDecision Decision { get; set; }
    public string? Note { get; set; }
    public string? ReviewedBy { get; set; }
}
