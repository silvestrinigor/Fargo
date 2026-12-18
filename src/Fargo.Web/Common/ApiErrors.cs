using Fargo.Client.ErrorHandling;
using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;
using System.Text.RegularExpressions;

namespace Fargo.Web.Common;

/// <summary>
/// Words API errors for people, in the current language.
/// </summary>
/// <remarks>
/// The API reports a stable <c>errorCode</c> with <c>parameters</c> for every error. The message comes from
/// <c>Resources/ApiErrorText.resx</c>, key <c>ApiError_{code with _ for .}</c>, whose <c>{name}</c> placeholders are
/// filled from the parameters. A code without a message falls back to a message for the status, then to the API's
/// English <c>detail</c>, then to a generic message, so a new API code never shows nothing.
/// </remarks>
public sealed partial class ApiErrors(IStringLocalizer<ApiErrorText> text)
{
    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    /// <summary>The message for an error from the API or the network.</summary>
    public string Message(Exception exception)
    {
        if (exception is HttpRequestException)
        {
            return text["Network"];
        }

        if (exception is not FargoApiException api)
        {
            return text["Generic"];
        }

        if (api.Problem?.ErrorCode is { } code && ForCode(code, api.Problem.GetParameters()) is { } message)
        {
            return message;
        }

        if (text[$"Status_{api.StatusCode}"] is { ResourceNotFound: false } byStatus)
        {
            return byStatus;
        }

        return api.Problem?.Detail is { Length: > 0 } detail ? detail : text["Generic"];
    }

    /// <summary>
    /// The field errors of a rejected request body, worded from their codes and keyed by the field as the API names
    /// it. A field without a coded message keeps the API's message.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FieldErrors(Exception exception)
    {
        if (exception is not FargoApiException { Problem: { } problem })
        {
            return new Dictionary<string, IReadOnlyList<string>>();
        }

        var result = new Dictionary<string, IReadOnlyList<string>>(problem.GetValidationErrors(), StringComparer.OrdinalIgnoreCase);

        foreach (var detail in problem.GetErrorDetails())
        {
            if (ForCode(detail.Code, detail.Parameters) is { } message)
            {
                result[detail.Field] = [message];
            }
        }

        return result;
    }

    /// <summary>The message for one code, or <see langword="null"/> when there is none for it.</summary>
    public string? ForCode(string code, IReadOnlyDictionary<string, string?> parameters)
    {
        var message = text[$"ApiError_{code.Replace('.', '_')}"];

        if (message.ResourceNotFound)
        {
            return null;
        }

        return Placeholder().Replace(message.Value, m =>
            parameters.TryGetValue(m.Groups[1].Value, out var value) && value is not null ? value : m.Value);
    }
}
