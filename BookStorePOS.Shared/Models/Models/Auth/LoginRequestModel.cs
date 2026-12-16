using System.Collections.Generic;
using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Shared.Models.Auth;

public class LoginRequestModel
{
    public string? Username { get; set; }
    public string? Phone { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class AuthDataModel
{
    public int UserId { get; set; }
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public List<string> Permissions { get; set; } = new();
}

public class LoginResponseModel : Result<AuthDataModel>
{
}
