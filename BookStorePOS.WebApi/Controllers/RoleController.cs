using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using BookStorePOS.Domain.Features.Role;
using BookStorePOS.Shared.Models.RolePermission;
using BookStorePOS.WebApi.Filters;

namespace BookStorePOS.WebApi.Controllers;

[ApiController]
[Route("api/role")]
[Authorize]
public class RoleController : BaseController
{
    private readonly IRoleService _roleService;
    private readonly ILogger<RoleController> _logger;

    public RoleController(
        IRoleService roleService,
        ILogger<RoleController> logger)
    {
        _roleService = roleService;
        _logger = logger;
    }

    [HttpGet("")]
    [Permission("Role.View")]
    public async Task<IActionResult> GetRoles([FromQuery] RoleListRequestModel request)
    {
        _logger.LogInformation("GetRoles => Fetching roles");
        var response = await _roleService.GetRolesAsync(request);
        return ExecuteResult(response);
    }

    [HttpGet("{id:int}")]
    [Permission("Role.View")]
    public async Task<IActionResult> GetRoleById(int id)
    {
        _logger.LogInformation("GetRoleById => Fetching role id: {RoleId}", id);
        var response = await _roleService.GetRoleByIdAsync(id);
        return ExecuteResult(response);
    }

    [HttpPost("")]
    [Permission("Role.Create")]
    public async Task<IActionResult> CreateRole([FromBody] RoleCreateRequestModel request)
    {
        _logger.LogInformation("CreateRole => Creating role: {RoleName}", request.RoleName);
        var response = await _roleService.CreateRoleAsync(request);
        return ExecuteResult(response);
    }

    [HttpPut("{id:int}")]
    [Permission("Role.Update")]
    public async Task<IActionResult> UpdateRole(int id, [FromBody] RoleUpdateRequestModel request)
    {
        _logger.LogInformation("UpdateRole => Updating role id: {RoleId}", id);
        request.RoleId = id;
        var response = await _roleService.UpdateRoleAsync(request);
        return ExecuteResult(response);
    }

    [HttpDelete("{id:int}")]
    [Permission("Role.Delete")]
    public async Task<IActionResult> DeleteRole(int id)
    {
        _logger.LogInformation("DeleteRole => Deleting role id: {RoleId}", id);
        var response = await _roleService.DeleteRoleAsync(id);
        return ExecuteResult(response);
    }

    [HttpPut("{id:int}/permissions")]
    [Permission("Role.Update")]
    public async Task<IActionResult> AssignPermissions(int id, [FromBody] AssignRolePermissionsRequestModel request)
    {
        _logger.LogInformation("AssignPermissions => Assigning permissions to role id: {RoleId}", id);
        request.RoleId = id;
        var response = await _roleService.AssignPermissionsAsync(request);
        return ExecuteResult(response);
    }
}
