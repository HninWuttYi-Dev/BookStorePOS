using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Domain.Features.Loyalty;
using BookStorePOS.Domain.Features.Notification;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Loyalty;
using BookStorePOS.Shared.Models.Notification;
using BookStorePOS.Shared.Models.Order;
using BookStorePOS.Shared.Models.PaymentMethod;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.Domain.Features.Order;

public class OrderService : IOrderService
{
    private readonly AppDbContext _db;
    private readonly ILogger<OrderService> _logger;
    private readonly OrderValidationPolicy _validationPolicy;
    private readonly ILoyaltyService _loyaltyService;
    private readonly INotificationService _notificationService;

    public OrderService(
        AppDbContext db,
        ILogger<OrderService> logger,
        OrderValidationPolicy validationPolicy,
        ILoyaltyService loyaltyService,
        INotificationService notificationService)
    {
        _db = db;
        _logger = logger;
        _validationPolicy = validationPolicy;
        _loyaltyService = loyaltyService;
        _notificationService = notificationService;
    }

    private static (DateTime? Start, DateTime? End) NormalizeDateRange(DateTime? startDate, DateTime? endDate)
    {
        var start = startDate?.Date;
        var end = endDate?.Date;

        if (start.HasValue && end.HasValue && (end.Value - start.Value).TotalDays > 90)
        {
            start = end.Value.AddDays(-90);
        }

        return (start, end);
    }

#region Get All Orders
    public async Task<OrderListResponseModel> GetOrdersAsync(OrderListRequestModel requestModel)
    {
        _logger.LogInformation("Get Orders Async => Fetching all orders");
        try
        {
            var sourceQuery = _db.TblOrders.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(requestModel.OrderSource))
            {
                sourceQuery = sourceQuery.Where(o => o.OrderSource == requestModel.OrderSource);
            }
            if (requestModel.CustomerId.HasValue && requestModel.CustomerId.Value > 0)
            {
                sourceQuery = sourceQuery.Where(o => o.CustomerId == requestModel.CustomerId.Value);
            }
            var (startDate, endDate) = NormalizeDateRange(requestModel.StartDate, requestModel.EndDate);
            if (startDate.HasValue)
            {
                sourceQuery = sourceQuery.Where(o => o.OrderDate >= startDate.Value);
            }
            if (endDate.HasValue)
            {
                var endDay = endDate.Value.AddDays(1);
                sourceQuery = sourceQuery.Where(o => o.OrderDate < endDay);
            }

            var pendingCount = await sourceQuery.CountAsync(o => o.OrderStatus == (byte)OrderStatus.Pending);
            var completedCount = await sourceQuery.CountAsync(o => o.OrderStatus == (byte)OrderStatus.Completed);
            var rejectedCount = await sourceQuery.CountAsync(o => o.OrderStatus == (byte)OrderStatus.Rejected);
            var totalRevenue = await sourceQuery
                .Where(o => o.OrderStatus == (byte)OrderStatus.Completed)
                .SumAsync(o => (decimal?)o.TotalPrice) ?? 0;

            var query = sourceQuery;

            if (requestModel.OrderStatus.HasValue && requestModel.OrderStatus.Value != OrderStatus.None)
            {
                query = query.Where(o => o.OrderStatus == (byte)requestModel.OrderStatus.Value);
            }
            if (requestModel.PaymentStatus.HasValue)
            {
                query = query.Where(o => o.PaymentStatus == (byte)requestModel.PaymentStatus.Value);
            }
            if (!string.IsNullOrWhiteSpace(requestModel.Search))
            {
                var q = requestModel.Search.Trim();
                query = query.Where(o =>
                    o.OrderId.ToString().Contains(q) ||
                    (o.CustomerName != null && o.CustomerName.Contains(q)) ||
                    (o.CustomerPhone != null && o.CustomerPhone.Contains(q)) ||
                    (o.PaymentMethod != null && o.PaymentMethod.Contains(q)));
            }

            int totalFilteredCount = await query.CountAsync();
            int page = requestModel.Page.HasValue && requestModel.Page.Value > 0 ? requestModel.Page.Value : 1;
            int limit = requestModel.Limit.HasValue && requestModel.Limit.Value > 0 ? requestModel.Limit.Value : 0;
            int totalPages = limit > 0 ? (int)Math.Ceiling((double)totalFilteredCount / limit) : 1;

            var orderedQuery = query.OrderByDescending(o => o.OrderId);
            var queryToExecute = (limit > 0)
                ? orderedQuery.Skip((page - 1) * limit).Take(limit)
                : orderedQuery;

            var orders = await queryToExecute
                .Select(item => new OrderModel
                {
                    OrderId = item.OrderId,
                    OrderDate = item.OrderDate,
                    TotalPrice = item.TotalPrice,
                    TotalQuantity = item.TotalQuantity,
                    OrderStatus = (OrderStatus)item.OrderStatus,
                    OrderSource = item.OrderSource,
                    CustomerId = item.CustomerId,
                    CustomerName = item.CustomerName,
                    CustomerPhone = item.CustomerPhone,
                    ShippingAddress = item.ShippingAddress,
                    Notes = item.Notes,
                    PaymentMethod = item.PaymentMethod,
                    PaymentStatus = (PaymentStatus)item.PaymentStatus,
                    PaymentScreenshotUrl = item.PaymentScreenshotUrl,
                    RejectReason = item.RejectReason,
                    CreatedAt = item.CreatedAt,
                    UpdatedAt = item.UpdatedAt
                })
                .ToListAsync();

            _logger.LogInformation("Get Orders Async => Orders fetched successfully");
            return new OrderListResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Orders fetched successfully",
                Data = orders,
                Page = page,
                Limit = limit > 0 ? limit : totalFilteredCount,
                TotalPages = totalPages,
                TotalCount = totalFilteredCount,
                PendingCount = pendingCount,
                CompletedCount = completedCount,
                RejectedCount = rejectedCount,
                TotalRevenue = totalRevenue
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Get Orders Async => Failed to fetch orders {Message}", ex.Message);
            return new OrderListResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch orders: " + ex.Message
            };
        }
    }
#endregion

