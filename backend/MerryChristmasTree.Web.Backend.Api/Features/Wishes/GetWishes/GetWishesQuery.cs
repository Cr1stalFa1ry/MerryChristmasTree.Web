namespace MerryChristmasTree.Web.Backend.Api.Features.Wishes.GetWishes;

public record GetWishesQuery(
    int Page = 1,
    int PageSize = 20,
    string? AuthorName = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);

public record GetWishesByAuthorQuery(string AuthorName, int Page = 1, int PageSize = 20);

public record GetWishesByDateQuery(
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = 20
    );