using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Loyalty;

namespace BookStorePOS.Domain.Features.Loyalty;

public interface ILoyaltyService
{
    Task<Result<TResponse>> ExecuteAsync<TRequest, TResponse>(
        EnumLoyaltyEndpointType endpointType,
        TRequest request,
        CancellationToken ct = default)
        where TResponse : class;

    Task<Result<LoyaltySettingResponseModel>> GetLoyaltySettingAsync(
        CancellationToken ct = default);

    Task<Result<LoyaltySettingResponseModel>> UpdateLoyaltySettingAsync(
        LoyaltySettingUpdateRequestModel request,
        CancellationToken ct = default);
}
