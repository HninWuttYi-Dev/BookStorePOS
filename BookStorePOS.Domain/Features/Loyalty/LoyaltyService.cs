using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Domain.Clients;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Loyalty;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStorePOS.Domain.Features.Loyalty;

public class LoyaltyService : ILoyaltyService
{
    private const string LoyaltyEnabledSettingKey = "Loyalty:IsEnabled";

    private readonly LoyaltyApiClient _loyaltyApiClient;
    private readonly AppDbContext _db;
    private readonly IOptionsMonitor<LoyaltyDeskOptions> _options;
    private readonly ILogger<LoyaltyService> _logger;

    public LoyaltyService(
        LoyaltyApiClient loyaltyApiClient,
        AppDbContext db,
        IOptionsMonitor<LoyaltyDeskOptions> options,
        ILogger<LoyaltyService> logger)
    {
        _loyaltyApiClient = loyaltyApiClient;
        _db = db;
        _options = options;
        _logger = logger;
    }

    private async Task<bool> IsLoyaltyEnabledAsync(CancellationToken ct = default)
    {
        var setting = await _db.TblSystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.SettingKey == LoyaltyEnabledSettingKey, ct);

        return setting?.SettingValue ?? false;
    }

#region Award Purchase Points
    public async Task<Result<LoyaltyAwardPointsResponseModel>> AwardPurchasePointsAsync(
        LoyaltyAwardPointsRequestModel request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Award Purchase Points Async => Awarding points for Order {OrderId}", request.ReferenceId);
        if (!await IsLoyaltyEnabledAsync(ct))
        {
            _logger.LogInformation("Award Purchase Points Async => Loyalty service disabled. Skipping points for Order {OrderId}.", request.ReferenceId);
            return Result<LoyaltyAwardPointsResponseModel>.Success(new LoyaltyAwardPointsResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Loyalty service is disabled. Skipped."
            }, "Loyalty service is disabled. Skipped.");
        }

        if (string.IsNullOrWhiteSpace(request.ExternalUserId))
        {
            _logger.LogInformation("Award Purchase Points Async => Guest checkout, skipping points for Order {OrderId}.", request.ReferenceId);
            return Result<LoyaltyAwardPointsResponseModel>.Success(new LoyaltyAwardPointsResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Guest checkout — no ExternalUserId."
            }, "Guest checkout — no ExternalUserId.");
        }

        try
        {
            if (string.IsNullOrWhiteSpace(request.EventKey))
                request.EventKey = _options.CurrentValue.DefaultPurchaseEventKey;

            var data = await _loyaltyApiClient.AwardPointsAsync(request, ct);
            _logger.LogInformation("Award Purchase Points Async => Points awarded successfully for Order {OrderId}", request.ReferenceId);
            return Result<LoyaltyAwardPointsResponseModel>.Success(data, data.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Award Purchase Points Async => Failed to award loyalty points for Order {OrderId}, Customer {CustomerId}", request.ReferenceId, request.ExternalUserId);
            return Result<LoyaltyAwardPointsResponseModel>.SystemError("Failed to award loyalty points: " + ex.Message);
        }
    }
#endregion

#region Get Balance
    public async Task<Result<LoyaltyBalanceResponseModel>> GetBalanceAsync(
        LoyaltyBalanceRequestModel request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Get Balance Async => Fetching loyalty balance for {CustomerId}", request.ExternalUserId);
        if (!await IsLoyaltyEnabledAsync(ct))
        {
            return Result<LoyaltyBalanceResponseModel>.Success(new LoyaltyBalanceResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Loyalty service is disabled. Skipped."
            }, "Loyalty service is disabled. Skipped.");
        }

        if (string.IsNullOrWhiteSpace(request.ExternalUserId))
        {
            _logger.LogWarning("Get Balance Async => ExternalUserId is required");
            return Result<LoyaltyBalanceResponseModel>.ValidationError("ExternalUserId is required.");
        }

        try
        {
            var data = await _loyaltyApiClient.GetBalanceAsync(request, ct);
            _logger.LogInformation("Get Balance Async => Balance fetched successfully for {CustomerId}", request.ExternalUserId);
            return Result<LoyaltyBalanceResponseModel>.Success(data, data.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Balance Async => Failed to fetch loyalty balance for {CustomerId}", request.ExternalUserId);
            return Result<LoyaltyBalanceResponseModel>.SystemError("Failed to fetch loyalty balance: " + ex.Message);
        }
    }
#endregion

