using FluentValidation;
using MerryChristmasTree.Web.Backend.Api.Common;
using MerryChristmasTree.Web.Backend.Api.Common.Data;
using MerryChristmasTree.Web.Backend.Domain;

namespace MerryChristmasTree.Web.Backend.Api.Features.Wishes.CreateWish;

public static class CreateWishEndpoint
{
    public static RouteGroupBuilder MapWishEndpoint(this RouteGroupBuilder builder)
    {
        builder.MapPost("/api/wishes", CreateWish);

        return builder;
    }
    
    private static async Task<IResult> CreateWish(
        CreateWishCommand command,
        IValidator<CreateWishCommand> validator,
        MerryChristmasWishDbContext context,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(command, ct);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0];
            var message = string.Join(" ", validation.Errors.Select(e => e.ErrorMessage));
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

        Result<Wish> result = Result.Success(newWish);
        return result.ToHttpResult(wish => Results.Created($"/api/wishes/{wish.Id}", wish));
    }
}

// Может к каждому кто прислал свое пожелание сделать подпись: Эльф (рандомные названия животных, к примеру) №999