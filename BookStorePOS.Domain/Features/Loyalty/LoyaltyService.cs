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

#region Execute (Diamond Dispatcher)
    public async Task<Result<TResponse>> ExecuteAsync<TRequest, TResponse>(
        EnumLoyaltyEndpointType endpointType,
        TRequest request,
        CancellationToken ct = default)
        where TResponse : class
    {
        _logger.LogInformation("Loyalty ExecuteAsync => {EndpointType}", endpointType);

        if (!await IsLoyaltyEnabledAsync(ct))
        {
            _logger.LogInformation("Loyalty ExecuteAsync => Service disabled. Skipping {EndpointType}.", endpointType);
            return Result<TResponse>.Success(default!, "Loyalty service is disabled. Skipped.");
        }

        try
        {
            object? response = endpointType switch
            {
                EnumLoyaltyEndpointType.AwardPoints =>
                    await ExecuteAwardPointsAsync(request as LoyaltyAwardPointsRequestModel, ct),
                EnumLoyaltyEndpointType.GetBalance =>
                    await ExecuteGetBalanceAsync(request as LoyaltyBalanceRequestModel, ct),
                EnumLoyaltyEndpointType.GetActiveRewards =>
                    await ExecuteGetActiveRewardsAsync(request as LoyaltyRewardListRequestModel ?? new LoyaltyRewardListRequestModel(), ct),
                EnumLoyaltyEndpointType.ClaimReward =>
                    await ExecuteClaimRewardAsync(request as LoyaltyClaimRewardRequestModel, ct),
                _ => throw new ArgumentException("Invalid loyalty endpoint", nameof(endpointType))
            };

            if (response is Result<TResponse> directResult)
                return directResult;

            return response is TResponse typed
                ? Result<TResponse>.Success(typed, "Success")
                : Result<TResponse>.ValidationError("Invalid request or response type.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Loyalty ExecuteAsync => Failed for {EndpointType}", endpointType);
            return Result<TResponse>.SystemError($"Loyalty API error: {ex.Message}");
        }
    }

    private async Task<object> ExecuteAwardPointsAsync(LoyaltyAwardPointsRequestModel? request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ExternalUserId))
        {
            return Result<LoyaltyAwardPointsResponseModel>.Success(new LoyaltyAwardPointsResponseModel
            {
                IsSuccess = true,
                IsSkipped = true,
                Message = "Guest checkout — no ExternalUserId."
            }, "Guest checkout — no ExternalUserId.");
        }

        if (string.IsNullOrWhiteSpace(request.EventKey))
            request.EventKey = _options.CurrentValue.DefaultPurchaseEventKey;

        return await _loyaltyApiClient.AwardPointsAsync(request, ct);
    }

    private async Task<object> ExecuteGetActiveRewardsAsync(LoyaltyRewardListRequestModel request, CancellationToken ct)
    {
        var result = await _loyaltyApiClient.GetRewardListAsync(request, ct);
        int page = request.Page < 1 ? 1 : request.Page;
        int limit = request.Limit < 1 ? 6 : Math.Min(request.Limit, 50);

        int count = result.Rewards.Count;
        int totalPages = (int)Math.Ceiling(count / (double)limit);
        if (totalPages == 0) totalPages = 1;
        if (page > totalPages) page = totalPages;

        result.Rewards = result.Rewards.Skip((page - 1) * limit).Take(limit).ToList();
        result.Page = page;
        result.Limit = limit;
        result.Count = count;
        result.TotalPages = totalPages;
        return result;
    }

    private async Task<object> ExecuteGetBalanceAsync(LoyaltyBalanceRequestModel? request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ExternalUserId))
            return Result<LoyaltyBalanceResponseModel>.ValidationError("ExternalUserId is required.");

        return await _loyaltyApiClient.GetBalanceAsync(request, ct);
    }

    private async Task<object> ExecuteClaimRewardAsync(LoyaltyClaimRewardRequestModel? request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ExternalUserId) || string.IsNullOrWhiteSpace(request.RewardId))
            return Result<LoyaltyClaimRewardResponseModel>.ValidationError("ExternalUserId and RewardId are required.");

        return await _loyaltyApiClient.ClaimRewardAsync(request, ct);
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
