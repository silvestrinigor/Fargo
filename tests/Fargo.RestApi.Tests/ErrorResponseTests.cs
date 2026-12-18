using Fargo.Application.Common.Actors;
using Fargo.Application.Exceptions.Stock;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Exceptions.Articles;
using Fargo.Core.Exceptions.SupplyOrders;
using Fargo.Core.Informations;
using Fargo.RestApi.ExceptionHandlers;
using Fargo.RestApi.Hosting;
using Fargo.RestApi.JsonConverters;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using UnitsNet;

namespace Fargo.RestApi.Tests;

public class ErrorResponseTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions(JsonSerializerDefaults.Web).AddFargoJsonConverters();

    [Fact]
    public async Task ACodedCoreError_ShouldReportItsCodeAndParameters()
    {
        var exception = new ArticleExternalIdInUseFargoCoreException(new ExternalId("1234"));

        var body = await WriteAsync(new CoreExceptionHandler(ProblemDetails()), exception);

        Assert.Equal(409, body.GetProperty("status").GetInt32());
        Assert.Equal("Article.ExternalIdInUse", body.GetProperty("errorCode").GetString());
        Assert.Equal("1234", body.GetProperty("parameters").GetProperty("externalId").GetString());
        Assert.Equal("The external id '1234' is already assigned to another article.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task ACodedApplicationError_ShouldReportTheValuesOfItsException()
    {
        var exception = new StockInsufficientFargoApplicationException(Guid.NewGuid(), Guid.NewGuid(), available: 2, needed: 5);

        var body = await WriteAsync(new ApplicationExceptionHandler(ProblemDetails()), exception);

        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal(FargoErrorCodes.StockInsufficient, body.GetProperty("errorCode").GetString());
        Assert.Equal(2, body.GetProperty("parameters").GetProperty("available").GetDouble());
        Assert.Equal(5, body.GetProperty("parameters").GetProperty("needed").GetDouble());
    }

    [Fact]
    public async Task ASupplyOrderStatusError_ShouldReportTheStatus()
    {
        var body = await WriteAsync(
            new CoreExceptionHandler(ProblemDetails()),
            new SupplyOrderNotDraftFargoCoreException(SupplyOrderStatus.Placed));

        Assert.Equal(FargoErrorCodes.SupplyOrderNotDraft, body.GetProperty("errorCode").GetString());
        Assert.Equal("Placed", body.GetProperty("parameters").GetProperty("status").GetString());
    }

    [Fact]
    public async Task AnUncodedError_ShouldReportTheGenericCodeOfItsType()
    {
        var body = await WriteAsync(
            new CoreExceptionHandler(ProblemDetails()),
            new FargoCoreException("Something is not allowed.", FargoErrorType.InvalidOperation));

        Assert.Equal(FargoErrorCodes.GenericInvalidOperation, body.GetProperty("errorCode").GetString());
        Assert.False(body.TryGetProperty("parameters", out _));
    }

    [Fact]
    public async Task APermissionDenial_ShouldReportItsCodeAndTheMissingPermission()
    {
        var body = await WriteAsync(
            new ApplicationExceptionHandler(ProblemDetails()),
            new ActorPermissionDeniedFargoApplicationException(Guid.NewGuid(), ActorType.User, ActionType.EditArticle));

        Assert.Equal(403, body.GetProperty("status").GetInt32());
        Assert.Equal(FargoErrorCodes.ActorPermissionDenied, body.GetProperty("errorCode").GetString());
        Assert.True(body.GetProperty("parameters").TryGetProperty("actionType", out _));
    }

    [Fact]
    public async Task ARejectedValue_ShouldNameItsFieldWithCodeAndParameters()
    {
        var jsonError = Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Deserialize<Body>("""{"name":"Box","mass":"abc"}""", Options));

        var body = await WriteAsync(
            new BadRequestExceptionHandler(ProblemDetails()),
            new BadHttpRequestException("Failed to read the request body.", jsonError));

        Assert.Equal(FargoErrorCodes.ValueMeasureInvalid, body.GetProperty("errorCode").GetString());

        var detail = Assert.Single(body.GetProperty("errorDetails").EnumerateArray().ToList());
        Assert.Equal("mass", detail.GetProperty("field").GetString());
        Assert.Equal(FargoErrorCodes.ValueMeasureInvalid, detail.GetProperty("code").GetString());
        Assert.Contains("kg", detail.GetProperty("parameters").GetProperty("units").GetString());

        // The English message stays, per field, for clients that do not read codes.
        Assert.True(body.GetProperty("errors").TryGetProperty("mass", out _));
    }

    [Fact]
    public async Task AnUnreadableBody_ShouldReportTheRequestCode()
    {
        var jsonError = Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Body>("{", Options));

        var body = await WriteAsync(
            new BadRequestExceptionHandler(ProblemDetails()),
            new BadHttpRequestException("Failed to read the request body.", jsonError));

        Assert.Equal(FargoErrorCodes.RequestInvalid, body.GetProperty("errorCode").GetString());
        Assert.False(body.TryGetProperty("errorDetails", out _));
    }

    private sealed record Body(string Name, Mass? Mass);

    private static IProblemDetailsService ProblemDetails()
        => Services.GetRequiredService<IProblemDetailsService>();

    private static readonly ServiceProvider Services = new ServiceCollection()
        .AddLogging()
        .AddFargoProblemDetails()
        .BuildServiceProvider();

    private static async Task<JsonElement> WriteAsync(Microsoft.AspNetCore.Diagnostics.IExceptionHandler handler, Exception exception)
    {
        var context = new DefaultHttpContext { RequestServices = Services };
        context.Response.Body = new MemoryStream();
        context.Request.Path = "/v1/test";

        Assert.True(await handler.TryHandleAsync(context, exception, CancellationToken.None));

        context.Response.Body.Position = 0;

        using var document = await JsonDocument.ParseAsync(context.Response.Body);

        return document.RootElement.Clone();
    }
}