#region Get Active Rewards
    public async Task<Result<LoyaltyRewardListResponseModel>> GetActiveRewardsAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Get Active Rewards Async => Fetching active rewards");
        if (!await IsLoyaltyEnabledAsync(ct))
        {
            return Result<LoyaltyRewardListResponseModel>.Success(new LoyaltyRewardListResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Loyalty service is disabled. Skipped."
            }, "Loyalty service is disabled. Skipped.");
        }

        try
        {
            var data = await _loyaltyApiClient.GetRewardListAsync(new LoyaltyRewardListRequestModel(), ct);
            _logger.LogInformation("Get Active Rewards Async => Active rewards fetched successfully");
            return Result<LoyaltyRewardListResponseModel>.Success(data, data.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Active Rewards Async => Failed to fetch active rewards");
            return Result<LoyaltyRewardListResponseModel>.SystemError("Failed to fetch active rewards: " + ex.Message);
        }
    }
#endregion

#region Claim Reward
    public async Task<Result<LoyaltyClaimRewardResponseModel>> ClaimRewardAsync(
        LoyaltyClaimRewardRequestModel request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Claim Reward Async => Claiming reward {RewardId} for {CustomerId}", request.RewardId, request.ExternalUserId);
        if (!await IsLoyaltyEnabledAsync(ct))
        {
            return Result<LoyaltyClaimRewardResponseModel>.Success(new LoyaltyClaimRewardResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Loyalty service is disabled. Skipped."
            }, "Loyalty service is disabled. Skipped.");
        }

        if (string.IsNullOrWhiteSpace(request.ExternalUserId) || string.IsNullOrWhiteSpace(request.RewardId))
        {
            _logger.LogWarning("Claim Reward Async => ExternalUserId and RewardId are required");
            return Result<LoyaltyClaimRewardResponseModel>.ValidationError("ExternalUserId and RewardId are required.");
        }

        try
        {
            var data = await _loyaltyApiClient.ClaimRewardAsync(request, ct);
            _logger.LogInformation("Claim Reward Async => Reward {RewardId} claimed successfully for {CustomerId}", request.RewardId, request.ExternalUserId);
            return Result<LoyaltyClaimRewardResponseModel>.Success(data, data.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Claim Reward Async => Failed to claim reward {RewardId} for {CustomerId}", request.RewardId, request.ExternalUserId);
            return Result<LoyaltyClaimRewardResponseModel>.SystemError("Failed to claim reward: " + ex.Message);
        }
    }
#endregion

#region Loyalty Settings
    public async Task<Result<LoyaltySettingResponseModel>> GetLoyaltySettingAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Get Loyalty Setting Async => Fetching loyalty setting");
        try
        {
            var setting = await _db.TblSystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.SettingKey == LoyaltyEnabledSettingKey, ct);

            return Result<LoyaltySettingResponseModel>.Success(new LoyaltySettingResponseModel
            {
                IsEnabled = setting?.SettingValue ?? false,
                UpdatedAt = setting?.UpdatedAt
            }, "Loyalty setting fetched successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Loyalty Setting Async => Failed to fetch loyalty setting");
            return Result<LoyaltySettingResponseModel>.SystemError("Failed to fetch loyalty setting: " + ex.Message);
        }
    }

    public async Task<Result<LoyaltySettingResponseModel>> UpdateLoyaltySettingAsync(
        LoyaltySettingUpdateRequestModel request,
        CancellationToken ct = default)
    {
        _logger.LogInformation("Update Loyalty Setting Async => Setting IsEnabled to {IsEnabled}", request.IsEnabled);
        try
        {
            var setting = await _db.TblSystemSettings
                .FirstOrDefaultAsync(x => x.SettingKey == LoyaltyEnabledSettingKey, ct);

            if (setting is null)
            {
                setting = new TblSystemSetting
                {
                    SettingKey = LoyaltyEnabledSettingKey,
                    SettingValue = request.IsEnabled,
                    Description = "Enable or disable LoyaltyDesk integration",
                    UpdatedAt = DateTime.Now
                };
                _db.TblSystemSettings.Add(setting);
            }
            else
            {
                setting.SettingValue = request.IsEnabled;
                setting.UpdatedAt = DateTime.Now;
            }

            await _db.SaveChangesAsync(ct);

            return Result<LoyaltySettingResponseModel>.Success(new LoyaltySettingResponseModel
            {
                IsEnabled = setting.SettingValue,
                UpdatedAt = setting.UpdatedAt
            }, "Loyalty setting updated successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update Loyalty Setting Async => Failed to update loyalty setting");
            return Result<LoyaltySettingResponseModel>.SystemError("Failed to update loyalty setting: " + ex.Message);
        }
    }
#endregion
}