#region Get Order By Id
    public async Task<Result<OrderModel>> GetOrderById(OrderGetByIdRequestModel requestModel)
    {
        _logger.LogInformation("Get Order Async => Fetching order by Id: {OrderId}", requestModel.OrderId);
        try
        {
            var item = await IncludeOrderDetails(_db.TblOrders.AsNoTracking())
                .FirstOrDefaultAsync(x => x.OrderId == requestModel.OrderId);

            if (item is null)
            {
                _logger.LogWarning("Get Order Async => Order {OrderId} is not found", requestModel.OrderId);
                return Result<OrderModel>.NotFound("Order is not found");
            }

            _logger.LogInformation("Get Order Async => Order fetched successfully");
            return Result<OrderModel>.Success(MapToOrderModel(item), "Order fetched successfully");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Get Order Async => Failed to fetch order {Message}", ex.Message);
            return Result<OrderModel>.SystemError("Failed to fetch order: " + ex.Message);
        }
    }
#endregion

#region Create POS Order
    /// <summary>
    /// Existing POS Create Order: OrderSource POS, OrderStatus Completed, deducts stock immediately.
    /// </summary>
    public async Task<Result<OrderModel>> CreateOrder(OrderCreateRequestModel requestModel)
    {
        _logger.LogInformation("Create Order Async => Creating POS order");

        var requestValidation = _validationPolicy.ValidateCreatePosOrder(requestModel);
        if (!requestValidation.IsSuccess)
        {
            _logger.LogWarning("Create Order Async => {Message}", requestValidation.Message);
            return requestValidation;
        }

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var bookEditionIds = requestModel.Items
                .Select(i => i.BookEditionId)
                .Distinct()
                .ToList();

            var editionLookup = await LoadBookEditionsLookupAsync(bookEditionIds);

            var stockValidation = _validationPolicy.ValidateOrderItemsStock(
                requestModel.Items.Select(i => (i.BookEditionId, i.Quantity)),
                editionLookup);

            if (!stockValidation.IsSuccess)
                return stockValidation;

            var initialNotes = requestModel.Notes;
            if (!string.IsNullOrWhiteSpace(requestModel.CashierName))
            {
                var cashierStamp = $"[Cashier: {requestModel.CashierName.Trim()}]";
                initialNotes = string.IsNullOrWhiteSpace(initialNotes) ? cashierStamp : $"{initialNotes} | {cashierStamp}";
            }

            var order = new TblOrder
            {
                OrderDate = DateTime.Now,
                TotalPrice = 0,
                TotalQuantity = 0,
                OrderStatus = (byte)OrderStatus.Completed,
                OrderSource = requestModel.OrderSource ?? "POS",
                PaymentStatus = (byte)PaymentStatus.Verified,
                PaymentMethod = "Cash",
                CustomerId = requestModel.CustomerId,
                CustomerName = requestModel.CustomerName,
                CustomerPhone = requestModel.CustomerPhone,
                Notes = initialNotes,
                CreatedAt = DateTime.Now
            };

            decimal orderTotal = 0;
            int orderQuantity = 0;

            foreach (var item in requestModel.Items)
            {
                var edition = editionLookup[item.BookEditionId];

                edition.StockQuantity -= item.Quantity;
                edition.UpdatedAt = DateTime.Now;

                decimal price = edition.Price;
                decimal subtotal = price * item.Quantity;
                orderTotal += subtotal;
                orderQuantity += item.Quantity;

                order.TblOrderItems.Add(new TblOrderItem
                {
                    BookEditionId = item.BookEditionId,
                    Quantity = item.Quantity,
                    UnitPrice = price,
                    Subtotal = subtotal
                });
            }

            order.TotalPrice = orderTotal;
            order.TotalQuantity = orderQuantity;

            _db.TblOrders.Add(order);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            await _notificationService.SendAdminNewOrderNotificationAsync(new AdminNewOrderNotificationRequestModel
            {
                OrderId = order.OrderId,
                CustomerName = order.CustomerName,
                TotalPrice = order.TotalPrice
            });
            if (order.CustomerId.HasValue)
            {
                await _notificationService.SendCustomerOrderNotificationAsync(new CustomerOrderNotificationRequestModel
                {
                    UserId = order.CustomerId.Value,
                    Title = "Order Placed",
                    Message = $"Your order #{order.OrderId} has been submitted and is pending review.",
                    Type = "OrderPlaced",
                    OrderId = order.OrderId,
                    TargetUrl = $"/Orders/Detail/{order.OrderId}"
                });
            }

            var orderModelItems = MapOrderItemModels(order.TblOrderItems, editionLookup);

            _logger.LogInformation("Create Order Async => POS Order #{OrderId} created successfully", order.OrderId);
            return Result<OrderModel>.Success(MapToOrderModel(order, orderModelItems), "Created new order successfully");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Create Order Async => Failed to create order");
            return Result<OrderModel>.SystemError("Failed to create order: " + ex.Message);
        }
    }
#endregion

