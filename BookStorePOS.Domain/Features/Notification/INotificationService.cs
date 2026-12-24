using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Notification;

namespace BookStorePOS.Domain.Features.Notification;

public interface INotificationService
{
    Task<Result<NotificationListDataModel>> GetNotificationsAsync(NotificationListRequestModel requestModel);
    Task<Result<int>> GetUnreadCountAsync(NotificationUnreadCountRequestModel requestModel);
    Task<Result<NotificationItemModel>> MarkAsReadAsync(NotificationMarkReadRequestModel requestModel);
    Task<Result<int>> MarkAllAsReadAsync(NotificationMarkAllReadRequestModel requestModel);
    Task<Result<bool>> DeleteAsync(NotificationDeleteRequestModel requestModel);
    Task<Result<int>> DeleteAllAsync(NotificationDeleteAllRequestModel requestModel);
    Task<Result<bool>> SendCustomerOrderNotificationAsync(CustomerOrderNotificationRequestModel requestModel);
    Task<Result<bool>> SendAdminNewOrderNotificationAsync(AdminNewOrderNotificationRequestModel requestModel);
}
