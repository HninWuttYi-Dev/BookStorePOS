using System.Threading.Tasks;
using BookStorePOS.Shared.Models.PaymentMethod;

namespace BookStorePOS.Domain.Features.PaymentMethod;

public interface IPaymentMethodService
{
    Task<PaymentMethodListResponseModel> GetPaymentMethodsAsync(PaymentMethodListRequestModel requestModel);
    Task<PaymentMethodActiveListResponseModel> GetActivePaymentMethodsAsync(PaymentMethodActiveListRequestModel requestModel);
    Task<PaymentMethodByIdResponseModel> GetPaymentMethodByIdAsync(PaymentMethodByIdRequestModel requestModel);
    Task<PaymentMethodCreateResponseModel> CreatePaymentMethodAsync(PaymentMethodCreateRequestModel requestModel);
    Task<PaymentMethodPatchResponseModel> UpdatePaymentMethodAsync(PaymentMethodPatchRequestModel requestModel);
    Task<PaymentMethodDeleteResponseModel> DeletePaymentMethodAsync(PaymentMethodDeleteRequestModel requestModel);
}
