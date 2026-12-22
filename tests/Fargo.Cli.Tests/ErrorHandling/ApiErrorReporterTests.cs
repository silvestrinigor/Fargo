using Fargo.Cli.ErrorHandling;
using Fargo.Client.ErrorHandling;

namespace Fargo.Cli.Tests.ErrorHandling;

public class ApiErrorReporterTests
{
    [Fact]
    public void Unauthorized_WithoutAServerDetail_ShouldAddTheCliLoginGuidance()
    {
        var output = Report(new UnauthorizedApiException(problem: null, "401 Unauthorized"));

        Assert.Contains("fargo identity login", output);
        Assert.Contains("--username", output);
        Assert.Contains("--password", output);
    }

    [Fact]
    public void BadRequest_WithoutAServerDetail_ShouldAddTheCliArgumentsGuidance()
    {
        var output = Report(new BadRequestApiException(problem: null, "400 Bad Request"));

        Assert.Contains("Check the command arguments", output);
    }

    [Fact]
    public void NotFound_WithoutAServerDetail_ShouldReproduceTheGenericLine()
    {
        var output = Report(new NotFoundApiException(problem: null, "404 Not Found"));

        Assert.Contains("does not exist", output);
    }

    [Fact]
    public void Unauthorized_WithAServerDetail_ShouldShowTheDetailAndSuppressTheGenericGuidance()
    {
        var problem = new FargoProblemDetails
        {
            Title = "Unauthorized",
            Detail = "The provided credentials are invalid.",
        };

        var output = Report(new UnauthorizedApiException(problem, "Unauthorized The provided credentials are invalid."));

        Assert.Contains("The provided credentials are invalid.", output);
        Assert.DoesNotContain("fargo identity login", output);
    }

    // Captures what the reporter writes to standard error. Tests in one class do not run in parallel, and no
    // other test redirects the console, so the global redirect is safe here.
    private static string Report(Exception exception)
    {
        var original = Console.Error;
        var buffer = new StringWriter();

        try
        {
            Console.SetError(buffer);

            ApiErrorReporter.Report(exception);
        }
        finally
        {
            Console.SetError(original);
        }

        return buffer.ToString();
    }
}
