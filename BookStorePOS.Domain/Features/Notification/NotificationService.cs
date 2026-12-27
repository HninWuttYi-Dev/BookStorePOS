using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Notification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.Domain.Features.Notification;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(AppDbContext db, ILogger<NotificationService> logger)
    {
        _db = db;
        _logger = logger;
    }

#region Get Notifications
    public async Task<Result<NotificationListDataModel>> GetNotificationsAsync(NotificationListRequestModel requestModel)
    {
        _logger.LogInformation("Get Notifications Async => Fetching notifications for User {UserId}", requestModel.UserId);
        try
        {
            int limit = requestModel.Limit < 1 ? 20 : Math.Min(requestModel.Limit, 100);

            var baseQuery = _db.TblNotifications
                .AsNoTracking()
                .Where(n => n.UserId == requestModel.UserId && !n.IsDeleted);

            var unreadCount = await baseQuery.CountAsync(n => !n.IsRead);

            if (requestModel.IsRead.HasValue)
            {
                baseQuery = baseQuery.Where(n => n.IsRead == requestModel.IsRead.Value);
            }

            if (requestModel.Cursor.HasValue)
            {
                baseQuery = baseQuery.Where(n => n.NotificationId < requestModel.Cursor.Value);
            }

            var items = await baseQuery
                .OrderByDescending(n => n.NotificationId)
                .Take(limit + 1)
                .Select(n => new NotificationItemModel
                {
                    NotificationId = n.NotificationId,
                    UserId = n.UserId,
                    Title = n.Title,
                    Message = n.Message,
                    Type = n.Type,
                    OrderId = n.OrderId,
                    TargetUrl = n.TargetUrl,
                    IsRead = n.IsRead,
                    CreatedAt = n.CreatedAt,
                    ReadAt = n.ReadAt
                })
                .ToListAsync();

            bool hasNextPage = items.Count > limit;
            if (hasNextPage)
            {
                items.RemoveAt(items.Count - 1);
            }

            int? nextCursor = hasNextPage && items.Count > 0 ? items[^1].NotificationId : null;

            return Result<NotificationListDataModel>.Success(new NotificationListDataModel
            {
                Items = items,
                NextCursor = nextCursor,
                HasNextPage = hasNextPage,
                UnreadCount = unreadCount
            }, "Notifications fetched successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Notifications Async => Failed for User {UserId}", requestModel.UserId);
            return Result<NotificationListDataModel>.SystemError("Failed to fetch notifications: " + ex.Message);
        }
    }
#endregion

#region Get Unread Count
    public async Task<Result<int>> GetUnreadCountAsync(NotificationUnreadCountRequestModel requestModel)
    {
        try
        {
            var count = await _db.TblNotifications
                .AsNoTracking()
                .CountAsync(n => n.UserId == requestModel.UserId && !n.IsDeleted && !n.IsRead);

            return Result<int>.Success(count, "Unread count fetched successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Unread Count Async => Failed for User {UserId}", requestModel.UserId);
            return Result<int>.SystemError("Failed to fetch unread count: " + ex.Message);
        }
    }
#endregion

#region Mark As Read
    public async Task<Result<NotificationItemModel>> MarkAsReadAsync(NotificationMarkReadRequestModel requestModel)
    {
        try
        {
            var item = await _db.TblNotifications
                .FirstOrDefaultAsync(n => n.NotificationId == requestModel.NotificationId && n.UserId == requestModel.UserId && !n.IsDeleted);

            if (item is null)
            {
                return Result<NotificationItemModel>.NotFound("Notification not found.");
            }

            if (!item.IsRead)
            {
                item.IsRead = true;
                item.ReadAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }

            return Result<NotificationItemModel>.Success(new NotificationItemModel
            {
                NotificationId = item.NotificationId,
                UserId = item.UserId,
                Title = item.Title,
                Message = item.Message,
                Type = item.Type,
                OrderId = item.OrderId,
                TargetUrl = item.TargetUrl,
                IsRead = item.IsRead,
                CreatedAt = item.CreatedAt,
                ReadAt = item.ReadAt
            }, "Notification marked as read.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Mark As Read Async => Failed for Notification {NotificationId}", requestModel.NotificationId);
            return Result<NotificationItemModel>.SystemError("Failed to mark notification as read: " + ex.Message);
        }
    }
#endregion

