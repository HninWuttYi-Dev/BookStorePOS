using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using BookStorePOS.Shared.Models.Auth;
using BookStorePOS.Shared.Models.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using static System.Net.Mime.MediaTypeNames;

namespace BookStorePOS.CustomerApp.Controllers
{
    public class LoyaltyController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<LoyaltyController> _logger;

        public LoyaltyController(
            IHttpClientFactory httpClientFactory,
            ILogger<LoyaltyController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        private async Task<string?> GetOrRefreshCustomerTokenAsync()
        {
            var token = Request.Cookies["customer_token"];
            if (!string.IsNullOrEmpty(token))
                return token;

            var refreshToken = Request.Cookies["customer_refresh"];
            if (string.IsNullOrEmpty(refreshToken))
                return null;

            try
            {
                var client = _httpClientFactory.CreateClient("WebAPI");
                var json = JsonConvert.SerializeObject(new RefreshTokenRequestModel { RefreshToken = refreshToken });
                using var content = new StringContent(json, Encoding.UTF8, Application.Json);
                var httpResponse = await client.PostAsync("api/Auth/refresh", content);
                if (httpResponse.IsSuccessStatusCode)
                {
                    var model = JsonConvert.DeserializeObject<RefreshTokenResponseModel>(await httpResponse.Content.ReadAsStringAsync());
                    if (model != null && model.IsSuccess && !string.IsNullOrEmpty(model.Data?.AccessToken))
                    {
                        Response.Cookies.Append("customer_token", model.Data.AccessToken, new CookieOptions
                        {
                            HttpOnly = true,
                            SameSite = SameSiteMode.Lax,
                            Expires = DateTimeOffset.UtcNow.AddMinutes(15)
                        });
                        return model.Data.AccessToken;
                    }
                }
            }
            catch { }
            return null;
        }

        private async Task<(HttpClient Client, string? CustomerId)> CreateAuthorizedClientAsync()
        {
            var client = _httpClientFactory.CreateClient("WebAPI");
            var token = await GetOrRefreshCustomerTokenAsync();
            string? customerId = null;

            if (!string.IsNullOrEmpty(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                try
                {
                    var payload = token.Split('.')[1];
                    payload = payload.Replace('-', '+').Replace('_', '/');
                    payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                    var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                    var claims = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                    if (claims != null && claims.TryGetValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier", out var nameIdVal))
                        customerId = nameIdVal?.ToString();
                    else if (claims != null && claims.TryGetValue("nameid", out var idVal))
                        customerId = idVal?.ToString();
                    else if (claims != null && claims.TryGetValue("sub", out var subVal))
                        customerId = subVal?.ToString();
                }
                catch { }
            }

            return (client, customerId);
        }

        [HttpGet]
        [ActionName("Index")]
        public async Task<IActionResult> Index(int page = 1)
        {
            if (page < 1) page = 1;
            const int limit = 6;
            try
            {
                var (client, customerId) = await CreateAuthorizedClientAsync();
                if (string.IsNullOrEmpty(customerId))
                {
                    return Redirect("/Auth/Login?returnUrl=/Loyalty");
                }

                var balanceRes = await client.GetAsync($"api/loyalty/balance/{Uri.EscapeDataString(customerId)}");
                var balanceJson = await balanceRes.Content.ReadAsStringAsync();
                var balanceModel = JsonConvert.DeserializeObject<Result<LoyaltyBalanceResponseModel>>(balanceJson);

                var rewardsRes = await client.GetAsync($"api/loyalty/rewards?page={page}&limit={limit}");
                var rewardsJson = await rewardsRes.Content.ReadAsStringAsync();
                var rewardsModel = JsonConvert.DeserializeObject<Result<LoyaltyRewardListResponseModel>>(rewardsJson);

                bool isDisabled = (balanceModel?.Data?.IsSkipped ?? false) ||
                                  (balanceModel?.Data == null && (balanceModel?.Message?.Contains("disabled", StringComparison.OrdinalIgnoreCase) ?? false));

                ViewData["CustomerId"] = customerId;
                ViewData["CurrentBalance"] = balanceModel?.Data?.CurrentBalance ?? 0;
                ViewData["LifetimePoints"] = balanceModel?.Data?.LifetimePoints ?? 0;
                ViewData["IsSkipped"] = isDisabled;
                ViewData["Rewards"] = rewardsModel?.Data?.Rewards ?? new List<LoyaltyRewardItem>();
                ViewData["CurrentPage"] = rewardsModel?.Data?.Page > 0 ? rewardsModel.Data.Page : page;
                ViewData["TotalPages"] = rewardsModel?.Data?.TotalPages > 0 ? rewardsModel.Data.TotalPages : 1;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LoyaltyController.Index => Exception occurred");
                ViewData["CurrentBalance"] = 0;
                ViewData["LifetimePoints"] = 0;
                ViewData["Rewards"] = new List<LoyaltyRewardItem>();
                return View();
            }
        }

        [HttpPost]
        [ActionName("Claim")]
        public async Task<IActionResult> Claim([FromForm] string rewardId)
        {
            try
            {
                var (client, customerId) = await CreateAuthorizedClientAsync();
                if (string.IsNullOrEmpty(customerId))
                {
                    return Json(new { isSuccess = false, message = "Please sign in first." });
                }

                var requestModel = new LoyaltyClaimRewardRequestModel
                {
                    ExternalUserId = customerId,
                    RewardId = rewardId,
                    ReferenceId = $"claim-{customerId}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"
                };

                string json = JsonConvert.SerializeObject(requestModel);
                var content = new StringContent(json, Encoding.UTF8, Application.Json);
                var httpResponse = await client.PostAsync("api/loyalty/claim", content);
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<Result<LoyaltyClaimRewardResponseModel>>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to claim reward."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LoyaltyController.Claim => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }
    }
}
