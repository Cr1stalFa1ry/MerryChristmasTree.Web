using FluentValidation;
using MerryChristmasTree.Web.Backend.Api.Common;
using MerryChristmasTree.Web.Backend.Api.Common.Data;
using MerryChristmasTree.Web.Backend.Domain;
using Microsoft.AspNetCore.OutputCaching;

namespace MerryChristmasTree.Web.Backend.Api.Features.Wishes.CreateWish;

public static class CreateWishEndpoint
{
    public static RouteGroupBuilder MapWishEndpoint(this RouteGroupBuilder builder)
    {
        builder.MapPost("/api/wishes", CreateWish)
            .RequireRateLimiting("wish_create");

        return builder;
    }
    
    private static async Task<IResult> CreateWish(
        CreateWishCommand command,
        IValidator<CreateWishCommand> validator,
        MerryChristmasWishDbContext context,
        IOutputCacheStore outputCacheStore,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Wishes.Create");

        var validation = await validator.ValidateAsync(command, ct);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0];
            var message = string.Join(" ", validation.Errors.Select(e => e.ErrorMessage));
            logger.LogWarning(
                "Wish validation failed: code={ErrorCode}, errorCount={ErrorCount}",
                firstError.ErrorCode,
                validation.Errors.Count);
            return Result.Failure<Wish>(Error.Validation(firstError.ErrorCode, message)).ToHttpResult();
        }

        var newWish = new Wish
        {
            Id = Guid.NewGuid(),
            Text = command.text.Trim(),
            AuthorName = command.authorName.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        context.Add(newWish);
        await context.SaveChangesAsync(ct);
        await outputCacheStore.EvictByTagAsync("wishes", ct);

        logger.LogInformation(
            "Wish created: id={WishId}, textLength={TextLength}, authorLength={AuthorLength}",
            newWish.Id,
            newWish.Text.Length,
            newWish.AuthorName.Length);

        Result<Wish> result = Result.Success(newWish);
        return result.ToHttpResult(wish => Results.Created($"/api/wishes/{wish.Id}", wish));
    }
}

// Может к каждому кто прислал свое пожелание сделать подпись: Эльф (рандомные названия животных, к примеру) №999