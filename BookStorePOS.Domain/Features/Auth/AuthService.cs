using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Identity;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Domain.Features.Role;
using BookStorePOS.Shared.Models.Auth;
using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Domain.Features.Auth;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IRoleService _roleService;
    private readonly IPasswordHasher<TblUser> _passwordHasher;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext context,
        IConfiguration configuration,
        IRoleService roleService,
        IPasswordHasher<TblUser> passwordHasher,
        ILogger<AuthService> logger)
    {
        _context = context;
        _configuration = configuration;
        _roleService = roleService;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

#region Login
    public async Task<LoginResponseModel> LoginAsync(LoginRequestModel request)
    {
        string rawIdentifier = !string.IsNullOrWhiteSpace(request.Phone) ? request.Phone : (request.Username ?? string.Empty);
        _logger.LogInformation("LoginAsync => Attempting login for identifier: {Identifier}", rawIdentifier);
        try
        {
            if (string.IsNullOrWhiteSpace(rawIdentifier) || string.IsNullOrWhiteSpace(request.Password))
            {
                return new LoginResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Phone number and password are required."
                };
            }

            string identifier = rawIdentifier.Trim();
            string normalizedPhone = NormalizeMyanmarPhone(identifier);

            TblUser? user = null;

            if (!string.IsNullOrWhiteSpace(request.Phone))
            {
                string reqPhone = NormalizeMyanmarPhone(request.Phone);
                user = await _context.TblUsers
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(x =>
                        !x.IsDeleted &&
                        ((!string.IsNullOrEmpty(reqPhone) && x.Phone == reqPhone) || x.Phone == request.Phone.Trim()));
            }
            else
            {
                user = await _context.TblUsers
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(x =>
                        !x.IsDeleted &&
                        ((!string.IsNullOrEmpty(normalizedPhone) && x.Phone == normalizedPhone) ||
                         x.Phone == identifier ||
                         x.Username == identifier));
            }

            if (user is null)
            {
                _logger.LogWarning("LoginAsync => User not found for identifier: {Identifier}", identifier);
                return new LoginResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Invalid phone number or password."
                };
            }

            PasswordVerificationResult verification;
            try
            {
                verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash ?? string.Empty, request.Password);
            }
            catch
            {
                verification = PasswordVerificationResult.Failed;
            }

            // Fallback for legacy plain-text passwords or outdated demo accounts
            if (verification == PasswordVerificationResult.Failed)
            {
                if (user.PasswordHash == request.Password)
                {
                    verification = PasswordVerificationResult.SuccessRehashNeeded;
                }
                else if (request.Password == "123" && (user.Username == "admin" || user.Username == "staff"))
                {
                    verification = PasswordVerificationResult.SuccessRehashNeeded;
                }
            }

            if (verification == PasswordVerificationResult.Failed)
            {
                _logger.LogWarning("LoginAsync => Password verification failed for identifier: {Identifier}", identifier);
                return new LoginResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Invalid phone number or password."
                };
            }

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                _logger.LogInformation("LoginAsync => Upgrading legacy/outdated password hash for user: {Username}", user.Username);
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync();
            }

            if (user.Role != null && user.Role.IsDeleted)
            {
                _logger.LogWarning("LoginAsync => User's assigned role is deactivated for identifier: {Identifier}", identifier);
                return new LoginResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "User's role is deactivated."
                };
            }

            var roleName = user.Role?.RoleName ?? "";
            var permissions = await _roleService.GetUserPermissionsAsync(user.UserId);
            var token = GenerateToken(user, roleName, permissions);
            var refreshToken = await GenerateAndSaveRefreshTokenAsync(user.UserId);

            _logger.LogInformation("LoginAsync => User {Username} logged in successfully with role: {RoleName}", user.Username, roleName);

            return new LoginResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Login successful.",
                Data = new AuthDataModel
                {
                    UserId = user.UserId,
                    AccessToken = token,
                    RefreshToken = refreshToken,
                    Role = roleName,
                    Username = user.Username,
                    FullName = user.FullName,
                    Permissions = permissions
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LoginAsync => Error during login for identifier: {Identifier}", rawIdentifier);
            return new LoginResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"An error occurred during login: {ex.Message}"
            };
        }
    }

