using System.Text;
using BookStorePOS.Shared.Models.Loyalty;
using Newtonsoft.Json;

namespace BookStorePOS.Domain.Clients;

public class LoyaltyApiClient
{
    private readonly HttpClient _httpClient;

    public LoyaltyApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<LoyaltyAwardPointsResponseModel> AwardPointsAsync(
        LoyaltyAwardPointsRequestModel requestModel,
        CancellationToken ct = default)
    {
        string json = JsonConvert.SerializeObject(requestModel);
        using var stringContent = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("events/process", stringContent, ct);
        var jsonResponse = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Loyalty API failed ({(int)response.StatusCode}): {jsonResponse}",
                null,
                response.StatusCode);
        }

        var result = JsonConvert.DeserializeObject<LoyaltyAwardPointsResponseModel>(jsonResponse)
                     ?? new LoyaltyAwardPointsResponseModel();
        result.IsSuccess = true;
        result.Message = "Points awarded successfully";
        return result;
    }

    public async Task<LoyaltyBalanceResponseModel> GetBalanceAsync(
        LoyaltyBalanceRequestModel requestModel,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"accounts/lookup/{Uri.EscapeDataString(requestModel.ExternalUserId)}", ct);
        string content = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Loyalty API failed ({(int)response.StatusCode}): {content}",
                null,
                response.StatusCode);
        }

        var result = JsonConvert.DeserializeObject<LoyaltyBalanceResponseModel>(content)
                     ?? new LoyaltyBalanceResponseModel();
        result.IsSuccess = true;
        result.Message = "Balance fetched successfully";
        return result;
    }

    public async Task<LoyaltyClaimRewardResponseModel> ClaimRewardAsync(
        LoyaltyClaimRewardRequestModel requestModel,
        CancellationToken ct = default)
    {
        string json = JsonConvert.SerializeObject(requestModel);
        using var stringContent = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync("redemption/claim", stringContent, ct);
        var jsonResponse = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Loyalty API failed ({(int)response.StatusCode}): {jsonResponse}",
                null,
                response.StatusCode);
        }

        var result = JsonConvert.DeserializeObject<LoyaltyClaimRewardResponseModel>(jsonResponse)
                     ?? new LoyaltyClaimRewardResponseModel();
        result.IsSuccess = true;
        result.Message = "Reward claimed successfully";
        return result;
    }

    public async Task<LoyaltyRewardListResponseModel> GetRewardListAsync(
        LoyaltyRewardListRequestModel requestModel,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync("rewards/active", ct);
        string content = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Loyalty API failed ({(int)response.StatusCode}): {content}",
                null,
                response.StatusCode);
        }

        var rewards = JsonConvert.DeserializeObject<List<LoyaltyRewardItem>>(content) ?? new();
        return new LoyaltyRewardListResponseModel
        {
            IsSuccess = true,
            Message = "Active rewards fetched successfully",
            Rewards = rewards
        };
    }
}
