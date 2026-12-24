using System.Security.Claims;
using BookStorePOS.Domain.Features.Notification;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Notification;
using BookStorePOS.WebApi.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.WebApi.Controllers;

[Route("api/[controller]")]
[Authorize]
public class NotificationController : BaseController
{
    private readonly INotificationService _notificationService;
    private readonly ILogger<NotificationController> _logger;

    public NotificationController(
        INotificationService notificationService,
        ILogger<NotificationController> logger)
    {
        _notificationService = notificationService;
        _logger = logger;
    }

    private bool TryGetCurrentUserId(out int userId)
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId) && userId > 0;
    }

    [HttpGet]
    [Permission("Notification.View")]
    public async Task<IActionResult> GetNotificationsAsync([FromQuery] NotificationListRequestModel requestModel)
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<NotificationListDataModel>.Unauthorized("Invalid user token."));

            requestModel.UserId = userId;
            var response = await _notificationService.GetNotificationsAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetNotificationsAsync => Exception occurred");
            return ExecuteResult(Result<NotificationListDataModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("unread-count")]
    [Permission("Notification.View")]
    public async Task<IActionResult> GetUnreadCountAsync()
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<int>.Unauthorized("Invalid user token."));

            var response = await _notificationService.GetUnreadCountAsync(
                new NotificationUnreadCountRequestModel { UserId = userId });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetUnreadCountAsync => Exception occurred");
            return ExecuteResult(Result<int>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPatch("{id}/read")]
    [Permission("Notification.Update")]
    public async Task<IActionResult> MarkAsReadAsync(int id)
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<NotificationItemModel>.Unauthorized("Invalid user token."));

            var response = await _notificationService.MarkAsReadAsync(
                new NotificationMarkReadRequestModel { UserId = userId, NotificationId = id });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MarkAsReadAsync => Exception occurred");
            return ExecuteResult(Result<NotificationItemModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPatch("read-all")]
    [Permission("Notification.Update")]
    public async Task<IActionResult> MarkAllAsReadAsync()
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<int>.Unauthorized("Invalid user token."));

            var response = await _notificationService.MarkAllAsReadAsync(
                new NotificationMarkAllReadRequestModel { UserId = userId });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MarkAllAsReadAsync => Exception occurred");
            return ExecuteResult(Result<int>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpDelete("{id}")]
    [Permission("Notification.Delete")]
    public async Task<IActionResult> DeleteAsync(int id)
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<bool>.Unauthorized("Invalid user token."));

            var response = await _notificationService.DeleteAsync(
                new NotificationDeleteRequestModel { UserId = userId, NotificationId = id });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteAsync => Exception occurred");
            return ExecuteResult(Result<bool>.SystemError("Internal Server Error: " + ex.Message));
        }
    }
    [HttpPost]
    public async Task<IActionResult> DeleteAllAsync()
    {
        try
        {
            if (!TryGetCurrentUserId(out int userId))
                return ExecuteResult(Result<int>.Unauthorized("Invalid user token."));

            var response = await _notificationService.DeleteAllAsync(
                new NotificationDeleteAllRequestModel { UserId = userId });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteAllAsync => Exception occurred");
            return ExecuteResult(Result<int>.SystemError("Internal Server Error: " + ex.Message));
        }
    }
}