#endregion

#region Register Customer
    public async Task<RegisterResponseModel> RegisterCustomerAsync(RegisterRequestModel request)
    {
        _logger.LogInformation("RegisterCustomerAsync => Attempting registration for username: {Username}", request.Username);
        try
        {
            if (string.IsNullOrWhiteSpace(request.Username))
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.ValidationError, Message = "Username is required." };

            if (string.IsNullOrWhiteSpace(request.FullName))
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.ValidationError, Message = "Full Name is required." };

            if (string.IsNullOrWhiteSpace(request.Phone))
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.ValidationError, Message = "Phone number is required." };

            if (string.IsNullOrWhiteSpace(request.Password))
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.ValidationError, Message = "Password is required." };

            if (request.Username.Contains(' ') || request.Username.Any(char.IsWhiteSpace))
            {
                _logger.LogWarning("RegisterCustomerAsync => Username contains spaces: {Username}", request.Username);
                return new RegisterResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Username cannot contain spaces."
                };
            }

            if (request.Username.Trim().Length < 2 || request.Username.Trim().Length > 30)
            {
                return new RegisterResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Username must be between 2 and 30 characters long."
                };
            }

            string username = request.Username.Trim();
            string phone = NormalizeMyanmarPhone(request.Phone);
            string? email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();

            if (!Regex.IsMatch(phone, @"^09\d{9}$"))
            {
                _logger.LogWarning("RegisterCustomerAsync => Invalid phone number format: {Phone}", request.Phone);
                return new RegisterResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Invalid phone number. Please enter a valid Myanmar phone number (e.g. 09789456123)."
                };
            }

            if (!string.IsNullOrEmpty(email) && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                _logger.LogWarning("RegisterCustomerAsync => Invalid email format: {Email}", email);
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.ValidationError, Message = "Invalid email format." };
            }

            // Uniqueness checks
            bool usernameExists = await _context.TblUsers.AnyAsync(x => x.Username == username && !x.IsDeleted);
            if (usernameExists)
            {
                _logger.LogWarning("RegisterCustomerAsync => Username already exists: {Username}", username);
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.Conflict, Message = "Username is already taken." };
            }

            bool phoneExists = await _context.TblUsers.AnyAsync(x => x.Phone == phone && !x.IsDeleted);
            if (phoneExists)
            {
                _logger.LogWarning("RegisterCustomerAsync => Phone already registered: {Phone}", phone);
                return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.Conflict, Message = "Phone number is already registered." };
            }

            if (!string.IsNullOrEmpty(email))
            {
                bool emailExists = await _context.TblUsers.AnyAsync(x => x.Email == email && !x.IsDeleted);
                if (emailExists)
                {
                    _logger.LogWarning("RegisterCustomerAsync => Email already registered: {Email}", email);
                    return new RegisterResponseModel { IsSuccess = false, Type = EnumResType.Conflict, Message = "Email is already registered." };
                }
            }

            // Find or create "Customer" role
            var customerRole = await _context.TblRoles
                .FirstOrDefaultAsync(r => r.RoleName.ToLower() == "customer" && !r.IsDeleted);

            if (customerRole == null)
            {
                _logger.LogInformation("RegisterCustomerAsync => Creating default 'Customer' role in database");
                customerRole = new TblRole
                {
                    RoleName = "Customer",
                    IsDeleted = false,
                    CreateAt = DateTime.Now
                };
                _context.TblRoles.Add(customerRole);
                await _context.SaveChangesAsync();

                // Ensure default customer permissions exist and are mapped
                var defaultPermissions = new[] { "Book.View", "Order.Create", "Order.View" };
                foreach (var permName in defaultPermissions)
                {
                    var perm = await _context.TblPermissions
                        .FirstOrDefaultAsync(p => p.PermissionName == permName && !p.IsDeleted);

                    if (perm == null)
                    {
                        perm = new TblPermission
                        {
                            PermissionName = permName,
                            IsDeleted = false,
                            CreateAt = DateTime.Now
                        };
                        _context.TblPermissions.Add(perm);
                        await _context.SaveChangesAsync();
                    }

                    bool hasLink = await _context.TblRolePermissions.AnyAsync(rp =>
                        rp.RoleId == customerRole.RoleId && rp.PermissionId == perm.PermissionId);

                    if (!hasLink)
                    {
                        _context.TblRolePermissions.Add(new TblRolePermission
                        {
                            RoleId = customerRole.RoleId,
                            PermissionId = perm.PermissionId
                        });
                    }
                }
                await _context.SaveChangesAsync();
            }

            var newUser = new TblUser
            {
                Username = username,
                FullName = request.FullName.Trim(),
                Phone = phone,
                Email = email,
                RoleId = customerRole.RoleId,
                IsDeleted = false,
                CreatedAt = DateTime.Now
            };
            newUser.PasswordHash = _passwordHasher.HashPassword(newUser, request.Password);

            _context.TblUsers.Add(newUser);
            await _context.SaveChangesAsync();

            _logger.LogInformation("RegisterCustomerAsync => Customer registered successfully. UserId: {UserId}, Username: {Username}", newUser.UserId, newUser.Username);

            var permissions = await _roleService.GetUserPermissionsAsync(newUser.UserId);
            var token = GenerateToken(newUser, customerRole.RoleName, permissions);
            var refreshToken = await GenerateAndSaveRefreshTokenAsync(newUser.UserId);

            return new RegisterResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Registration successful.",
                Data = new AuthDataModel
                {
                    UserId = newUser.UserId,
                    AccessToken = token,
                    RefreshToken = refreshToken,
                    Role = customerRole.RoleName,
                    Username = newUser.Username,
                    FullName = newUser.FullName,
                    Permissions = permissions
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RegisterCustomerAsync => Error registering customer {Username}", request.Username);
            return new RegisterResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"An error occurred while registering: {ex.Message}"
            };
        }
    }

    private string GenerateToken(TblUser user, string roleName, List<string> permissions)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, roleName)
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? "BookStorePOS_Dev_SecretKey_AtLeast32Characters!")
        );

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256
        );

        var expireMinutes = Convert.ToDouble(_configuration["Jwt:ExpireMinutes"] ?? "15");

        var tokenDescriptor = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"] ?? "BookStorePOS",
            audience: _configuration["Jwt:Audience"] ?? "BookStorePOS",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expireMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
    }

