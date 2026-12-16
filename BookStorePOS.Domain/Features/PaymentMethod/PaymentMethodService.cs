using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.PaymentMethod;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.Domain.Features.PaymentMethod;

public class PaymentMethodService : IPaymentMethodService
{
    private readonly AppDbContext _db;
    private readonly ILogger<PaymentMethodService> _logger;

    public PaymentMethodService(AppDbContext db, ILogger<PaymentMethodService> logger)
    {
        _db = db;
        _logger = logger;
    }

#region Get All Payment Methods
    public async Task<PaymentMethodListResponseModel> GetPaymentMethodsAsync(PaymentMethodListRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("PaymentMethodService => Fetching payment methods");
            var query = _db.TblPaymentMethods.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(requestModel.Search))
            {
                var s = requestModel.Search.Trim();
                query = query.Where(p => p.PaymentName.Contains(s) || p.PaymentCode.Contains(s));
            }

            if (requestModel.IsActive.HasValue)
            {
                query = query.Where(p => p.IsActive == requestModel.IsActive.Value);
            }

            var list = await query
                .OrderBy(p => p.DisplayOrder)
                .ThenBy(p => p.PaymentMethodId)
                .Select(p => MapToModel(p))
                .ToListAsync();

            return new PaymentMethodListResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Payment methods fetched successfully.",
                Data = list,
                Count = list.Count
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PaymentMethodService => Failed to fetch payment methods");
            return new PaymentMethodListResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to fetch payment methods: " + ex.Message
            };
        }
    }
#endregion

#region Get Active Payment Methods
    public async Task<PaymentMethodActiveListResponseModel> GetActivePaymentMethodsAsync(PaymentMethodActiveListRequestModel requestModel)
    {
        var listResult = await GetPaymentMethodsAsync(new PaymentMethodListRequestModel { IsActive = true });
        return new PaymentMethodActiveListResponseModel
        {
            IsSuccess = listResult.IsSuccess,
            Type = listResult.Type,
            Message = listResult.IsSuccess ? "Active payment methods fetched successfully." : listResult.Message,
            Data = listResult.Data
        };
    }
#endregion

#region Get Payment Method By Id
    public async Task<PaymentMethodByIdResponseModel> GetPaymentMethodByIdAsync(PaymentMethodByIdRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("PaymentMethodService => Fetching payment method #{Id}", requestModel.PaymentMethodId);
            var item = await _db.TblPaymentMethods
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PaymentMethodId == requestModel.PaymentMethodId);

            if (item == null)
            {
                return new PaymentMethodByIdResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.NotFound,
                    Message = "Payment method not found."
                };
            }

            return new PaymentMethodByIdResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Payment method fetched successfully.",
                Data = MapToModel(item)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PaymentMethodService => Failed to fetch payment method #{Id}", requestModel.PaymentMethodId);
            return new PaymentMethodByIdResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Internal Server Error: " + ex.Message
            };
        }
    }
#endregion

#region Create Payment Method
    public async Task<PaymentMethodCreateResponseModel> CreatePaymentMethodAsync(PaymentMethodCreateRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("PaymentMethodService => Creating payment method {PaymentCode}", requestModel.PaymentCode);

            var rawCode = requestModel.PaymentCode?.Trim() ?? string.Empty;
            var rawName = requestModel.PaymentName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return new PaymentMethodCreateResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "PaymentCode is required."
                };
            }

            if (string.IsNullOrWhiteSpace(rawName))
            {
                return new PaymentMethodCreateResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "PaymentName is required."
                };
            }

            var code = NormalizePaymentCode(rawCode);
            var name = FormatDisplayName(rawName, code);
            var compressedCode = code.Replace(" ", "").ToLower();

            bool codeExists = await _db.TblPaymentMethods
                .AnyAsync(p => p.PaymentCode.Replace(" ", "").ToLower() == compressedCode);

            if (codeExists)
            {
                return new PaymentMethodCreateResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Conflict,
                    Message = $"Payment method with code '{code}' already exists."
                };
            }

            bool isCod = IsCodCode(code);

            var entity = new TblPaymentMethod
            {
                PaymentCode = code,
                PaymentName = name,
                AccountName = isCod ? null : requestModel.AccountName?.Trim(),
                AccountNumber = isCod ? null : requestModel.AccountNumber?.Trim(),
                Description = requestModel.Description?.Trim(),
                IsSlipRequired = isCod ? false : (requestModel.IsSlipRequired ?? true),
                IsActive = requestModel.IsActive,
                DisplayOrder = requestModel.DisplayOrder,
                BadgeCode = requestModel.BadgeCode?.Trim(),
                BadgeBg = requestModel.BadgeBg?.Trim(),
                CreatedAt = DateTime.Now
            };

            _db.TblPaymentMethods.Add(entity);
            await _db.SaveChangesAsync();

            return new PaymentMethodCreateResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = $"{entity.PaymentName} created successfully.",
                Data = MapToModel(entity)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PaymentMethodService => Failed to create payment method");
            return new PaymentMethodCreateResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to create payment method: " + ex.Message
            };
        }
    }
#endregion

