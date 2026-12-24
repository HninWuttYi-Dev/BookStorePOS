using System.Text;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Domain.Clients;
using BookStorePOS.Domain.Features.Author;
using BookStorePOS.Domain.Features.Book;
using BookStorePOS.Domain.Features.Edition;
using BookStorePOS.Domain.Features.Genre;
using BookStorePOS.Domain.Features.Loyalty;
using BookStorePOS.Domain.Features.Notification;
using BookStorePOS.Domain.Features.Order;
using BookStorePOS.Domain.Features.User;
using BookStorePOS.Domain.Features.Auth;
using BookStorePOS.Domain.Features.Permission;
using BookStorePOS.Domain.Features.Role;
using BookStorePOS.Domain.Features.PaymentMethod;
using BookStorePOS.WebApi.Data;
using BookStorePOS.WebApi.Hubs;
using BookStorePOS.WebApi.Middlewares;
using BookStorePOS.Shared.Models.Loyalty;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Add SignalR & CORS
builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRPolicy", policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});


// Configure OpenAPI for Scalar
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(opts =>
{
    opts.UseSqlServer(builder.Configuration.GetConnectionString("DbConnection"));
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? "BookStorePOS_Dev_SecretKey_AtLeast32Characters!";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "BookStorePOS",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "BookStorePOS",
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtKey)
        )
    };

    options.Events = new JwtBearerEvents
    {
        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";

            await context.Response.WriteAsJsonAsync(new BookStorePOS.Shared.Models.Common.ApiErrorResponse
            {
                IsSuccess = false,
                IsFailure = true,
                Message = "Unauthorized. Please login and provide a valid access token.",
                Error = new BookStorePOS.Shared.Models.Common.ApiErrorDetail
                {
                    StatusCode = StatusCodes.Status401Unauthorized,
                    IsOperational = true
                }
            });
        },
        OnForbidden = async context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";

            await context.Response.WriteAsJsonAsync(new BookStorePOS.Shared.Models.Common.ApiErrorResponse
            {
                IsSuccess = false,
                IsFailure = true,
                Message = "Forbidden. You do not have permission to access this resource.",
                Error = new BookStorePOS.Shared.Models.Common.ApiErrorDetail
                {
                    StatusCode = StatusCodes.Status403Forbidden,
                    IsOperational = true
                }
            });
        }
    };
});

builder.Services.AddScoped<Microsoft.AspNetCore.Identity.IPasswordHasher<TblUser>, Microsoft.AspNetCore.Identity.PasswordHasher<TblUser>>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<BookValidationPolicy>();
builder.Services.AddScoped<IBookService, BookService>();
builder.Services.AddSingleton<OrderValidationPolicy>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IAuthorService, AuthorService>();
builder.Services.AddScoped<IGenreService, GenreService>();
builder.Services.AddScoped<IEditionService, EditionService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IFileStorageService, R2FileStorageService>();
builder.Services.AddScoped<IPaymentMethodService, PaymentMethodService>();

builder.Services.Configure<LoyaltyDeskOptions>(
    builder.Configuration.GetSection("LoyaltyDesk"));

builder.Services.AddHttpClient<LoyaltyApiClient>()
    .ConfigureHttpClient((sp, client) =>
    {
        var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LoyaltyDeskOptions>>().Value;
        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            client.BaseAddress = new Uri(options.BaseUrl);
        if (!string.IsNullOrWhiteSpace(options.SystemId))
            client.DefaultRequestHeaders.Add("x-system-id", options.SystemId);
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
            client.DefaultRequestHeaders.Add("x-api-key", options.ApiKey);
        client.Timeout = TimeSpan.FromSeconds(5);
    });

builder.Services.AddScoped<ILoyaltyService, LoyaltyService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

var app = builder.Build();

app.UseGlobalExceptionMiddleware();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("BookStorePOS API");
    });
}

// app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCors("SignalRPolicy");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/notificationHub");

await AuthDataSeeder.EnsureSeedDataAsync(app.Services);

app.Run();