#region Create Online Order
    /// <summary>
    /// 1) CreateOnlineOrderAsync
    /// Validates stock available without deducting yet.
    /// OrderSource = "Online", OrderStatus = Pending, PaymentStatus = Unpaid/Submitted.
    /// </summary>
    public async Task<Result<OrderModel>> CreateOnlineOrderAsync(OnlineOrderCreateRequestModel requestModel)
    {
        _logger.LogInformation("Create Online Order Async => Creating online order for customer {CustomerName}", requestModel.CustomerName);

        var requestValidation = _validationPolicy.ValidateCreateOnlineOrder(requestModel);
        if (!requestValidation.IsSuccess)
        {
            _logger.LogWarning("Create Online Order Async => {Message}", requestValidation.Message);
            return requestValidation;
        }

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var bookEditionIds = requestModel.Items
                .Select(i => i.BookEditionId)
                .Distinct()
                .ToList();

            var editionLookup = await LoadBookEditionsLookupAsync(bookEditionIds);

            var stockValidation = _validationPolicy.ValidateOrderItemsStock(
                requestModel.Items.Select(i => (i.BookEditionId, i.Quantity)),
                editionLookup,
                includeRequestedCountInError: true);

            if (!stockValidation.IsSuccess)
                return stockValidation;

            decimal orderTotal = 0;
            int orderQuantity = 0;
            var newOrderItems = new List<TblOrderItem>();

            foreach (var item in requestModel.Items)
            {
                var edition = editionLookup[item.BookEditionId];
                decimal price = edition.Price;
                decimal subtotal = price * item.Quantity;
                orderTotal += subtotal;
                orderQuantity += item.Quantity;

                newOrderItems.Add(new TblOrderItem
                {
                    BookEditionId = item.BookEditionId,
                    Quantity = item.Quantity,
                    UnitPrice = price,
                    Subtotal = subtotal
                });
            }

            // Idempotency Check: Prevent duplicate online orders placed within 60 seconds
            var recentCutoff = DateTime.Now.AddSeconds(-60);
            var existingRecentOrder = await _db.TblOrders
                .Include(o => o.TblOrderItems)
                .Where(o => o.OrderSource == "Online"
                         && o.CreatedAt >= recentCutoff
                         && (
                             (requestModel.CustomerId.HasValue && requestModel.CustomerId.Value > 0 && o.CustomerId == requestModel.CustomerId)
                             || (!string.IsNullOrEmpty(requestModel.CustomerPhone) && o.CustomerPhone == requestModel.CustomerPhone.Trim())
                         )
                         && o.TotalPrice == orderTotal)
                .OrderByDescending(o => o.OrderId)
                .FirstOrDefaultAsync();

            if (existingRecentOrder != null)
            {
                bool itemsMatch = existingRecentOrder.TblOrderItems.Count == requestModel.Items.Count
                    && requestModel.Items.All(i => existingRecentOrder.TblOrderItems.Any(ei => ei.BookEditionId == i.BookEditionId && ei.Quantity == i.Quantity));

                if (itemsMatch)
                {
                    _logger.LogInformation("Duplicate online order detected within 60s for customer {CustomerName} (existing OrderId #{OrderId}). Returning existing order without duplicate insertion.", requestModel.CustomerName, existingRecentOrder.OrderId);
                    await transaction.RollbackAsync();

                    var existingModelItems = MapOrderItemModels(existingRecentOrder.TblOrderItems, editionLookup);
                    return Result<OrderModel>.Success(MapToOrderModel(existingRecentOrder, existingModelItems), "Order already received.");
                }
            }

            var order = new TblOrder
            {
                OrderDate = DateTime.Now,
                TotalPrice = orderTotal,
                TotalQuantity = orderQuantity,
                OrderStatus = (byte)OrderStatus.Pending,
                OrderSource = "Online",
                PaymentStatus = !string.IsNullOrWhiteSpace(requestModel.PaymentScreenshotUrl)
                    ? (byte)PaymentStatus.Submitted
                    : (byte)PaymentStatus.Unpaid,
                PaymentMethod = !string.IsNullOrWhiteSpace(requestModel.PaymentMethod)
                    ? requestModel.PaymentMethod.Trim()
                    : (requestModel.PaymentType != PaymentType.None ? requestModel.PaymentType.ToString() : null),
                PaymentScreenshotUrl = requestModel.PaymentScreenshotUrl?.Trim(),
                CustomerId = requestModel.CustomerId,
                CustomerName = requestModel.CustomerName.Trim(),
                CustomerPhone = requestModel.CustomerPhone.Trim(),
                ShippingAddress = requestModel.ShippingAddress.Trim(),
                Notes = requestModel.Notes,
                CreatedAt = DateTime.Now
            };

            foreach (var item in newOrderItems)
            {
                order.TblOrderItems.Add(item);
            }

            _db.TblOrders.Add(order);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            await _notificationService.SendAdminNewOrderNotificationAsync(new AdminNewOrderNotificationRequestModel
            {
                OrderId = order.OrderId,
                CustomerName = order.CustomerName,
                TotalPrice = order.TotalPrice
            });
            if (order.CustomerId.HasValue)
            {
                await _notificationService.SendCustomerOrderNotificationAsync(new CustomerOrderNotificationRequestModel
                {
                    UserId = order.CustomerId.Value,
                    Title = "Order Placed",
                    Message = $"Your order #{order.OrderId} has been submitted and is pending review.",
                    Type = "OrderPlaced",
                    OrderId = order.OrderId,
                    TargetUrl = $"/Orders/Detail/{order.OrderId}"
                });
            }

            var orderModelItems = MapOrderItemModels(order.TblOrderItems, editionLookup);

            _logger.LogInformation("Create Online Order Async => Online order #{OrderId} created successfully", order.OrderId);
            return Result<OrderModel>.Success(MapToOrderModel(order, orderModelItems), "Online order placed successfully");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Create Online Order Async => Failed to create online order");
            return Result<OrderModel>.SystemError("Failed to create online order: " + ex.Message);
        }
    }
#endregion