#region Update Payment Method
    public async Task<PaymentMethodPatchResponseModel> UpdatePaymentMethodAsync(PaymentMethodPatchRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("PaymentMethodService => Updating payment method #{Id}", requestModel.PaymentMethodId);
            var item = await _db.TblPaymentMethods
                .FirstOrDefaultAsync(p => p.PaymentMethodId == requestModel.PaymentMethodId);

            if (item == null)
            {
                return new PaymentMethodPatchResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.NotFound,
                    Message = "Payment method not found."
                };
            }

            if (requestModel.AccountName != null)
                item.AccountName = requestModel.AccountName.Trim();

            if (requestModel.AccountNumber != null)
                item.AccountNumber = requestModel.AccountNumber.Trim();

            if (requestModel.Description != null)
                item.Description = requestModel.Description.Trim();

            if (requestModel.IsActive.HasValue)
                item.IsActive = requestModel.IsActive.Value;

            if (requestModel.IsSlipRequired.HasValue)
                item.IsSlipRequired = requestModel.IsSlipRequired.Value;

            if (requestModel.DisplayOrder.HasValue)
                item.DisplayOrder = requestModel.DisplayOrder.Value;

            if (requestModel.BadgeCode != null)
                item.BadgeCode = requestModel.BadgeCode.Trim();

            if (requestModel.BadgeBg != null)
                item.BadgeBg = requestModel.BadgeBg.Trim();

            if (IsCodCode(item.PaymentCode))
            {
                item.IsSlipRequired = false;
                item.AccountName = null;
                item.AccountNumber = null;
            }

            item.UpdatedAt = DateTime.Now;
            await _db.SaveChangesAsync();

            return new PaymentMethodPatchResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = $"{item.PaymentName} updated successfully.",
                Data = MapToModel(item)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PaymentMethodService => Failed to update payment method #{Id}", requestModel.PaymentMethodId);
            return new PaymentMethodPatchResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to update payment method: " + ex.Message
            };
        }
    }
#endregion

#region Delete (Soft Disable) Payment Method
    public async Task<PaymentMethodDeleteResponseModel> DeletePaymentMethodAsync(PaymentMethodDeleteRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("PaymentMethodService => Disabling payment method #{Id}", requestModel.PaymentMethodId);
            var item = await _db.TblPaymentMethods
                .FirstOrDefaultAsync(p => p.PaymentMethodId == requestModel.PaymentMethodId);

            if (item == null)
            {
                return new PaymentMethodDeleteResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.NotFound,
                    Message = "Payment method not found."
                };
            }

            if (!item.IsActive)
            {
                return new PaymentMethodDeleteResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Conflict,
                    Message = $"{item.PaymentName} is already disabled."
                };
            }

            item.IsActive = false;
            if (IsCodCode(item.PaymentCode))
            {
                item.IsSlipRequired = false;
                item.AccountName = null;
                item.AccountNumber = null;
            }

            item.UpdatedAt = DateTime.Now;
            await _db.SaveChangesAsync();

            return new PaymentMethodDeleteResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = $"{item.PaymentName} has been disabled.",
                Data = MapToModel(item)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PaymentMethodService => Failed to disable payment method #{Id}", requestModel.PaymentMethodId);
            return new PaymentMethodDeleteResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = "Failed to disable payment method: " + ex.Message
            };
        }
    }
#endregion

#region Helpers
    private static bool IsCodCode(string? code)
    {
        var key = (code ?? string.Empty).Replace(" ", "").Trim().ToLowerInvariant();
        return key is "cashondelivery" or "cod" or "cash";
    }

    private static string NormalizePaymentCode(string rawCode)
    {
        var key = rawCode.Replace(" ", "").Trim().ToLowerInvariant();
        return key switch
        {
            "kbzpay" or "kpay" or "kp" => "KBZPay",
            "wavepay" or "wave" or "wp" => "WavePay",
            "ayapay" or "aya" => "AYAPay",
            "uabpay" or "uab" => "UABPay",
            "cbpay" or "cb" => "CBPay",
            "cashondelivery" or "cod" or "cash" => "CashOnDelivery",
            _ => rawCode.Replace(" ", "").Trim()
        };
    }

    private static string FormatDisplayName(string rawName, string normalizedCode)
    {
        var key = rawName.Replace(" ", "").Trim().ToLowerInvariant();
        return key switch
        {
            "kbzpay" or "kpay" or "kp" => "KBZ Pay",
            "wavepay" or "wave" or "wp" => "Wave Pay",
            "ayapay" or "aya" => "AYA Pay",
            "uabpay" or "uab" => "UAB Pay",
            "cbpay" or "cb" => "CB Pay",
            "cashondelivery" or "cod" or "cash" => "Cash on Delivery",
            _ => rawName.Trim() == rawName.Trim().ToLowerInvariant()
                ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(rawName.Trim())
                : rawName.Trim()
        };
    }

    private static PaymentMethodModel MapToModel(TblPaymentMethod p) => new()
    {
        PaymentMethodId = p.PaymentMethodId,
        PaymentCode = p.PaymentCode,
        PaymentName = p.PaymentName,
        AccountName = p.AccountName,
        AccountNumber = p.AccountNumber,
        BadgeCode = p.BadgeCode,
        BadgeBg = p.BadgeBg,
        Description = p.Description,
        IsSlipRequired = p.IsSlipRequired,
        IsActive = p.IsActive,
        DisplayOrder = p.DisplayOrder,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt
    };
#endregion
}