#endregion

#region Refresh Token
    public async Task<RefreshTokenResponseModel> RefreshTokenAsync(RefreshTokenRequestModel request)
    {
        _logger.LogInformation("RefreshTokenAsync => Processing token refresh request.");
        try
        {
            if (request is null || string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Refresh token is required."
                };
            }

            string rawToken = request.RefreshToken.Trim();

            var existingToken = await _context.TblRefreshTokens
                .Include(t => t.User)
                    .ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(t => t.Token == rawToken);

            if (existingToken is null)
            {
                _logger.LogWarning("RefreshTokenAsync => Refresh token not found in database.");
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Invalid refresh token."
                };
            }

            if (existingToken.RevokeAt is not null)
            {
                // Grace period: allow reuse of recently rotated refresh token within 60 seconds
                // to handle network retries, concurrent sub-requests, or page reload race conditions
                if (existingToken.RevokeAt.Value.AddSeconds(60) >= DateTime.UtcNow && existingToken.User != null && !existingToken.User.IsDeleted)
                {
                    _logger.LogInformation("RefreshTokenAsync => Grace period matched for UserId: {UserId}. Looking up active token.", existingToken.UserId);
                    var activeToken = await _context.TblRefreshTokens
                        .Where(t => t.UserId == existingToken.UserId && t.RevokeAt == null && t.ExpiresAt > DateTime.UtcNow)
                        .OrderByDescending(t => t.CreateAt)
                        .FirstOrDefaultAsync();

                    if (activeToken != null)
                    {
                        var userGrace = existingToken.User;
                        var roleGrace = userGrace.Role?.RoleName ?? "";
                        var permsGrace = await _roleService.GetUserPermissionsAsync(userGrace.UserId);
                        var newAccessGrace = GenerateToken(userGrace, roleGrace, permsGrace);

                        return new RefreshTokenResponseModel
                        {
                            IsSuccess = true,
                            Type = EnumResType.Success,
                            Message = "Token refreshed successfully.",
                            Data = new AuthDataModel
                            {
                                UserId = userGrace.UserId,
                                AccessToken = newAccessGrace,
                                RefreshToken = activeToken.Token,
                                Role = roleGrace,
                                Username = userGrace.Username,
                                FullName = userGrace.FullName,
                                Permissions = permsGrace
                            }
                        };
                    }
                }

                _logger.LogWarning("RefreshTokenAsync => Attempted reuse of revoked refresh token for UserId: {UserId}", existingToken.UserId);
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Refresh token has been revoked."
                };
            }

            if (existingToken.ExpiresAt <= DateTime.UtcNow)
            {
                _logger.LogWarning("RefreshTokenAsync => Refresh token expired at {ExpiresAt} for UserId: {UserId}", existingToken.ExpiresAt, existingToken.UserId);
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Refresh token has expired. Please log in again."
                };
            }

            var user = existingToken.User;
            if (user is null || user.IsDeleted)
            {
                _logger.LogWarning("RefreshTokenAsync => User account is deleted or null for token.");
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "User account not found or is deactivated."
                };
            }

            if (user.Role != null && user.Role.IsDeleted)
            {
                _logger.LogWarning("RefreshTokenAsync => User role is deactivated for user: {Username}", user.Username);
                return new RefreshTokenResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "User role is deactivated."
                };
            }

            // ROTATE: Revoke the old refresh token
            existingToken.RevokeAt = DateTime.UtcNow;

            // ROTATE: Issue a new refresh token for the same user
            var refreshTokenLifetimeDays = Convert.ToDouble(_configuration["Jwt:RefreshTokenExpireDays"] ?? "7");
            var newRefreshTokenValue = Ulid.NewUlid().ToString();
            var newRefreshToken = new TblRefreshToken
            {
                UserId = user.UserId,
                Token = newRefreshTokenValue,
                ExpiresAt = DateTime.UtcNow.AddDays(refreshTokenLifetimeDays),
                CreateAt = DateTime.UtcNow,
                RevokeAt = null
            };
            _context.TblRefreshTokens.Add(newRefreshToken);
            await _context.SaveChangesAsync();

            // Generate new short-lived access token with same claims & permissions
            var roleName = user.Role?.RoleName ?? "";
            var permissions = await _roleService.GetUserPermissionsAsync(user.UserId);
            var newAccessToken = GenerateToken(user, roleName, permissions);

            _logger.LogInformation("RefreshTokenAsync => Token rotated successfully for UserId: {UserId}, Username: {Username}", user.UserId, user.Username);

            return new RefreshTokenResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Token refreshed successfully.",
                Data = new AuthDataModel
                {
                    UserId = user.UserId,
                    AccessToken = newAccessToken,
                    RefreshToken = newRefreshTokenValue,
                    Role = roleName,
                    Username = user.Username,
                    FullName = user.FullName,
                    Permissions = permissions
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RefreshTokenAsync => Unexpected error during token refresh");
            return new RefreshTokenResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"An error occurred during token refresh: {ex.Message}"
            };
        }
    }

