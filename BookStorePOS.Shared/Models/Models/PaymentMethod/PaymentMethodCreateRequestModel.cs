using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.PaymentMethod;

public class PaymentMethodCreateRequestModel
{
    public string PaymentCode { get; set; } = string.Empty;
    public string PaymentName { get; set; } = string.Empty;
    public string? AccountName { get; set; }
    public string? AccountNumber { get; set; }
    public string? Description { get; set; }
    public bool? IsSlipRequired { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; } = 1;
    public string? BadgeCode { get; set; }
    public string? BadgeBg { get; set; }
}

public class PaymentMethodCreateResponseModel : Result<PaymentMethodModel>
{
}
