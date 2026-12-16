using System;
using System.Collections.Generic;
using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.PaymentMethod;

public class PaymentMethodListRequestModel
{
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
}

public class PaymentMethodListResponseModel : Result<List<PaymentMethodModel>>
{
    public int Count { get; set; }
}

public class PaymentMethodModel
{
    public int PaymentMethodId { get; set; }
    public string PaymentCode { get; set; } = null!;
    public string PaymentName { get; set; } = null!;
    public string? AccountName { get; set; }
    public string? AccountNumber { get; set; }
    public string? BadgeCode { get; set; }
    public string? BadgeBg { get; set; }
    public string? Description { get; set; }
    public bool IsSlipRequired { get; set; }
    public bool IsActive { get; set; }
    public int DisplayOrder { get; set; }
    public PaymentType PaymentType
    {
        get
        {
            if (Enum.TryParse<PaymentType>(PaymentCode, true, out var type))
            {
                return type;
            }
            return PaymentType.None;
        }
    }
    public bool IsCod => (PaymentCode?.Replace(" ", "").Trim().ToLowerInvariant()) switch
    {
        "cashondelivery" or "cod" or "cash" => true,
        _ => false
    };
    public string? LogoUrl => (PaymentCode?.Replace(" ", "").Trim().ToLowerInvariant()) switch
    {
        "kbzpay" or "kpay" or "kp" => "/images/payments/kpay.png",
        "wavepay" or "wave" or "wp" => "/images/payments/wavepay.png",
        "ayapay" or "aya" => "/images/payments/ayapay.png",
        "uabpay" or "uab" => "/images/payments/uabpay.png",
        "cbpay" or "cb" => "/images/payments/cbpay.png",
        "cashondelivery" or "cod" or "cash" => "/images/payments/cod.png",
        _ => null
    };
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