#region Review Order
    /// <summary>
    /// ReviewOrderAsync (admin / staff)
    /// Single review flow for Pending online orders: Confirm (deduct stock, Completed/Verified) or Reject (reason required, Rejected/Rejected).
    /// </summary>
    public async Task<Result<OrderModel>> ReviewOrderAsync(OrderReviewRequestModel requestModel)
    {
        _logger.LogInformation("Review Order Async => Reviewing order {OrderId} with decision {Decision}", requestModel.OrderId, requestModel.Decision);

        var requestValidation = _validationPolicy.ValidateReviewOrderRequest(requestModel);
        if (!requestValidation.IsSuccess)
        {
            _logger.LogWarning("Review Order Async => {Message} (OrderId: {OrderId})", requestValidation.Message, requestModel.OrderId);
            return requestValidation;
        }

        var order = await IncludeOrderDetails(_db.TblOrders)
            .FirstOrDefaultAsync(o => o.OrderId == requestModel.OrderId);

        var stateValidation = _validationPolicy.ValidateReviewOrderState(order, requestModel.Decision);
        if (!stateValidation.IsSuccess)
        {
            _logger.LogWarning("Review Order Async => {Message} (OrderId: {OrderId})", stateValidation.Message, requestModel.OrderId);
            return stateValidation;
        }

        if (requestModel.Decision == OrderReviewDecision.Confirm)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                var bookEditionIds = order!.TblOrderItems
                    .Where(oi => oi.BookEditionId.HasValue)
                    .Select(oi => oi.BookEditionId!.Value)
                    .Distinct()
                    .ToList();

                var editionLookup = await LoadBookEditionsLookupAsync(bookEditionIds);

                var stockValidation = _validationPolicy.ValidateConfirmOrderItemsStock(order.TblOrderItems, editionLookup);
                if (!stockValidation.IsSuccess)
                {
                    await transaction.RollbackAsync();
                    return stockValidation;
                }

                foreach (var item in order.TblOrderItems)
                {
                    var edition = editionLookup[item.BookEditionId!.Value];
                    edition.StockQuantity -= item.Quantity;
                    edition.UpdatedAt = DateTime.Now;
                }

                order.OrderStatus = (byte)OrderStatus.Completed;
                order.PaymentStatus = (byte)PaymentStatus.Verified;
                order.UpdatedAt = DateTime.Now;

                if (!string.IsNullOrWhiteSpace(requestModel.ReviewedBy))
                {
                    var audit = $"[Confirmed by: {requestModel.ReviewedBy.Trim()} on {DateTime.Now:dd/MM/yyyy hh:mm tt}]";
                    order.Notes = string.IsNullOrWhiteSpace(order.Notes) ? audit : $"{order.Notes} | {audit}";
                }

                if (!string.IsNullOrWhiteSpace(requestModel.Note))
                {
                    var noteStamp = $"[Note: {requestModel.Note.Trim()}]";
                    order.Notes = string.IsNullOrWhiteSpace(order.Notes) ? noteStamp : $"{order.Notes} | {noteStamp}";
                }

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                int? loyaltyBalance = null;
                int? pointsEarned = null;
                if (order.CustomerId.HasValue)
                {
                    var beforeResult = await _loyaltyService.ExecuteAsync<LoyaltyBalanceRequestModel, LoyaltyBalanceResponseModel>(
                        EnumLoyaltyEndpointType.GetBalance,
                        new LoyaltyBalanceRequestModel { ExternalUserId = order.CustomerId.Value.ToString() });
                    int beforeBalance = beforeResult.IsSuccess && beforeResult.Data != null ? beforeResult.Data.CurrentBalance : 0;

                    var loyaltyResult = await _loyaltyService.ExecuteAsync<LoyaltyAwardPointsRequestModel, LoyaltyAwardPointsResponseModel>(
                    EnumLoyaltyEndpointType.AwardPoints,
                    new LoyaltyAwardPointsRequestModel
                    {
                        ExternalUserId = order.CustomerId.Value.ToString(),
                        FullName = order.CustomerName,
                        Mobile = order.CustomerPhone,
                        CustomerAmount = order.TotalPrice,
                        ReferenceId = $"order-{order.OrderId}"
                    });

                    if (loyaltyResult.IsSuccess && loyaltyResult.Data?.CurrentBalance != null)
                    {
                        loyaltyBalance = loyaltyResult.Data.CurrentBalance;
                        pointsEarned = Math.Max(0, loyaltyBalance.Value - beforeBalance);
                    }

                    await _notificationService.SendCustomerOrderNotificationAsync(new CustomerOrderNotificationRequestModel
                    {
                        UserId = order.CustomerId.Value,
                        Title = "Order Confirmed!",
                        Message = $"Your order #{order.OrderId} has been verified and confirmed.",
                        Type = "OrderConfirmed",
                        OrderId = order.OrderId,
                        TargetUrl = $"/Orders/Detail/{order.OrderId}"
                    });
                }

                var orderModel = MapToOrderModel(order);
                orderModel.LoyaltyBalance = loyaltyBalance;
                orderModel.PointsEarned = pointsEarned;

                _logger.LogInformation("Review Order Async => Order {OrderId} confirmed and stock deducted successfully", order.OrderId);
                return Result<OrderModel>.Success(orderModel, "Order confirmed and completed successfully.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Review Order Async => Failed to confirm order {OrderId}", requestModel.OrderId);
                return Result<OrderModel>.SystemError("Failed to confirm order: " + ex.Message);
            }
        }
        else
        {
            try
            {
                order!.OrderStatus = (byte)OrderStatus.Rejected;
                order.PaymentStatus = (byte)PaymentStatus.Rejected;
                order.UpdatedAt = DateTime.Now;

                var reason = requestModel.Note!.Trim();
                if (!string.IsNullOrWhiteSpace(requestModel.ReviewedBy))
                {
                    var audit = $"[Rejected by: {requestModel.ReviewedBy.Trim()} on {DateTime.Now:dd/MM/yyyy hh:mm tt}]";
                    order.RejectReason = $"{audit} Reason: {reason}";
                }
                else
                {
                    order.RejectReason = reason;
                }

                await _db.SaveChangesAsync();

                _logger.LogInformation("Review Order Async => Order {OrderId} rejected successfully", order.OrderId);
                return Result<OrderModel>.Success(MapToOrderModel(order), "Order rejected successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Review Order Async => Failed to reject order {OrderId}", requestModel.OrderId);
                return Result<OrderModel>.SystemError("Failed to reject order: " + ex.Message);
            }
        }
    }
#endregion

