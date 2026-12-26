using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Methi.Services.Catalog.Editing;

/// <summary>Refuses a text without any visible character. A missing one is allowed.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotBlankAttribute() : ValidationAttribute("The {0} field must not be blank.")
{
    public override bool IsValid(object? value) => value is not string text || !string.IsNullOrWhiteSpace(text);
}

/// <summary>Refuses more than two decimals, which would be rounded without saying so.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class TwoDecimalsAttribute() : ValidationAttribute("The {0} field has at most two decimals.")
{
    public override bool IsValid(object? value) => value is not decimal number || decimal.Round(number, 2) == number;
}

/// <summary>The answers to a change that cannot be read.</summary>
public static class Refusals
{
    public const int LastPosition = 10_000;

    public static ValidationProblem NothingToChange() =>
        Field("body", "Give at least one field to change.");

    public static ValidationProblem Field(string field, string problem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [problem] });

    public static ProblemHttpResult NotFound() =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
}
