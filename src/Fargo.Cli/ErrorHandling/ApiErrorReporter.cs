using Fargo.Cli.Authentication;
using Fargo.Client.ErrorHandling;
using System.Net.Sockets;

namespace Fargo.Cli.ErrorHandling;

/// <summary>
/// Renders Fargo API errors, connectivity failures and an unavailable credential store as concise
/// console messages and maps them to exit codes, so every command reports failures the same way.
/// </summary>
public static class ApiErrorReporter
{
    /// <summary>
    /// Set by <c>--verbose</c>: error output also includes exception types, inner exceptions and the
    /// stack trace.
    /// </summary>
    public static bool Verbose { get; set; }

    /// <summary>
    /// Writes a message for the exception to standard error and returns the exit code. Throws the
    /// exception again when <see cref="CanReport"/> is <see langword="false"/>.
    /// </summary>
    public static int Report(Exception exception)
    {
        switch (exception)
        {
            case UnauthorizedApiException unauthorized:
                WriteProblem(unauthorized);

                WriteGuidance(
                    unauthorized,
                    "Authentication is required or your session has expired. "
                    + "Run 'fargo identity login', or pass --username and --password.");

                WriteVerboseDetails(unauthorized);
                return 1;

            case ForbiddenApiException forbidden:
                WriteProblem(forbidden);

                WriteGuidance(forbidden, "You do not have permission to perform this action.");

                WriteVerboseDetails(forbidden);
                return 1;

            case BadRequestApiException badRequest:
                WriteProblem(badRequest);

                WriteGuidance(
                    badRequest,
                    "The server rejected the request. Check the command arguments and try again.");

                WriteValidationErrors(badRequest);

                WriteVerboseDetails(badRequest);
                return 1;

            case NotFoundApiException notFound:
                WriteProblem(notFound);

                WriteGuidance(
                    notFound,
                    "The requested resource does not exist or you do not have access to it.");

                WriteVerboseDetails(notFound);
                return 1;

            case ConflictApiException conflict:
                WriteProblem(conflict);

                WriteGuidance(
                    conflict,
                    "The request conflicts with the current state of the resource.");

                if (conflict.RetryAfter is { } conflictRetryAfter)
                {
                    Console.Error.WriteLine(
                        $"Try again in {Math.Ceiling(conflictRetryAfter.TotalSeconds):0} second(s).");
                }

                WriteVerboseDetails(conflict);
                return 1;

            case UnprocessableEntityApiException unprocessable:
                WriteProblem(unprocessable);

                WriteGuidance(
                    unprocessable,
                    "The server understood the request but cannot process it.");

                WriteVerboseDetails(unprocessable);
                return 1;

            case TooManyRequestsApiException tooMany:
                WriteProblem(tooMany);

                WriteGuidance(tooMany, "Too many requests. Wait a moment and try again.");

                if (tooMany.RetryAfter is { } retryAfter)
                {
                    Console.Error.WriteLine(
                        $"Try again in {Math.Ceiling(retryAfter.TotalSeconds):0} second(s).");
                }

                WriteVerboseDetails(tooMany);
                return 1;

            case FargoApiException api:
                Console.Error.WriteLine(api.Message);

                WriteVerboseDetails(api);
                return 1;

            case CredentialStoreUnavailableException credentialStore:
                Console.Error.WriteLine(credentialStore.Message);

                WriteVerboseDetails(credentialStore);
                return 1;

            default:
                if (IsConnectivityError(exception))
                {
                    WriteConnectivityError(exception);

                    WriteVerboseDetails(exception);
                    return 1;
                }

                // Not an error we specialize in; let the caller decide.
                throw exception;
        }
    }

    /// <summary>
    /// Reports whether <see cref="Report"/> can render the exception. Has no side effects, so it is safe
    /// in an exception filter.
    /// </summary>
    public static bool CanReport(Exception exception) =>
        exception is FargoApiException or CredentialStoreUnavailableException
        || IsConnectivityError(exception);

    /// <summary>
    /// Calls <see cref="Report"/> when <see cref="CanReport"/> accepts the exception; otherwise returns
    /// <see langword="false"/> so the exception propagates.
    /// </summary>
    public static bool TryReport(Exception exception, out int exitCode)
    {
        if (!CanReport(exception))
        {
            exitCode = 0;
            return false;
        }

        exitCode = Report(exception);
        return true;
    }

    private static bool IsConnectivityError(Exception exception)
    {
        // Unwrap to inspect inner exceptions too: the HTTP/timeout stack often
        // wraps a SocketException inside an HttpRequestException, and Kiota may
        // surface a TaskCanceledException for timeouts.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case HttpRequestException:
                case SocketException:
                case IOException:
                // A request timeout surfaces as a cancellation that was not
                // requested by the user.
                case TaskCanceledException:
                case OperationCanceledException:
                    return true;
            }
        }

        return false;
    }

    private static void WriteConnectivityError(Exception exception)
    {
        Console.Error.WriteLine(
            "Could not connect to the Fargo API. Make sure it is running and the configured API URL "
            + "is correct (check 'fargo config show' or pass --api-server <url>).");
    }

    // The server's "detail" carries the specific, actionable explanation when it has one. Without a detail the
    // response is only a generic status (a bare "Unauthorized", or no body at all), so the CLI supplies its own
    // guidance here; the Fargo.Client library itself stays free of CLI wording.
    private static void WriteGuidance(FargoApiException exception, string guidance)
    {
        if (string.IsNullOrWhiteSpace(exception.Problem?.Detail))
        {
            Console.Error.WriteLine(guidance);
        }
    }

    private static void WriteValidationErrors(FargoApiException exception)
    {
        var problem = exception.Problem;

        if (problem is null)
        {
            return;
        }

        var errors = problem.GetValidationErrors();

        if (errors.Count == 0)
        {
            return;
        }

        Console.Error.WriteLine();

        Console.Error.WriteLine("Validation errors:");

        foreach (var (field, messages) in errors)
        {
            foreach (var message in messages)
            {
                Console.Error.WriteLine($"  - {field}: {message}");
            }
        }
    }

    /// <summary>
    /// When <see cref="Verbose"/> is enabled, writes technical diagnostics for
    /// an error a command has already reported in its own words.
    /// </summary>
    public static void WriteVerboseDiagnostics(Exception exception) => WriteVerboseDetails(exception);

    private static void WriteVerboseDetails(Exception exception)
    {
        if (!Verbose)
        {
            return;
        }

        Console.Error.WriteLine();

        Console.Error.WriteLine("--- Verbose diagnostics ---");

        if (exception is FargoApiException api)
        {
            Console.Error.WriteLine($"HTTP status: {api.StatusCode}");
        }

        for (var current = exception; current is not null; current = current.InnerException)
        {
            Console.Error.WriteLine($"{current.GetType().FullName}: {current.Message}");
        }

        if (exception.StackTrace is not null)
        {
            Console.Error.WriteLine(exception.StackTrace);
        }
    }

    private static void WriteProblem(FargoApiException exception)
    {
        Console.Error.WriteLine(exception.Message);

        var problem = exception.Problem;

        if (problem is null)
        {
            return;
        }

        // Surface the correlation id when the server provides one, which helps
        // when reporting issues.
        var traceId = problem.GetExtensionString("traceId");

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            Console.Error.WriteLine($"Trace ID: {traceId}");
        }

        // The stable error code, to look the error up in the API reference (GET /v1/metadata/error-codes).
        if (!string.IsNullOrWhiteSpace(problem.ErrorCode))
        {
            Console.Error.WriteLine($"Error code: {problem.ErrorCode}");
        }
    }
}