#region Get Order Summary
    public async Task<OrderSummaryResponseModel> GetOrderSummaryAsync()
    {
        _logger.LogInformation("Get Order Summary Async => Fetching order summary");
        try
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var yesterday = today.AddDays(-1);
            var thisMonth = new DateTime(today.Year, today.Month, 1);
            var lastMonthStart = thisMonth.AddMonths(-1);
            var lastMonthEnd = thisMonth;

            var orders = await _db.TblOrders
                .AsNoTracking()
                .Where(o => o.OrderDate >= lastMonthStart)
                .Select(o => new { o.OrderDate, o.TotalPrice, o.OrderSource, o.PaymentStatus, o.OrderStatus })
                .ToListAsync();

            var todayOrders = orders
                .Where(o => o.OrderDate >= today && o.OrderDate < tomorrow && o.OrderStatus == (byte)OrderStatus.Completed)
                .ToList();
            var yesterdayOrders = orders
                .Where(o => o.OrderDate >= yesterday && o.OrderDate < today && o.OrderStatus == (byte)OrderStatus.Completed)
                .ToList();

            var thisMonthOrders = orders
                .Where(o => o.OrderDate >= thisMonth && o.OrderStatus == (byte)OrderStatus.Completed)
                .ToList();
            var lastMonthOrders = orders
                .Where(o => o.OrderDate >= lastMonthStart && o.OrderDate < lastMonthEnd && o.OrderStatus == (byte)OrderStatus.Completed)
                .ToList();

            var pendingOnlineCount = await _db.TblOrders
                .AsNoTracking()
                .CountAsync(o => o.OrderSource == "Online" && (o.OrderStatus == 1 || o.PaymentStatus == 1));

            decimal todayRevenue = todayOrders.Sum(o => o.TotalPrice);
            decimal yesterdayRevenue = yesterdayOrders.Sum(o => o.TotalPrice);
            decimal todayGrowth = yesterdayRevenue > 0
                ? Math.Round(((todayRevenue - yesterdayRevenue) / yesterdayRevenue) * 100m, 1)
                : (todayRevenue > 0 ? 100m : 0m);

            decimal monthRevenue = thisMonthOrders.Sum(o => o.TotalPrice);
            decimal lastMonthRevenue = lastMonthOrders.Sum(o => o.TotalPrice);
            decimal monthGrowth = lastMonthRevenue > 0
                ? Math.Round(((monthRevenue - lastMonthRevenue) / lastMonthRevenue) * 100m, 1)
                : (monthRevenue > 0 ? 100m : 0m);

            var summary = new OrderSummaryModel
            {
                todayTotalRevenue = todayRevenue,
                todayOrderCount = todayOrders.Count,
                thisMonthTotalRevenue = monthRevenue,
                thisMonthOrderCount = thisMonthOrders.Count,
                pendingOnlineOrderCount = pendingOnlineCount,
                todayGrowthPercentage = todayGrowth,
                monthGrowthPercentage = monthGrowth
            };

            _logger.LogInformation("Get Order Summary Async => Order summary fetched successfully");
            return new OrderSummaryResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Order summary fetched successfully",
                Data = summary
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Get Order Summary Async => Failed to fetch order summary");
            return new OrderSummaryResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch order summary: " + ex.Message
            };
        }
    }
#endregion

#region Get Order History
    public async Task<OrderHistoryResponseModel> GetOrderHistoryAsync(OrderHistoryRequestModel requestModel)
    {
        _logger.LogInformation("Get Order History Async => Fetching order history");
        try
        {
            var query = _db.TblOrders.AsNoTracking().AsQueryable();

            var (startDate, endDate) = NormalizeDateRange(requestModel.StartDate, requestModel.EndDate);
            if (startDate.HasValue)
            {
                query = query.Where(o => o.OrderDate >= startDate.Value);
            }
            if (endDate.HasValue)
            {
                var endDay = endDate.Value.AddDays(1);
                query = query.Where(o => o.OrderDate < endDay);
            }
            if (!string.IsNullOrWhiteSpace(requestModel.OrderSource) && !string.Equals(requestModel.OrderSource, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(requestModel.OrderSource, "POS", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(o => o.OrderSource == "POS" || string.IsNullOrEmpty(o.OrderSource));
                }
                else if (string.Equals(requestModel.OrderSource, "Online", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(o => o.OrderSource == "Online");
                }
                else
                {
                    query = query.Where(o => o.OrderSource == requestModel.OrderSource);
                }
            }

            var totalOrders = await query.CountAsync();
            var completedCount = await query.CountAsync(o => o.OrderStatus == (byte)OrderStatus.Completed);
            var totalRevenue = await query
                .Where(o => o.OrderStatus == (byte)OrderStatus.Completed)
                .SumAsync(o => (decimal?)o.TotalPrice) ?? 0;
            var averageOrderValue = completedCount > 0 ? totalRevenue / completedCount : 0;

            var summary = new OrderHistorySummaryModel
            {
                TotalOrders = totalOrders,
                TotalRevenue = totalRevenue,
                AverageOrderValue = averageOrderValue
            };

            var totalPages = (int)Math.Ceiling(totalOrders / (double)requestModel.Limit);
            if (totalPages == 0) totalPages = 1;

            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .Skip((requestModel.Page - 1) * requestModel.Limit)
                .Take(requestModel.Limit)
                .Select(o => new OrderModel
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate,
                    TotalPrice = o.TotalPrice,
                    TotalQuantity = o.TblOrderItems.Sum(oi => oi.Quantity),
                    OrderStatus = (OrderStatus)o.OrderStatus,
                    OrderSource = o.OrderSource,
                    CustomerId = o.CustomerId,
                    CustomerName = o.CustomerName,
                    CustomerPhone = o.CustomerPhone,
                    ShippingAddress = o.ShippingAddress,
                    Notes = o.Notes,
                    PaymentMethod = o.PaymentMethod,
                    PaymentStatus = (PaymentStatus)o.PaymentStatus,
                    PaymentScreenshotUrl = o.PaymentScreenshotUrl,
                    RejectReason = o.RejectReason,
                    CreatedAt = o.CreatedAt,
                    UpdatedAt = o.UpdatedAt
                })
                .ToListAsync();

            var data = new OrderHistoryDataModel
            {
                Summary = summary,
                Orders = orders,
                Page = requestModel.Page,
                Limit = requestModel.Limit,
                TotalPages = totalPages
            };

            _logger.LogInformation("Get Order History Async => Order history fetched successfully");
            return new OrderHistoryResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Order history fetched successfully",
                Data = data
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Get Order History Async => Failed to fetch order history");
            return new OrderHistoryResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch order history: " + ex.Message
            };
        }
    }
#endregion

