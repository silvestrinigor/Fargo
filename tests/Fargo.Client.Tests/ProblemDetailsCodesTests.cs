using Fargo.Client.ErrorHandling;
using System.Text.Json;

namespace Fargo.Client.Tests;

public class ProblemDetailsCodesTests
{
    [Fact]
    public void ShouldReadTheCodeParametersAndFieldErrors()
    {
        var problem = JsonSerializer.Deserialize<FargoProblemDetails>("""
            {
              "status": 400,
              "detail": "Mass must be text with a number and a unit.",
              "errorCode": "Value.MeasureInvalid",
              "parameters": { "units": "mg, g, kg", "maxLength": 100 },
              "errorDetails": [
                { "field": "dimension.lengthX", "code": "Value.MeasureInvalid", "parameters": { "units": "mm, cm" } },
                { "field": "broken" }
              ]
            }
            """)!;

        Assert.Equal("Value.MeasureInvalid", problem.ErrorCode);
        Assert.Equal("mg, g, kg", problem.GetParameters()["units"]);
        Assert.Equal("100", problem.GetParameters()["maxLength"]);

        var detail = Assert.Single(problem.GetErrorDetails());
        Assert.Equal("dimension.lengthX", detail.Field);
        Assert.Equal("mm, cm", detail.Parameters["units"]);
    }

    [Fact]
    public void WithoutTheExtensions_ShouldReturnNothing()
    {
        var problem = JsonSerializer.Deserialize<FargoProblemDetails>("""{ "status": 500 }""")!;

        Assert.Null(problem.ErrorCode);
        Assert.Empty(problem.GetParameters());
        Assert.Empty(problem.GetErrorDetails());
    }
}
