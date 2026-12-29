using BookStorePOS.Domain.Features.Loyalty;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Loyalty;
using BookStorePOS.WebApi.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.WebApi.Controllers;

[Route("api/[controller]")]
[Authorize]
public class LoyaltyController : BaseController
{
    private readonly ILoyaltyService _loyaltyService;
    private readonly ILogger<LoyaltyController> _logger;

    public LoyaltyController(ILoyaltyService loyaltyService, ILogger<LoyaltyController> logger)
    {
        _loyaltyService = loyaltyService;
        _logger = logger;
    }

    [HttpPost("award")]
    [Permission("Loyalty.Award")]
    public async Task<IActionResult> AwardPointsAsync(
        [FromBody] LoyaltyAwardPointsRequestModel request,
        CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Award Points Async => Awarding points for Order {OrderId}", request.ReferenceId);
            var response = await _loyaltyService.ExecuteAsync<LoyaltyAwardPointsRequestModel, LoyaltyAwardPointsResponseModel>(
                EnumLoyaltyEndpointType.AwardPoints, request, ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AwardPointsAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltyAwardPointsResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("balance/{customerId}")]
    [Permission("Loyalty.View")]
    public async Task<IActionResult> GetBalanceAsync(string customerId, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Get Balance Async => Fetching balance for Customer {CustomerId}", customerId);
            var response = await _loyaltyService.ExecuteAsync<LoyaltyBalanceRequestModel, LoyaltyBalanceResponseModel>(
                EnumLoyaltyEndpointType.GetBalance,
                new LoyaltyBalanceRequestModel { ExternalUserId = customerId }, ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBalanceAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltyBalanceResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("rewards")]
    [Permission("Loyalty.View")]
    public async Task<IActionResult> GetActiveRewardsAsync([FromQuery] LoyaltyRewardListRequestModel request, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Get Active Rewards Async => Fetching active rewards");
            var response = await _loyaltyService.ExecuteAsync<LoyaltyRewardListRequestModel, LoyaltyRewardListResponseModel>(
                EnumLoyaltyEndpointType.GetActiveRewards,
                request, ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetActiveRewardsAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltyRewardListResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPost("claim")]
    [Permission("Loyalty.Claim")]
    public async Task<IActionResult> ClaimRewardAsync(
        [FromBody] LoyaltyClaimRewardRequestModel request,
        CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Claim Reward Async => Claiming reward {RewardId} for Customer {CustomerId}", request.RewardId, request.ExternalUserId);
            var response = await _loyaltyService.ExecuteAsync<LoyaltyClaimRewardRequestModel, LoyaltyClaimRewardResponseModel>(
                EnumLoyaltyEndpointType.ClaimReward, request, ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClaimRewardAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltyClaimRewardResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("settings")]
    [Permission("Loyalty.View")]
    public async Task<IActionResult> GetLoyaltySettingAsync(CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Get Loyalty Setting Async => Fetching loyalty setting");
            var response = await _loyaltyService.GetLoyaltySettingAsync(ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetLoyaltySettingAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltySettingResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPatch("settings")]
    [Permission("Loyalty.Update")]
    public async Task<IActionResult> UpdateLoyaltySettingAsync(
        [FromBody] LoyaltySettingUpdateRequestModel request,
        CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Update Loyalty Setting Async => Updating IsEnabled to {IsEnabled}", request.IsEnabled);
            var response = await _loyaltyService.UpdateLoyaltySettingAsync(request, ct);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateLoyaltySettingAsync => Exception occurred");
            return ExecuteResult(Result<LoyaltySettingResponseModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }
}
