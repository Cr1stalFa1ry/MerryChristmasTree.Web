using FluentValidation;

namespace MerryChristmasTree.Web.Backend.Api.Features.Wishes.CreateWish;

public sealed class CreateWishValidator : AbstractValidator<CreateWishCommand>
{
    public const int MaxTextLength = 2027;
    public const int MaxAuthorNameLength = 15;

    public CreateWishValidator()
    {
        RuleFor(x => x.text)
            .NotEmpty().WithErrorCode("Wish.EmptyText").WithMessage("Текст пожелания не может быть пустым.")
            .MaximumLength(MaxTextLength).WithErrorCode("Wish.TextTooLong")
            .WithMessage($"Текст пожелания не должен превышать {MaxTextLength} символов.");

        RuleFor(x => x.authorName)
            .NotEmpty().WithErrorCode("Wish.EmptyAuthorName").WithMessage("Имя отправителя не может быть пустым.")
            .MaximumLength(MaxAuthorNameLength).WithErrorCode("Wish.AuthorNameTooLong")
            .WithMessage($"Имя отправителя не должно превышать {MaxAuthorNameLength} символов.");
    }
}