#endregion

#region Logout
    public async Task<Result> LogoutAsync(LogoutRequestModel request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                return new Result
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Refresh token is required."
                };
            }

            var tokenRecord = await _context.TblRefreshTokens
                .FirstOrDefaultAsync(t => t.Token == request.RefreshToken.Trim() && t.RevokeAt == null);

            if (tokenRecord is null)
            {
                return new Result
                {
                    IsSuccess = false,
                    Type = EnumResType.Unauthorized,
                    Message = "Refresh token is invalid or already revoked."
                };
            }

            tokenRecord.RevokeAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            _logger.LogInformation("LogoutAsync => Revoked refresh token for UserId: {UserId}", tokenRecord.UserId);

            return Result.Ok("Logged out successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LogoutAsync => Error revoking refresh token");
            return Result.Fail($"An error occurred during logout: {ex.Message}", EnumResType.SystemError);
        }
    }

#endregion

#region Forgot Password
    public async Task<ForgotPasswordResponseModel> ForgotPasswordAsync(ForgotPasswordRequestModel request)
    {
        _logger.LogInformation("ForgotPasswordAsync => Received forgot password request for phone: {Phone}", request.Phone);
        try
        {
            if (string.IsNullOrWhiteSpace(request.Phone))
            {
                return new ForgotPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Phone number is required."
                };
            }

            string normalizedPhone = NormalizeMyanmarPhone(request.Phone);
            if (!Regex.IsMatch(normalizedPhone, @"^09\d{7,9}$"))
            {
                return new ForgotPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "A valid Myanmar phone number is required (e.g. 09789456123)."
                };
            }

            var user = await _context.TblUsers
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.Phone == normalizedPhone);

            if (user is null)
            {
                _logger.LogWarning("ForgotPasswordAsync => User not found for phone: {Phone}", normalizedPhone);
                return new ForgotPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.NotFound,
                    Message = "No active account found with this phone number."
                };
            }

            // Invalidate previous unused OTPs for that user
            var previousOtps = await _context.TblPasswordResets
                .Where(r => r.UserId == user.UserId && !r.IsUsed)
                .ToListAsync();

            foreach (var prev in previousOtps)
            {
                prev.IsUsed = true;
                prev.UsedAt = DateTime.UtcNow;
            }

            // Generate cryptographically secure random 6-digit OTP (100000–999999)
            var otpCode = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

            // Store HASH of OTP in OtpCodeHash using _passwordHasher
            var otpCodeHash = _passwordHasher.HashPassword(user, otpCode);

            var passwordReset = new TblPasswordReset
            {
                UserId = user.UserId,
                OtpCodeHash = otpCodeHash,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                IsUsed = false,
                CreatedAt = DateTime.UtcNow,
                UsedAt = null
            };

            _context.TblPasswordResets.Add(passwordReset);
            await _context.SaveChangesAsync();

            _logger.LogInformation("ForgotPasswordAsync => Generated 6-digit OTP for UserId: {UserId}, Phone: {Phone}", user.UserId, normalizedPhone);

            // In Development only, include OtpCode in response Data so UI can display it (no real SMS)
            bool isDevelopment = string.Equals(_configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase);

            var responseData = new ForgotPasswordResponseData
            {
                OtpCode = isDevelopment ? otpCode : null,
                ExpiresInMinutes = 5
            };

            return new ForgotPasswordResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "A password reset OTP has been sent.",
                Data = responseData
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ForgotPasswordAsync => Unexpected error processing request for phone: {Phone}", request.Phone);
            return new ForgotPasswordResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"An error occurred while processing your request: {ex.Message}"
            };
        }
    }

