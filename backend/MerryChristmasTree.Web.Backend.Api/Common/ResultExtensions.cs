namespace MerryChristmasTree.Web.Backend.Api.Common;

public static class ResultExtensions
{
    public static IResult ToHttpResult(this Result result, Func<IResult>? onSuccess = null) =>
        result.Match(
            () => onSuccess is not null ? onSuccess() : Results.Ok(),
            ToErrorHttpResult);

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null) =>
        result.Match(
            value => onSuccess is not null ? onSuccess(value) : Results.Ok(value),
            ToErrorHttpResult);

    private static IResult ToErrorHttpResult(Error error)
    {
        var payload = new { code = error.Code, message = error.Message };

        return error.Type switch
        {
            ErrorType.Validation => Results.BadRequest(payload),
            ErrorType.NotFound => Results.NotFound(payload),
            ErrorType.Conflict => Results.Conflict(payload),
            _ => Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: error.Code,
                detail: error.Message)
        };
    }
}
