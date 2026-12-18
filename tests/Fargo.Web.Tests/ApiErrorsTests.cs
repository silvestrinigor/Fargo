using Fargo.Client.ErrorHandling;
using Fargo.Web.Common;
using Fargo.Web.Resources;
using System.Text.Json;

namespace Fargo.Web.Tests;

public class ApiErrorsTests
{
    private readonly ApiErrors errors = new(Localizers.For<ApiErrorText>());

    [Fact]
    public void AKnownCode_ShouldBeWordedWithItsParameters()
    {
        var exception = Api(400, """{ "errorCode": "Stock.Insufficient", "parameters": { "available": 2, "needed": 5 } }""");

        Assert.Equal("There is not enough stock: 2 available, 5 needed.", errors.Message(exception));
    }

    [Fact]
    public void AnUnknownCode_ShouldFallBackToTheStatus()
    {
        var exception = Api(403, """{ "errorCode": "Future.Code", "detail": "English detail." }""");

        Assert.Equal("You do not have permission to do this.", errors.Message(exception));
    }

    [Fact]
    public void AnUnknownCodeAndStatus_ShouldFallBackToTheDetail()
    {
        var exception = Api(418, """{ "errorCode": "Future.Code", "detail": "English detail." }""");

        Assert.Equal("English detail.", errors.Message(exception));
    }

    [Fact]
    public void ANetworkFailure_ShouldSaySo()
        => Assert.Equal("The Fargo server could not be reached. Please try again.", errors.Message(new HttpRequestException()));

    [Fact]
    public void FieldErrors_ShouldWordEachFieldFromItsCode()
    {
        var exception = Api(400, """
            {
              "errorCode": "Value.MeasureInvalid",
              "errors": { "mass": ["Mass must be text."], "name": ["Name is required."] },
              "errorDetails": [ { "field": "mass", "code": "Value.MeasureInvalid", "parameters": { "units": "g, kg" } } ]
            }
            """);

        var fields = errors.FieldErrors(exception);

        Assert.Equal(["Write a number and a unit. Units: g, kg."], fields["mass"]);
        Assert.Equal(["Name is required."], fields["name"]);
    }

    private static FargoApiException Api(int status, string json)
        => new(status, JsonSerializer.Deserialize<FargoProblemDetails>(json), "failed");
}
