using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.WebApi.Controllers;

[ApiController]
public abstract class BaseController : ControllerBase
{
    protected IActionResult ExecuteResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return Ok(result);
        }

        int statusCode = result.Type switch
        {
            EnumResType.NotFound => StatusCodes.Status404NotFound,
            EnumResType.ValidationError => StatusCodes.Status400BadRequest,
            EnumResType.Conflict => StatusCodes.Status409Conflict,
            EnumResType.Unauthorized => StatusCodes.Status401Unauthorized,
            EnumResType.SystemError => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status400BadRequest
        };

        var errorResponse = new ApiErrorResponse
        {
            Message = string.IsNullOrWhiteSpace(result.Message) ? "Request failed." : result.Message,
            Error = new ApiErrorDetail
            {
                StatusCode = statusCode,
                IsOperational = result.Type != EnumResType.SystemError
            }
        };

        return StatusCode(statusCode, errorResponse);
    }

    protected IActionResult ExecuteResult(Result result)
    {
        return ExecuteResult<object?>(result);
    }
}
