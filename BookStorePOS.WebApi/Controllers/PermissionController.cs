using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using BookStorePOS.Domain.Features.Permission;
using BookStorePOS.Shared.Models.RolePermission;
using BookStorePOS.WebApi.Filters;

namespace BookStorePOS.WebApi.Controllers;

[ApiController]
[Route("api/permission")]
[Authorize]
public class PermissionController : BaseController
{
    private readonly IPermissionService _permissionService;
    private readonly ILogger<PermissionController> _logger;

    public PermissionController(
        IPermissionService permissionService,
        ILogger<PermissionController> logger)
    {
        _permissionService = permissionService;
        _logger = logger;
    }

    [HttpGet("")]
    [Permission("Role.View")]
    public async Task<IActionResult> GetPermissions([FromQuery] PermissionListRequestModel request)
    {
        _logger.LogInformation("GetPermissions => Fetching permissions");
        var response = await _permissionService.GetPermissionsAsync(request);
        return ExecuteResult(response);
    }
}
