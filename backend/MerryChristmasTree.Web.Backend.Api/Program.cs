using FluentValidation;
using MerryChristmasTree.Web.Backend.Api.Common.Data;
using MerryChristmasTree.Web.Backend.Api.Features.Wishes.CreateWish;
using MerryChristmasTree.Web.Backend.Api.Features.Wishes.GetWishes;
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

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MerryChristmasWishDbContext>();
    db.Database.Migrate();
}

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

app.MapStaticAssets();

var rootGroup = app.MapGroup(string.Empty);
rootGroup.MapWishEndpoint();
rootGroup.MapWishesEndpoint();

app.MapFallbackToFile("index.html");

app.Run();