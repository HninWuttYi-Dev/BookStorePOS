namespace BookStorePOS.Shared.Models.Common;

public class ApiErrorResponse
{
    public bool IsSuccess { get; set; } = false;
    public bool IsFailure { get; set; } = true;
    public string Message { get; set; } = string.Empty;
    public ApiErrorDetail Error { get; set; } = new();
}

public class ApiErrorDetail
{
    public int StatusCode { get; set; }
    public bool IsOperational { get; set; } = true;
    public string? Stack { get; set; }
}
