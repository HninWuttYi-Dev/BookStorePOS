using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.PaymentMethod;

public class PaymentMethodPatchRequestModel
{
    public int PaymentMethodId { get; set; }
    public string? AccountName { get; set; }
    public string? AccountNumber { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public bool? IsSlipRequired { get; set; }
    public int? DisplayOrder { get; set; }
    public string? BadgeCode { get; set; }
    public string? BadgeBg { get; set; }
}

public class PaymentMethodPatchResponseModel : Result<PaymentMethodModel>
{
}
