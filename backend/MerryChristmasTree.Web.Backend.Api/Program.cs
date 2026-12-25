using System.Threading.RateLimiting;
using FluentValidation;
using MerryChristmasTree.Web.Backend.Api.Common.Data;
using MerryChristmasTree.Web.Backend.Api.Features.Wishes.CreateWish;
using MerryChristmasTree.Web.Backend.Api.Features.Wishes.GetWishes;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Не задана строка подключения 'ConnectionStrings:DefaultConnection'. " +
        "Для локальной разработки используйте 'dotnet user-secrets', для деплоя — переменную окружения 'ConnectionStrings__DefaultConnection'.");
}

builder.Services.AddDbContext<MerryChristmasWishDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Trust X-Forwarded-For / X-Forwarded-Proto from Caddy reverse proxy so rate limiting sees real client IPs
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Rate limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RateLimiter");
        logger.LogWarning(
            "Rate limit exceeded (429): {Method} {Path}",
            context.HttpContext.Request.Method,
            context.HttpContext.Request.Path);

        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            code = "RateLimit.Exceeded",
            message = "Слишком много запросов. Пожалуйста, подождите чуть-чуть и попробуйте снова."
        }, token);
    };

    options.AddPolicy("wish_create", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("api_read", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("wishes_list", policy =>
        policy.Expire(TimeSpan.FromSeconds(5))
              .SetVaryByQuery("page", "pageSize", "authorName", "from", "to")
              .Tag("wishes"));
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.AllowAnyOrigin()
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(
                      "https://merry-christmas-tree.fun",
                      "https://www.merry-christmas-tree.fun")
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MerryChristmasWishDbContext>();
    db.Database.Migrate();
}

app.UseForwardedHeaders();

// Global exception handler: logs full details server-side, hides stack trace from clients
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("GlobalExceptionHandler");

        if (feature?.Error is not null)
        {
            logger.LogError(
                feature.Error,
                "Unhandled exception (500): {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            code = "Server.UnexpectedError",
            message = "Произошла внутренняя ошибка сервера. Попробуйте позже."
        });
    });
});

// Log 4xx client errors on API endpoints (401, 403, 404, 429, etc.)
app.Use(async (context, next) =>
{
    await next();

    if (context.Request.Path.StartsWithSegments("/api") && context.Response.StatusCode >= 400 && context.Response.StatusCode < 500)
    {
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ApiErrors");
        logger.LogWarning(
            "API client error {StatusCode}: {Method} {Path}",
            context.Response.StatusCode,
            context.Request.Method,
            context.Request.Path);
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseBlazorFrameworkFiles();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseOutputCache();

app.MapStaticAssets();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

var rootGroup = app.MapGroup(string.Empty);
rootGroup.MapWishEndpoint();
rootGroup.MapWishesEndpoint();

app.MapFallbackToFile("index.html");

app.Run();