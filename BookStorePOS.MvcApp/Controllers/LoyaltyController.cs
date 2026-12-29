using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using BookStorePOS.Shared.Models.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using static System.Net.Mime.MediaTypeNames;

namespace BookStorePOS.MvcApp.Controllers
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

        [HttpGet]
        [ActionName("Index")]
        public async Task<IActionResult> Index()
        {
            try
            {
                var client = _httpClientFactory.CreateClient("WebAPI");
                var httpResponse = await client.GetAsync("api/loyalty/settings");
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<Result<LoyaltySettingResponseModel>>(jsonString);

                ViewData["IsEnabled"] = response?.Data?.IsEnabled ?? false;
                ViewData["UpdatedAt"] = response?.Data?.UpdatedAt;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LoyaltyController.Index => Exception occurred");
                ViewData["IsEnabled"] = false;
                return View();
            }
        }

        [HttpPost]
        [ActionName("UpdateSetting")]
        public async Task<IActionResult> UpdateSetting([FromForm] bool isEnabled)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("WebAPI");
                var requestModel = new LoyaltySettingUpdateRequestModel { IsEnabled = isEnabled };
                string json = JsonConvert.SerializeObject(requestModel);
                var content = new StringContent(json, Encoding.UTF8, Application.Json);

                var httpResponse = await client.PatchAsync("api/loyalty/settings", content);
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<Result<LoyaltySettingResponseModel>>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to update loyalty setting.",
                    data = response?.Data
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LoyaltyController.UpdateSetting => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }
    }
}