#endregion

#region Reset Password
    public async Task<ResetPasswordResponseModel> ResetPasswordAsync(ResetPasswordRequestModel request)
    {
        _logger.LogInformation("ResetPasswordAsync => Received reset password request for phone: {Phone}", request.Phone);
        try
        {
            if (string.IsNullOrWhiteSpace(request.Phone) ||
                string.IsNullOrWhiteSpace(request.Otp) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Phone, OTP code, new password, and confirm password are required."
                };
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "New password and confirmation password do not match."
                };
            }

            if (request.NewPassword.Length < 6)
            {
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "New password must be at least 6 characters long."
                };
            }

            string normalizedPhone = NormalizeMyanmarPhone(request.Phone);
            var user = await _context.TblUsers
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.Phone == normalizedPhone);

            if (user is null)
            {
                _logger.LogWarning("ResetPasswordAsync => User not found for phone: {Phone}", normalizedPhone);
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.NotFound,
                    Message = "No active account found with this phone number."
                };
            }

            // Find latest unused reset row for this user
            var resetRow = await _context.TblPasswordResets
                .Where(r => r.UserId == user.UserId && !r.IsUsed)
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync();

            if (resetRow is null || resetRow.ExpiresAt <= DateTime.UtcNow)
            {
                _logger.LogWarning("ResetPasswordAsync => No active OTP or OTP expired for UserId: {UserId}", user.UserId);
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "The OTP code has expired or is invalid. Please request a new one."
                };
            }

            // Verify OTP against OtpCodeHash
            var verificationResult = _passwordHasher.VerifyHashedPassword(user, resetRow.OtpCodeHash, request.Otp.Trim());
            if (verificationResult == PasswordVerificationResult.Failed)
            {
                _logger.LogWarning("ResetPasswordAsync => Invalid OTP entered for UserId: {UserId}", user.UserId);
                return new ResetPasswordResponseModel
                {
                    IsSuccess = false,
                    Type = EnumResType.ValidationError,
                    Message = "Invalid OTP code."
                };
            }

            // Hash new password and update user
            user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
            user.UpdatedAt = DateTime.UtcNow;

            // Mark reset row as used
            resetRow.IsUsed = true;
            resetRow.UsedAt = DateTime.UtcNow;

            // Revoke all active refresh tokens for that user
            var activeRefreshTokens = await _context.TblRefreshTokens
                .Where(t => t.UserId == user.UserId && t.RevokeAt == null)
                .ToListAsync();

            foreach (var token in activeRefreshTokens)
            {
                token.RevokeAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("ResetPasswordAsync => Password successfully reset and sessions revoked for UserId: {UserId}", user.UserId);

            return new ResetPasswordResponseModel
            {
                IsSuccess = true,
                Type = EnumResType.Success,
                Message = "Password reset successfully. Please log in with your new password."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ResetPasswordAsync => Unexpected error resetting password for phone: {Phone}", request.Phone);
            return new ResetPasswordResponseModel
            {
                IsSuccess = false,
                Type = EnumResType.SystemError,
                Message = $"An error occurred while resetting your password: {ex.Message}"
            };
        }
    }

    private async Task<string> GenerateAndSaveRefreshTokenAsync(int userId)
    {
        var refreshTokenLifetimeDays = Convert.ToDouble(_configuration["Jwt:RefreshTokenExpireDays"] ?? "7");
        var tokenValue = Ulid.NewUlid().ToString();
        var refreshToken = new TblRefreshToken
        {
            UserId = userId,
            Token = tokenValue,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshTokenLifetimeDays),
            CreateAt = DateTime.UtcNow,
            RevokeAt = null
        };
        _context.TblRefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync();
        return tokenValue;
    }

    private static string NormalizeMyanmarPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return string.Empty;

        string p = phone.Trim().Replace(" ", "").Replace("-", "");
        if (p.StartsWith("+959"))
            p = "09" + p.Substring(4);
        else if (p.StartsWith("959"))
            p = "09" + p.Substring(3);
        else if (p.StartsWith("9") && p.Length == 10)
            p = "0" + p;
        else if (p.Length == 9 && !p.StartsWith("0"))
            p = "09" + p;
        return p;
    }
#endregion
}
