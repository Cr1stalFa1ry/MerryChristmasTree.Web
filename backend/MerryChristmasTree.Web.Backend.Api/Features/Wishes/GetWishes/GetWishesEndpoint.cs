using MerryChristmasTree.Web.Backend.Api.Common;
using MerryChristmasTree.Web.Backend.Api.Common.Data;
using MerryChristmasTree.Web.Backend.Domain;
using Microsoft.EntityFrameworkCore;

namespace MerryChristmasTree.Web.Backend.Api.Features.Wishes.GetWishes;

public static class GetWishesEndpoint
{
    public static RouteGroupBuilder MapWishesEndpoint(this RouteGroupBuilder builder)
    {
        builder.MapGet("/api/wishes", GetWishes)
            .RequireRateLimiting("api_read")
            .CacheOutput("wishes_list");
        builder.MapGet("/api/wishes/random", GetRandomWish)
            .RequireRateLimiting("api_read");
        builder.MapGet("/api/wishes/random-pool", GetRandomWishPool)
            .RequireRateLimiting("api_read");
        builder.MapGet("/api/wishes/by-author", GetWishesByAuthorName)
            .RequireRateLimiting("api_read");
        builder.MapGet("/api/wishes/by-date", GetWishesByDate)
            .RequireRateLimiting("api_read");
        
        return builder;
    }

    private static async Task<IResult> GetWishes(
        [AsParameters] GetWishesQuery query,
        MerryChristmasWishDbContext dbContext,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (query.From.HasValue && query.To.HasValue && query.From > query.To)
        {
            var logger = loggerFactory.CreateLogger("Wishes.Get");
            logger.LogWarning("GetWishes validation failed: code=Wish.InvalidDateRange");
            return Result.Failure(
                Error.Validation("Wish.InvalidDateRange", "Дата 'from' не может быть позже даты 'to'."))
                .ToHttpResult();
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var queryBased = dbContext.Wishes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.AuthorName))
        {
            var pattern = $"%{query.AuthorName.Trim()}%";
            queryBased = queryBased.Where(w => EF.Functions.ILike(w.AuthorName, pattern));
        }

        if (query.From.HasValue)
        {
            var fromUtc = query.From.Value.ToUniversalTime();
            queryBased = queryBased.Where(w => w.CreatedAt >= fromUtc);
        }

        if (query.To.HasValue)
        {
            var toUtc = query.To.Value.ToUniversalTime();
            queryBased = queryBased.Where(w => w.CreatedAt <= toUtc);
        }

        var wishes = await queryBased
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result.Success(wishes).ToHttpResult();
    }

    // Получение одного случайного пожелания
    private static async Task<IResult> GetRandomWish(
        MerryChristmasWishDbContext dbContext,
        CancellationToken ct)
    {
        var count = await dbContext.Wishes.CountAsync(ct);
        if (count == 0)
        {
            return Result.Failure(
                Error.NotFound("Wish.Empty", "Пожеланий пока нет."))
                .ToHttpResult();
        }

        var offset = Random.Shared.Next(count);
        var wish = await dbContext.Wishes
            .AsNoTracking()
            .OrderBy(w => w.Id)
            .Skip(offset)
            .FirstOrDefaultAsync(ct);

        return wish is null
            ? Result.Failure(Error.NotFound("Wish.Empty", "Пожеланий пока нет.")).ToHttpResult()
            : Result.Success(wish).ToHttpResult();
    }

    // Получение пула случайных пожеланий для фронтенда
    private static async Task<IResult> GetRandomWishPool(
        MerryChristmasWishDbContext dbContext,
        CancellationToken ct,
        int count = 10)
    {
        var take = Math.Clamp(count, 1, 50);
        var allIds = await dbContext.Wishes
            .AsNoTracking()
            .Select(w => w.Id)
            .ToListAsync(ct);

        if (allIds.Count == 0)
        {
            return Result.Success(Array.Empty<Wish>()).ToHttpResult();
        }

        var idsArray = allIds.ToArray();
        Random.Shared.Shuffle(idsArray);
        var selectedIds = idsArray.Take(Math.Min(take, idsArray.Length)).ToArray();

        var wishes = await dbContext.Wishes
            .AsNoTracking()
            .Where(w => selectedIds.Contains(w.Id))
            .ToListAsync(ct);

        var wishesArray = wishes.ToArray();
        Random.Shared.Shuffle(wishesArray);

        return Result.Success(wishesArray).ToHttpResult();
    }

    // Получение желаний по имени автора
    private static async Task<IResult> GetWishesByAuthorName(
        [AsParameters] GetWishesByAuthorQuery query,
        MerryChristmasWishDbContext dbContext,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query.AuthorName))
        {
            var logger = loggerFactory.CreateLogger("Wishes.GetByAuthor");
            logger.LogWarning("GetWishesByAuthorName validation failed: code=Wish.EmptyAuthorName");
            return Result.Failure(
                Error.Validation("Wish.EmptyAuthorName", "Укажите имя автора для поиска."))
                .ToHttpResult();
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var pattern = $"%{query.AuthorName.Trim()}%";

        var wishes = await dbContext.Wishes
            .AsNoTracking()
            .Where(w => EF.Functions.ILike(w.AuthorName, pattern))
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result.Success(wishes).ToHttpResult();
    }

    // Получение пожеланий по времени создания
    private static async Task<IResult> GetWishesByDate(
        [AsParameters] GetWishesByDateQuery query,
        MerryChristmasWishDbContext dbContext,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (query.From.HasValue && query.To.HasValue && query.From > query.To)
        {
            var logger = loggerFactory.CreateLogger("Wishes.GetByDate");
            logger.LogWarning("GetWishesByDate validation failed: code=Wish.InvalidDateRange");
            return Result.Failure(
                Error.Validation("Wish.InvalidDateRange", "Дата 'from' не может быть позже даты 'to'."))
                .ToHttpResult();
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var queryBased = dbContext.Wishes.AsNoTracking();

        if (query.From.HasValue)
        {
            queryBased = queryBased.Where(w => w.CreatedAt >= query.From.Value);
        }

        if (query.To.HasValue)
        {
            queryBased = queryBased.Where(w => w.CreatedAt <= query.To.Value);
        }

        var wishes = await queryBased
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result.Success(wishes).ToHttpResult();
    }
}