#region Mark All As Read
    public async Task<Result<int>> MarkAllAsReadAsync(NotificationMarkAllReadRequestModel requestModel)
    {
        try
        {
            var now = DateTime.UtcNow;
            var updated = await _db.TblNotifications
                .Where(n => n.UserId == requestModel.UserId && !n.IsDeleted && !n.IsRead)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(n => n.IsRead, true)
                    .SetProperty(n => n.ReadAt, now));

            return Result<int>.Success(updated, "All notifications marked as read.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Mark All As Read Async => Failed for User {UserId}", requestModel.UserId);
            return Result<int>.SystemError("Failed to mark all notifications as read: " + ex.Message);
        }
    }
#endregion

#region Delete Notification
    public async Task<Result<bool>> DeleteAsync(NotificationDeleteRequestModel requestModel)
    {
        try
        {
            var item = await _db.TblNotifications
                .FirstOrDefaultAsync(n => n.NotificationId == requestModel.NotificationId && n.UserId == requestModel.UserId && !n.IsDeleted);

            if (item is null)
            {
                return Result<bool>.NotFound("Notification not found.");
            }

            item.IsDeleted = true;
            await _db.SaveChangesAsync();

            return Result<bool>.Success(true, "Notification deleted successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete Notification Async => Failed for Notification {NotificationId}", requestModel.NotificationId);
            return Result<bool>.SystemError("Failed to delete notification: " + ex.Message);
        }
    }

    public async Task<Result<int>> DeleteAllAsync(NotificationDeleteAllRequestModel requestModel)
    {
        try
        {
            var deleted = await _db.TblNotifications
                .Where(n => n.UserId == requestModel.UserId && !n.IsDeleted)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsDeleted, true));

            return Result<int>.Success(deleted, "All notifications cleared.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Delete All Notifications Async => Failed for User {UserId}", requestModel.UserId);
            return Result<int>.SystemError("Failed to clear notifications: " + ex.Message);
        }
    }
#endregion

#region Send Order Notifications
    public async Task<Result<bool>> SendCustomerOrderNotificationAsync(CustomerOrderNotificationRequestModel requestModel)
    {
        try
        {
            _db.TblNotifications.Add(new TblNotification
            {
                UserId = requestModel.UserId,
                Title = requestModel.Title,
                Message = requestModel.Message,
                Type = requestModel.Type,
                OrderId = requestModel.OrderId,
                TargetUrl = requestModel.TargetUrl,
                IsRead = false,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return Result<bool>.Success(true, "Customer notification sent.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SendCustomerOrderNotificationAsync => Failed for User {UserId}", requestModel.UserId);
            return Result<bool>.SystemError("Failed to send customer notification: " + ex.Message);
        }
    }

    public async Task<Result<bool>> SendAdminNewOrderNotificationAsync(AdminNewOrderNotificationRequestModel requestModel)
    {
        try
        {
            var adminUserIds = await _db.TblUsers
                .AsNoTracking()
                .Where(u => !u.IsDeleted && u.Role != null &&
                            (u.Role.RoleName == "Admin" || u.Role.RoleName == "Staff"))
                .Select(u => u.UserId)
                .ToListAsync();

            if (adminUserIds.Count == 0)
                return Result<bool>.Success(true, "No admin/staff users to notify.");

            var now = DateTime.UtcNow;
            var name = string.IsNullOrWhiteSpace(requestModel.CustomerName) ? "Customer" : requestModel.CustomerName;
            foreach (var adminId in adminUserIds)
            {
                _db.TblNotifications.Add(new TblNotification
                {
                    UserId = adminId,
                    Title = "New Online Order",
                    Message = $"{name} placed order #{requestModel.OrderId} ({requestModel.TotalPrice:N0} MMK).",
                    Type = "OrderPlaced",
                    OrderId = requestModel.OrderId,
                    TargetUrl = $"/OnlineOrders?openOrderId={requestModel.OrderId}",
                    IsRead = false,
                    IsDeleted = false,
                    CreatedAt = now
                });
            }

            await _db.SaveChangesAsync();
            return Result<bool>.Success(true, "Admin notifications sent.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SendAdminNewOrderNotificationAsync => Failed for Order {OrderId}", requestModel.OrderId);
            return Result<bool>.SystemError("Failed to send admin notifications: " + ex.Message);
        }
    }
#endregion
}