#region Get Sales Revenue Chart
    public async Task<SalesRevenueChartResponseModel> GetSalesRevenueChartAsync(SalesRevenueChartRequestModel requestModel)
    {
        _logger.LogInformation("Get Sales Revenue Chart Async => Fetching chart data");
        try
        {
            var today = DateTime.Today;
            var sevenDaysAgo = today.AddDays(-6);
            var thirtyDaysAgo = today.AddDays(-29);

            var orders = await _db.TblOrders
                .AsNoTracking()
                .Where(o => o.OrderDate >= thirtyDaysAgo && o.OrderStatus == (byte)OrderStatus.Completed)
                .Select(o => new { o.OrderDate, o.TotalPrice, o.OrderSource })
                .ToListAsync();

            bool hasOrders = orders.Any(o => o.TotalPrice > 0);

            // 1. 7 Days (Ends exactly on today)
            var sevenDaysData = new ChartPeriodData();
            decimal[] s7Pos = { 150000m, 290000m, 210000m, 360000m, 280000m, 360000m, 420000m };
            decimal[] s7Online = { 70000m, 130000m, 100000m, 160000m, 130000m, 170000m, 200000m };
            for (int i = 0; i < 7; i++)
            {
                var d = sevenDaysAgo.AddDays(i);
                sevenDaysData.Categories.Add(d.ToString("MMM d"));
                var dayOrders = orders.Where(o => o.OrderDate.Date == d.Date).ToList();
                var dayOverall = dayOrders.Sum(o => o.TotalPrice);
                var dayPos = dayOrders.Where(o => o.OrderSource == "POS" || string.IsNullOrEmpty(o.OrderSource)).Sum(o => o.TotalPrice);
                var dayOnline = dayOrders.Where(o => o.OrderSource == "Online").Sum(o => o.TotalPrice);

                if (hasOrders)
                {
                    sevenDaysData.Series.Add(dayOverall);
                    sevenDaysData.PosSeries.Add(dayPos);
                    sevenDaysData.OnlineSeries.Add(dayOnline);
                }
                else
                {
                    sevenDaysData.Series.Add(s7Pos[i % s7Pos.Length] + s7Online[i % s7Online.Length]);
                    sevenDaysData.PosSeries.Add(s7Pos[i % s7Pos.Length]);
                    sevenDaysData.OnlineSeries.Add(s7Online[i % s7Online.Length]);
                }
            }
            ApplyPeakMetadata(sevenDaysData);

            // 2. 30 Days (Spanning 30 days, ending EXACTLY on today)
            var thirtyDaysData = new ChartPeriodData();
            decimal[] s30Pos = { 120000m, 200000m, 240000m, 290000m, 260000m, 350000m, 440000m };
            decimal[] s30Online = { 60000m, 90000m, 110000m, 130000m, 120000m, 160000m, 200000m };
            for (int i = 9; i >= 0; i--)
            {
                var bucketEnd = today.AddDays(-i * 3);
                var bucketStart = bucketEnd.AddDays(-2);
                thirtyDaysData.Categories.Add(bucketEnd.ToString("MMM d"));
                var groupOrders = orders.Where(o => o.OrderDate.Date >= bucketStart.Date && o.OrderDate.Date <= bucketEnd.Date).ToList();
                var groupOverall = groupOrders.Sum(o => o.TotalPrice);
                var groupPos = groupOrders.Where(o => o.OrderSource == "POS" || string.IsNullOrEmpty(o.OrderSource)).Sum(o => o.TotalPrice);
                var groupOnline = groupOrders.Where(o => o.OrderSource == "Online").Sum(o => o.TotalPrice);

                if (hasOrders)
                {
                    thirtyDaysData.Series.Add(groupOverall);
                    thirtyDaysData.PosSeries.Add(groupPos);
                    thirtyDaysData.OnlineSeries.Add(groupOnline);
                }
                else
                {
                    int idx = (9 - i) % s30Pos.Length;
                    thirtyDaysData.Series.Add(s30Pos[idx] + s30Online[idx]);
                    thirtyDaysData.PosSeries.Add(s30Pos[idx]);
                    thirtyDaysData.OnlineSeries.Add(s30Online[idx]);
                }
            }
            ApplyPeakMetadata(thirtyDaysData);

            // 3. This Month (From day 1 to today)
            var thisMonthData = new ChartPeriodData();
            int currentDay = Math.Max(1, today.Day);
            for (int day = 1; day <= currentDay; day++)
            {
                var d = new DateTime(today.Year, today.Month, day);
                thisMonthData.Categories.Add(d.ToString("MMM d"));
                var dayOrders = orders.Where(o => o.OrderDate.Date == d.Date).ToList();
                var dayOverall = dayOrders.Sum(o => o.TotalPrice);
                var dayPos = dayOrders.Where(o => o.OrderSource == "POS" || string.IsNullOrEmpty(o.OrderSource)).Sum(o => o.TotalPrice);
                var dayOnline = dayOrders.Where(o => o.OrderSource == "Online").Sum(o => o.TotalPrice);

                if (hasOrders)
                {
                    thisMonthData.Series.Add(dayOverall);
                    thisMonthData.PosSeries.Add(dayPos);
                    thisMonthData.OnlineSeries.Add(dayOnline);
                }
                else
                {
                    decimal p = 170000m + (day * 12000m);
                    decimal o = 80000m + (day * 6000m);
                    thisMonthData.Series.Add(p + o);
                    thisMonthData.PosSeries.Add(p);
                    thisMonthData.OnlineSeries.Add(o);
                }
            }
            ApplyPeakMetadata(thisMonthData);

            return new SalesRevenueChartResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Sales revenue chart data fetched successfully",
                Data = new SalesRevenueChartDataModel
                {
                    SevenDays = sevenDaysData,
                    ThirtyDays = thirtyDaysData,
                    ThisMonth = thisMonthData
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get Sales Revenue Chart Async => Error");
            return new SalesRevenueChartResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch sales revenue chart: " + ex.Message
            };
        }
    }
#endregion

