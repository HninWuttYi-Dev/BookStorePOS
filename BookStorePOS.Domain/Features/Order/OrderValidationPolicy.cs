using System.Collections.Generic;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.Order;

namespace BookStorePOS.Domain.Features.Order;

public sealed class OrderValidationPolicy
{
    public Result<OrderModel> ValidateCreatePosOrder(OrderCreateRequestModel request)
    {
        if (request.Items == null || request.Items.Count == 0)
            return Result<OrderModel>.ValidationError("Order must contain at least one item.");

        foreach (var item in request.Items)
        {
            if (item.BookEditionId <= 0)
                return Result<OrderModel>.ValidationError("Invalid BookEditionId in order items.");

            if (item.Quantity <= 0)
                return Result<OrderModel>.ValidationError("Item quantity must be greater than 0.");
        }

        return Result<OrderModel>.Success(default!);
    }

    public Result<OrderModel> ValidateCreateOnlineOrder(OnlineOrderCreateRequestModel request)
    {
        if (request.Items == null || request.Items.Count == 0)
            return Result<OrderModel>.ValidationError("Order must contain at least one item.");

        if (string.IsNullOrWhiteSpace(request.CustomerName))
            return Result<OrderModel>.ValidationError("Customer Name is required.");

        if (string.IsNullOrWhiteSpace(request.CustomerPhone))
            return Result<OrderModel>.ValidationError("Customer Phone is required.");

        if (string.IsNullOrWhiteSpace(request.ShippingAddress))
            return Result<OrderModel>.ValidationError("Shipping Address is required.");

        if (string.IsNullOrWhiteSpace(request.PaymentScreenshotUrl))
            return Result<OrderModel>.ValidationError("Payment screenshot is required.");

        foreach (var item in request.Items)
        {
            if (item.BookEditionId <= 0)
                return Result<OrderModel>.ValidationError("Invalid BookEditionId in order items.");

            if (item.Quantity <= 0)
                return Result<OrderModel>.ValidationError("Item quantity must be greater than 0.");
        }

        return Result<OrderModel>.Success(default!);
    }

    public Result<OrderModel> ValidateOrderItemsStock(
        IEnumerable<(int BookEditionId, int Quantity)> items,
        IReadOnlyDictionary<int, TblBookEdition> editionLookup,
        bool includeRequestedCountInError = false)
    {
        foreach (var (bookEditionId, quantity) in items)
        {
            if (!editionLookup.TryGetValue(bookEditionId, out var edition))
                return Result<OrderModel>.NotFound($"Book edition #{bookEditionId} not found.");

            if (edition.StockQuantity < quantity)
            {
                var bookTitle = edition.Book?.Title ?? $"BookEdition #{bookEditionId}";
                var message = includeRequestedCountInError
                    ? $"Insufficient stock for '{bookTitle}'. Available: {edition.StockQuantity}, Requested: {quantity}."
                    : $"Insufficient stock for '{bookTitle}'. Available: {edition.StockQuantity}.";

                return Result<OrderModel>.ValidationError(message);
            }
        }

        return Result<OrderModel>.Success(default!);
    }

    public Result<OrderModel> ValidateReviewOrderRequest(OrderReviewRequestModel request)
    {
        if (request.Decision != OrderReviewDecision.Confirm && request.Decision != OrderReviewDecision.Reject)
            return Result<OrderModel>.ValidationError("Review decision must be either Confirm or Reject.");

        if (request.Decision == OrderReviewDecision.Reject)
        {
            var note = request.Note?.Trim();
            if (string.IsNullOrWhiteSpace(note) || note.Length < 3)
                return Result<OrderModel>.ValidationError("A reject reason (at least 3 characters) is required when rejecting an order.");
        }

        return Result<OrderModel>.Success(default!);
    }

    public Result<OrderModel> ValidateReviewOrderState(TblOrder? order, OrderReviewDecision decision)
    {
        if (order is null)
            return Result<OrderModel>.NotFound("Order not found.");

        if (order.OrderStatus != (byte)OrderStatus.Pending)
        {
            var action = decision == OrderReviewDecision.Confirm ? "confirm" : "reject";
            return Result<OrderModel>.Conflict($"Cannot {action} order because its current status is '{(OrderStatus)order.OrderStatus}'. Only Pending orders can be reviewed.");
        }

        return Result<OrderModel>.Success(default!);
    }

    public Result<OrderModel> ValidateConfirmOrderItemsStock(
        IEnumerable<TblOrderItem> orderItems,
        IReadOnlyDictionary<int, TblBookEdition> editionLookup)
    {
        foreach (var item in orderItems)
        {
            if (!item.BookEditionId.HasValue || !editionLookup.TryGetValue(item.BookEditionId.Value, out var edition))
                return Result<OrderModel>.NotFound($"Book edition #{item.BookEditionId} not found or has been deleted.");

            if (edition.StockQuantity < item.Quantity)
            {
                var bookTitle = edition.Book?.Title ?? $"BookEdition #{item.BookEditionId}";
                return Result<OrderModel>.ValidationError($"Insufficient stock for '{bookTitle}'. Available: {edition.StockQuantity}, Required: {item.Quantity}.");
            }
        }

        return Result<OrderModel>.Success(default!);
    }
}
