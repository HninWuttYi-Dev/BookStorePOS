using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Loyalty;

namespace BookStorePOS.Domain.Features.Loyalty;

public interface ILoyaltyService
{
    Task<Result<LoyaltyAwardPointsResponseModel>> AwardPurchasePointsAsync(
        LoyaltyAwardPointsRequestModel request,
        CancellationToken ct = default);

    Task<Result<LoyaltyBalanceResponseModel>> GetBalanceAsync(
        LoyaltyBalanceRequestModel request,
        CancellationToken ct = default);

    Task<Result<LoyaltyRewardListResponseModel>> GetActiveRewardsAsync(
        CancellationToken ct = default);

    Task<Result<LoyaltyClaimRewardResponseModel>> ClaimRewardAsync(
        LoyaltyClaimRewardRequestModel request,
        CancellationToken ct = default);

    Task<Result<LoyaltySettingResponseModel>> GetLoyaltySettingAsync(
        CancellationToken ct = default);

    Task<Result<LoyaltySettingResponseModel>> UpdateLoyaltySettingAsync(
        LoyaltySettingUpdateRequestModel request,
        CancellationToken ct = default);
}