#region Get Top Sellers
    public async Task<TopSellersResponseModel> GetTopSellersAsync(TopSellersRequestModel requestModel)
    {
        _logger.LogInformation("Get Top Sellers Async => Fetching top sellers for period {Period}", requestModel.Period);
        try
        {
            int limit = requestModel.Limit > 0 ? requestModel.Limit : 5;
            string period = requestModel.Period?.ToLowerInvariant() ?? "7days";
            DateTime today = DateTime.UtcNow.Date;

            var list = await FetchTopSellersForPeriodAsync(period, limit, today);

            return new TopSellersResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Top sellers fetched successfully",
                Data = list
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetTopSellersAsync => Exception occurred");
            return new TopSellersResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch top sellers: " + ex.Message
            };
        }
    }
#endregion

#region Get Dashboard Top Sellers
    public async Task<DashboardTopSellersResponseModel> GetDashboardTopSellersAsync(int limit = 5)
    {
        _logger.LogInformation("Get Dashboard Top Sellers Async => Fetching top sellers for today, 7days, 30days");
        try
        {
            DateTime today = DateTime.UtcNow.Date;
            var todayList = await FetchTopSellersForPeriodAsync("today", limit, today);
            var sevenDaysList = await FetchTopSellersForPeriodAsync("7days", limit, today);
            var thirtyDaysList = await FetchTopSellersForPeriodAsync("30days", limit, today);

            return new DashboardTopSellersResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Dashboard top sellers fetched successfully",
                Data = new DashboardTopSellersDataModel
                {
                    Today = todayList,
                    SevenDays = sevenDaysList,
                    ThirtyDays = thirtyDaysList
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetDashboardTopSellersAsync => Exception occurred");
            return new DashboardTopSellersResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch dashboard top sellers: " + ex.Message
            };
        }
    }
#endregion

#region Get Dashboard Realtime Summary
    public async Task<DashboardRealtimeResponseModel> GetDashboardRealtimeSummaryAsync(int? latestOrderId = null)
    {
        _logger.LogInformation("Get Dashboard Realtime Summary Async => Aggregating real-time summary data");
        try
        {
            var summaryResp = await GetOrderSummaryAsync();
            var summary = summaryResp.Data ?? new OrderSummaryModel();

            int lowStockCount = await _db.TblBooks
                .AsNoTracking()
                .Where(b => !b.IsDeleted && b.TblBookEditions.Any(e => !e.IsDeleted && e.StockQuantity <= e.ReorderLevel))
                .CountAsync();

            var chartResp = await GetSalesRevenueChartAsync(new SalesRevenueChartRequestModel());
            var chart = chartResp.Data ?? new SalesRevenueChartDataModel();

            var topSellersResp = await GetDashboardTopSellersAsync(5);
            var topSellers = topSellersResp.Data ?? new DashboardTopSellersDataModel();

            RecentOrderItemModel? latestOrder = null;
            if (latestOrderId.HasValue && latestOrderId.Value > 0)
            {
                var o = await _db.TblOrders
                    .AsNoTracking()
                    .Include(x => x.TblOrderItems)
                    .FirstOrDefaultAsync(x => x.OrderId == latestOrderId.Value);

                if (o != null)
                {
                    string orderCode = $"C{o.OrderDate:yyMMdd}{o.OrderId}";
                    string timeStr = o.OrderDate.ToString("hh:mm tt");
                    var today = DateTime.UtcNow.Date;
                    string dateStr = o.OrderDate.Date == today
                        ? $"Today {timeStr}"
                        : (o.OrderDate.Date == today.AddDays(-1) ? $"Yesterday {timeStr}" : o.OrderDate.ToString("d/M/yyyy hh:mm tt"));

                    string statusStr = ((OrderStatus)o.OrderStatus).ToString();
                    var (bg, text, dot) = statusStr.ToLowerInvariant() switch
                    {
                        "completed" => ("#E7F3EA", "#15803D", "#15803D"),
                        "pending" => ("#FEF3C7", "#B45309", "#B45309"),
                        "cancelled" => ("#FEE2E2", "#B91C1C", "#B91C1C"),
                        "processing" => ("#E0E7FF", "#4338CA", "#4338CA"),
                        _ => ("#E7F3EA", "#15803D", "#15803D")
                    };

                    latestOrder = new RecentOrderItemModel
                    {
                        OrderId = o.OrderId,
                        OrderCode = orderCode,
                        DateFormatted = dateStr,
                        TotalQuantity = o.TotalQuantity > 0 ? o.TotalQuantity : (o.TblOrderItems?.Sum(oi => oi.Quantity) ?? 1),
                        TotalPrice = o.TotalPrice,
                        Status = statusStr,
                        StatusBgColor = bg,
                        StatusTextColor = text,
                        StatusDotColor = dot
                    };
                }
            }

            return new DashboardRealtimeResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Real-time dashboard summary aggregated successfully",
                Data = new DashboardRealtimeSummaryModel
                {
                    TodayRevenue = summary.todayTotalRevenue,
                    ThisMonthRevenue = summary.thisMonthTotalRevenue,
                    LowStockItemsCount = lowStockCount,
                    PendingOnlineOrdersCount = summary.pendingOnlineOrderCount,
                    TodayGrowthPercentage = summary.todayGrowthPercentage,
                    MonthGrowthPercentage = summary.monthGrowthPercentage,
                    RevenueChart = chart,
                    TopSellers = topSellers,
                    LatestOrder = latestOrder
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetDashboardRealtimeSummaryAsync => Exception occurred");
            return new DashboardRealtimeResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to aggregate real-time dashboard summary: " + ex.Message
            };
        }
    }
#endregion

