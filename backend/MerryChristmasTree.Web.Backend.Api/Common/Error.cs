namespace MerryChristmasTree.Web.Backend.Api.Common;

public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3
}

public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);
    public static readonly Error NullValue = new("Error.NullValue", "Значение результата не может быть null.", ErrorType.Failure);

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);
}

public static class WishErrors
{
    public static Error EmptyText =>
        Error.Validation("Wish.EmptyText", "Текст пожелания не может быть пустым.");

    public static Error TextTooLong(int maxLength) =>
        Error.Validation("Wish.TextTooLong", $"Текст пожелания не должен превышать {maxLength} символов.");

    public static Error AuthorNameTooLong(int maxLength) =>
        Error.Validation("Wish.AuthorNameTooLong", $"Имя отправителя не должно превышать {maxLength} символов.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Wish.NotFound", $"Пожелание с ID '{id}' не найдено.");
}