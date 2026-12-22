using Fargo.Client.ErrorHandling;
using Microsoft.Extensions.Time.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Fargo.Client.Tests;

public class ProblemDetailsHandlerTests
{
    private const string ProblemBody =
        """{"title":"Too many requests.","detail":"Try again in 7 seconds.","status":429,"traceId":"abc"}""";

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, typeof(BadRequestApiException))]
    [InlineData(HttpStatusCode.Unauthorized, typeof(UnauthorizedApiException))]
    [InlineData(HttpStatusCode.Forbidden, typeof(ForbiddenApiException))]
    [InlineData(HttpStatusCode.NotFound, typeof(NotFoundApiException))]
    [InlineData(HttpStatusCode.Conflict, typeof(ConflictApiException))]
    [InlineData(HttpStatusCode.UnprocessableEntity, typeof(UnprocessableEntityApiException))]
    [InlineData(HttpStatusCode.TooManyRequests, typeof(TooManyRequestsApiException))]
    [InlineData(HttpStatusCode.InternalServerError, typeof(FargoApiException))]
    public async Task SendAsync_WhenTheResponseIsAnError_ShouldThrowTheTypedException(
        HttpStatusCode status,
        Type expected)
    {
        var exception = await Assert.ThrowsAnyAsync<FargoApiException>(
            () => SendAsync(new HttpResponseMessage(status)));

        Assert.Equal(expected, exception.GetType());
        Assert.Equal((int)status, exception.StatusCode);
    }

    [Fact]
    public async Task SendAsync_WhenTheResponseIsSuccessful_ShouldReturnItUnchanged()
    {
        var response = await SendAsync(new HttpResponseMessage(HttpStatusCode.Created));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SendAsync_WhenTooManyRequestsHasProblemDetails_ShouldKeepThemAndReadRetryAfterSeconds()
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent(ProblemBody, Encoding.UTF8, "application/problem+json"),
        };
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7));

        var exception = await Assert.ThrowsAsync<TooManyRequestsApiException>(() => SendAsync(response));

        Assert.Equal(TimeSpan.FromSeconds(7), exception.RetryAfter);
        Assert.Equal("Too many requests. Try again in 7 seconds.", exception.Message);
        Assert.Equal("abc", exception.Problem!.GetExtensionString("traceId"));
    }

    [Fact]
    public async Task SendAsync_WhenTooManyRequestsHasNoRetryAfter_ShouldLeaveItNull()
    {
        var exception = await Assert.ThrowsAsync<TooManyRequestsApiException>(
            () => SendAsync(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        Assert.Null(exception.RetryAfter);
    }

    [Fact]
    public async Task SendAsync_WhenConflictHasRetryAfter_ShouldExposeIt()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Conflict);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsAsync<ConflictApiException>(() => SendAsync(response));

        Assert.Equal(TimeSpan.FromSeconds(1), exception.RetryAfter);
    }

    [Fact]
    public void ReadRetryAfter_WhenTheHeaderIsADate_ShouldReturnTheTimeLeft()
    {
        var now = new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero);
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(now.AddSeconds(30));

        var wait = ProblemDetailsHandler.ReadRetryAfter(response, new FakeTimeProvider(now));

        Assert.Equal(TimeSpan.FromSeconds(30), wait);
    }

    [Fact]
    public void ReadRetryAfter_WhenTheDateIsInThePast_ShouldReturnZero()
    {
        var now = new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero);
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(now.AddSeconds(-30));

        var wait = ProblemDetailsHandler.ReadRetryAfter(response, new FakeTimeProvider(now));

        Assert.Equal(TimeSpan.Zero, wait);
    }

    [Fact]
    public async Task SendAsync_WhenTheProblemHasAnErrorCode_ShouldKeepTheCodeAndItsParameters()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(
                """{"title":"Password change required.","status":401,"errorCode":"Identity.PasswordChangeRequired","parameters":{"retryAfterSeconds":5}}""",
                Encoding.UTF8,
                "application/problem+json"),
        };

        var exception = await Assert.ThrowsAsync<UnauthorizedApiException>(() => SendAsync(response));

        Assert.Equal("Identity.PasswordChangeRequired", exception.Problem?.ErrorCode);
        Assert.Equal("5", exception.Problem?.GetParameters()["retryAfterSeconds"]);
    }

    [Fact]
    public async Task SendAsync_WhenTheResponseHasNoProblemBody_ShouldUseAFactualStatusMessageWithNoGuidance()
    {
        var exception = await Assert.ThrowsAsync<UnauthorizedApiException>(
            () => SendAsync(new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        Assert.Equal("401 Unauthorized", exception.Message);

        // The client invents no guidance of its own; a host (e.g. the CLI) adds that.
        foreach (var leak in new[] { "fargo", "--", "command", "login" })
        {
            Assert.DoesNotContain(leak, exception.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task SendAsync_WhenTheProblemHasOnlyATitle_ShouldUseTheTitleAsTheMessage()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(
                """{"title":"Unauthorized","status":401}""",
                Encoding.UTF8,
                "application/problem+json"),
        };

        var exception = await Assert.ThrowsAsync<UnauthorizedApiException>(() => SendAsync(response));

        Assert.Equal("Unauthorized", exception.Message);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpResponseMessage response)
    {
        var handler = new ProblemDetailsHandler { InnerHandler = new StubHandler(response) };

        using var invoker = new HttpMessageInvoker(handler);

        return await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "http://api.test/v1/articles"),
            CancellationToken.None);
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(response);
    }
}
