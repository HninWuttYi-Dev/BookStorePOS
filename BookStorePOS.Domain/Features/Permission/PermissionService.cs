using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.Shared.Models.RolePermission;

namespace BookStorePOS.Domain.Features.Permission;

public class PermissionService : IPermissionService
{
    private readonly AppDbContext _db;
    private readonly ILogger<PermissionService> _logger;

    public PermissionService(AppDbContext db, ILogger<PermissionService> logger)
    {
        _db = db;
        _logger = logger;
    }

#region Get All Permissions
    public async Task<PermissionListResponseModel> GetPermissionsAsync(PermissionListRequestModel? request = null)
    {
        _logger.LogInformation("GetPermissionsAsync => Fetching permissions list");
        try
        {
            var pageNumber = request?.PageNumber ?? 1;
            var pageSize = (request != null && request.PageSize > 0) ? request.PageSize : 100;

            if (pageNumber < 1 || pageSize < 1 || ((long)pageNumber - 1) * pageSize > int.MaxValue)
            {
                return new PermissionListResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Page number and page size must be positive and within the supported range."
                };
            }

            var query = _db.TblPermissions.AsNoTracking().Where(p => !p.IsDeleted);
            var totalCount = await query.CountAsync();

            var permissions = await query
                .OrderBy(p => p.PermissionName)
                .ThenBy(p => p.PermissionId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new PermissionModel
                {
                    PermissionId = p.PermissionId,
                    PermissionName = p.PermissionName,
                    Description = p.Description
                })
                .ToListAsync();

            return new PermissionListResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Permissions retrieved successfully.",
                Data = permissions,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetPermissionsAsync => Error fetching permissions");
            return new PermissionListResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"Failed to retrieve permissions: {ex.Message}"
            };
        }
    }
#endregion
}
