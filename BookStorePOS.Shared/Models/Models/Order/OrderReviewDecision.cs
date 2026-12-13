using System.Text.Json.Serialization;

namespace BookStorePOS.Shared.Models.Order;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderReviewDecision : byte
{
    None = 0,
    Confirm = 2, // maps to OrderStatus.Completed
    Reject = 3   // maps to OrderStatus.Rejected
}