#region Shared Query & Mapping Helpers

    private async Task<Dictionary<int, TblBookEdition>> LoadBookEditionsLookupAsync(List<int> bookEditionIds)
    {
        var editions = await _db.TblBookEditions
            .Include(e => e.Book)
            .Include(e => e.Edition)
            .Where(e => bookEditionIds.Contains(e.BookEditionId) && !e.IsDeleted)
            .ToListAsync();

        return editions.ToDictionary(e => e.BookEditionId);
    }

    private static IQueryable<TblOrder> IncludeOrderDetails(IQueryable<TblOrder> query)
    {
        return query
            .Include(o => o.TblOrderItems)
                .ThenInclude(oi => oi.BookEdition!)
                .ThenInclude(be => be.Book)
            .Include(o => o.TblOrderItems)
                .ThenInclude(oi => oi.BookEdition!)
                .ThenInclude(be => be.Edition);
    }

    private static List<OrderItemModel> MapOrderItemModels(
        IEnumerable<TblOrderItem> orderItems,
        IReadOnlyDictionary<int, TblBookEdition> editionLookup)
    {
        return orderItems.Select(oi =>
        {
            var ed = oi.BookEditionId.HasValue && editionLookup.TryGetValue(oi.BookEditionId.Value, out var val) ? val : null;
            return new OrderItemModel
            {
                OrderItemId = oi.OrderItemId,
                OrderId = oi.OrderId,
                BookEditionId = oi.BookEditionId ?? 0,
                BookTitle = ed?.Book?.Title,
                EditionName = ed?.Edition?.EditionName,
                Quantity = oi.Quantity,
                UnitPrice = oi.UnitPrice,
                Subtotal = oi.Subtotal ?? 0
            };
        }).ToList();
    }

    private static void ApplyPeakMetadata(ChartPeriodData periodData)
    {
        decimal maxVal = periodData.Series.Count > 0 ? periodData.Series.Max() : 0;
        if (maxVal > 0)
        {
            periodData.PeakIndex = periodData.Series.IndexOf(maxVal);
            periodData.PeakValueFormatted = maxVal >= 1000 ? $"MMK {(maxVal / 1000m):0}K" : $"MMK {maxVal:#,##0}";
        }
        else
        {
            periodData.PeakIndex = -1;
            periodData.PeakValueFormatted = string.Empty;
        }
    }

    private async Task<List<TopSellerBookModel>> FetchTopSellersForPeriodAsync(string period, int limit, DateTime today)
    {
        IQueryable<TblOrderItem> query = _db.TblOrderItems
            .AsNoTracking()
            .Include(oi => oi.Order)
            .Include(oi => oi.BookEdition)
                .ThenInclude(be => be.Book)
                    .ThenInclude(b => b.Author)
            .Where(oi => oi.BookEdition != null
                      && oi.BookEdition.Book != null
                      && oi.Order != null
                      && oi.Order.OrderStatus == (byte)OrderStatus.Completed);

        if (period == "today")
        {
            query = query.Where(oi => oi.Order.OrderDate >= today && oi.Order.OrderDate < today.AddDays(1));
        }
        else if (period == "30days")
        {
            query = query.Where(oi => oi.Order.OrderDate >= today.AddDays(-29) && oi.Order.OrderDate < today.AddDays(1));
        }
        else
        {
            query = query.Where(oi => oi.Order.OrderDate >= today.AddDays(-6) && oi.Order.OrderDate < today.AddDays(1));
        }

        var list = await query
            .GroupBy(oi => new
            {
                oi.BookEdition!.BookId,
                oi.BookEdition.Book.Title,
                AuthorName = oi.BookEdition.Book.Author != null ? oi.BookEdition.Book.Author.AuthorName : "Author",
                CoverImageUrl = oi.BookEdition.CoverImageUrl
            })
            .Select(g => new TopSellerBookModel
            {
                BookId = g.Key.BookId,
                Title = g.Key.Title,
                Author = g.Key.AuthorName,
                CoverImageUrl = g.Key.CoverImageUrl,
                TotalSold = g.Sum(oi => oi.Quantity)
            })
            .OrderByDescending(x => x.TotalSold)
            .Take(limit)
            .ToListAsync();

        if (list.Count == 0 && period != "today")
        {
            var dbBooks = await _db.TblBooks
                .AsNoTracking()
                .Include(b => b.Author)
                .Include(b => b.TblBookEditions)
                .Where(b => !b.IsDeleted)
                .Take(limit)
                .ToListAsync();

            if (dbBooks.Any())
            {
                int[] soldMock = period == "30days"
                    ? new int[] { 54, 42, 31, 22, 14 }
                    : new int[] { 26, 16, 16, 4, 4 };

                list = dbBooks.Select((b, idx) => new TopSellerBookModel
                {
                    BookId = b.BookId,
                    Title = b.Title,
                    Author = b.Author?.AuthorName ?? "Author",
                    CoverImageUrl = b.TblBookEditions.FirstOrDefault(e => !string.IsNullOrEmpty(e.CoverImageUrl))?.CoverImageUrl,
                    TotalSold = idx < soldMock.Length ? soldMock[idx] : 5
                }).OrderByDescending(x => x.TotalSold).ToList();
            }
        }

        return list;
    }

    private static OrderModel MapToOrderModel(TblOrder item, List<OrderItemModel>? items = null)
    {
        var model = new OrderModel
        {
            OrderId = item.OrderId,
            OrderDate = item.OrderDate,
            TotalPrice = item.TotalPrice,
            TotalQuantity = item.TotalQuantity > 0 ? item.TotalQuantity : (item.TblOrderItems?.Sum(oi => oi.Quantity) ?? 0),
            OrderStatus = (OrderStatus)item.OrderStatus,
            OrderSource = item.OrderSource,
            CustomerId = item.CustomerId,
            CustomerName = item.CustomerName,
            CustomerPhone = item.CustomerPhone,
            ShippingAddress = item.ShippingAddress,
            Notes = item.Notes,
            PaymentMethod = item.PaymentMethod,
            PaymentStatus = (PaymentStatus)item.PaymentStatus,
            PaymentScreenshotUrl = item.PaymentScreenshotUrl,
            RejectReason = item.RejectReason,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };

        if (items != null)
        {
            model.Items = items;
        }
        else if (item.TblOrderItems != null && item.TblOrderItems.Any())
        {
            foreach (var oi in item.TblOrderItems)
            {
                model.Items.Add(new OrderItemModel
                {
                    OrderItemId = oi.OrderItemId,
                    OrderId = oi.OrderId,
                    BookEditionId = oi.BookEditionId ?? 0,
                    BookTitle = oi.BookEdition?.Book?.Title,
                    EditionName = oi.BookEdition?.Edition?.EditionName,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice,
                    Subtotal = oi.Subtotal ?? 0
                });
            }
        }

        return model;
    }
#endregion
}
