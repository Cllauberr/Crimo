using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Crimo.Api;

/// <summary>Deixa todas as respostas de erro no formato do contrato e em português.</summary>
public static class ProblemFormat
{
    public static void Apply(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var status = problem.Status ?? context.HttpContext.Response.StatusCode;

        problem.Type ??= "about:blank";

        if (problem is HttpValidationProblemDetails validation)
        {
            problem.Title = "Confira os dados enviados.";
            validation.Errors = validation.Errors.ToDictionary(error => ToCamelCase(error.Key), error => error.Value);
        }
        else if (status == StatusCodes.Status500InternalServerError)
        {
            problem.Title = "Algo deu errado. Tente de novo.";
        }
        else if (problem.Title is null || problem.Title == ReasonPhrases.GetReasonPhrase(status))
        {
            problem.Title = DefaultTitle(status);
        }
    }

    private static string DefaultTitle(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Pedido inválido.",
        StatusCodes.Status401Unauthorized => "Entre na sua conta para continuar.",
        StatusCodes.Status403Forbidden => "Você não tem acesso a isto.",
        StatusCodes.Status404NotFound => "Não encontrado.",
        StatusCodes.Status429TooManyRequests => "Muitas tentativas. Espere um minuto e tente de novo.",
        _ => "Não foi possível concluir o pedido.",
    };

    private static string ToCamelCase(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
