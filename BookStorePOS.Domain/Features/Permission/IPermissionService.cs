using System.Threading.Tasks;
using BookStorePOS.Shared.Models.RolePermission;

namespace BookStorePOS.Domain.Features.Permission;

public interface IPermissionService
{
    Task<PermissionListResponseModel> GetPermissionsAsync(PermissionListRequestModel? request = null);
}
