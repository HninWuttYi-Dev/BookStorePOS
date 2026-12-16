using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.PaymentMethod;

public class PaymentMethodDeleteRequestModel
{
    public int PaymentMethodId { get; set; }
}

public class PaymentMethodDeleteResponseModel : Result<PaymentMethodModel>
{
}
