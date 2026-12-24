using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace BookStorePOS.CustomerApp.Controllers
{
    public class NotificationController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(
            IHttpClientFactory httpClientFactory,
            ILogger<NotificationController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        private HttpClient CreateAuthorizedClient()
        {
            var client = _httpClientFactory.CreateClient("WebAPI");
            var token = Request.Cookies["customer_token"];
            if (!string.IsNullOrEmpty(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            return client;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> List(bool? isRead = null, int? cursor = null, int limit = 20)
        {
            try
            {
                var client = CreateAuthorizedClient();
                var isReadParam = isRead.HasValue ? $"isRead={isRead.Value}&" : "";
                var cursorParam = cursor.HasValue ? $"cursor={cursor.Value}&" : "";
                var httpResponse = await client.GetAsync($"api/notification?{isReadParam}{cursorParam}limit={limit}");
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationListResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to fetch notifications.",
                    data = response?.Data
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.List => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> UnreadCount()
        {
            try
            {
                var client = CreateAuthorizedClient();
                var httpResponse = await client.GetAsync("api/notification/unread-count");
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationUnreadCountResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    data = response?.Data ?? 0
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.UnreadCount => Exception occurred");
                return Json(new { isSuccess = false, data = 0 });
            }
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            try
            {
                var client = CreateAuthorizedClient();
                var httpResponse = await client.PatchAsync($"api/notification/{id}/read", null);
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationMarkReadResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to mark as read.",
                    data = response?.Data
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.MarkAsRead => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> MarkAllAsRead()
        {
            try
            {
                var client = CreateAuthorizedClient();
                var httpResponse = await client.PatchAsync("api/notification/read-all", null);
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationMarkAllReadResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to mark all as read.",
                    data = response?.Data ?? 0
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.MarkAllAsRead => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var client = CreateAuthorizedClient();
                var httpResponse = await client.DeleteAsync($"api/notification/{id}");
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationDeleteResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to delete notification."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.Delete => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ClearAll()
        {
            try
            {
                var client = CreateAuthorizedClient();
                var httpResponse = await client.DeleteAsync("api/notification/clear-all");
                var jsonString = await httpResponse.Content.ReadAsStringAsync();
                var response = JsonConvert.DeserializeObject<NotificationDeleteAllResponseModel>(jsonString);

                return Json(new
                {
                    isSuccess = response?.IsSuccess ?? false,
                    message = response?.Message ?? "Failed to clear notifications.",
                    data = response?.Data ?? 0
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationController.ClearAll => Exception occurred");
                return Json(new { isSuccess = false, message = ex.Message });
            }
        }
    }
}
