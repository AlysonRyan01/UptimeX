using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UptimeX.Domain.Common;

namespace UptimeX.Api.Extensions;

public static class ResultHttpExtensions
{
    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess
            ? controller.Ok(result.Value)
            : controller.ToProblemResult(result.Error);

    public static IActionResult ToNoContent(this Result result, ControllerBase controller) =>
        result.IsSuccess
            ? controller.NoContent()
            : controller.ToProblemResult(result.Error);

    public static IActionResult ToProblemResult(this ControllerBase controller, Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status400BadRequest
        };

        var title = error.Type switch
        {
            ErrorType.Validation => "Dados inválidos",
            ErrorType.NotFound => "Recurso não encontrado",
            ErrorType.Conflict when error.Code == "group_name_conflict" => "Nome de grupo já utilizado",
            ErrorType.Conflict => "Conflito",
            ErrorType.Unauthorized => "Não autenticado",
            _ => "Dados inválidos"
        };

        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{status}",
            Title = title,
            Status = status,
            Detail = error.Message,
            Instance = controller.HttpContext.Request.Path
        };

        if (error.Type == ErrorType.Validation && error.Errors.Count > 0)
        {
            problem.Extensions["errors"] = error.Errors;
        }

        if (error.Type is ErrorType.Conflict or ErrorType.Unauthorized)
        {
            problem.Extensions["code"] = error.Code;
        }

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };
    }
}
