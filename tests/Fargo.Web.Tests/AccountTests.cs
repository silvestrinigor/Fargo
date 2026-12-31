using Fargo.Client.Authentication;
using Fargo.Client.Extensions;
using Fargo.Client.Factories;
using Fargo.Web.Account;
using Fargo.Web.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Fargo.Web.Tests;

public class AccountTests
{
    [Theory]
    [InlineData("Abcdef1!x", null)]
    [InlineData("", "NewPasswordRequired")]
    [InlineData("Ab1!", "PasswordLength")]
    [InlineData("Abcd ef1!x", "PasswordNoSpaces")]
    [InlineData("123456789!", "PasswordLetter")]
    [InlineData("Abcdefgh!", "PasswordDigit")]
    [InlineData("Abcdefgh1", "PasswordSpecial")]
    public void PasswordRules_ShouldFollowTheApiRules(string password, string? expected)
        => Assert.Equal(expected, PasswordRules.Check(password));

    [Fact]
    public void PasswordRules_ShouldKeepTheApiLimits()
    {
        // Password.MinLength and Password.MaxLength in Fargo.Core, which the web app does not reference.
        Assert.Equal(9, PasswordRules.MinLength);
        Assert.Equal(512, PasswordRules.MaxLength);
    }

    [Fact]
    public void Model_ShouldRefuseAMismatchedConfirmationAndAnUnchangedPassword()
    {
        // Assert against the neutral (English) validation text, so the test is stable whatever the machine culture.
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

        var model = new ChangePasswordModel { CurrentPassword = "Abcdef1!x", NewPassword = "Abcdef1!x", ConfirmPassword = "other" };

        var errors = Validate(model);

        Assert.Contains(errors, e => e.MemberNames.Contains("NewPassword") && e.ErrorMessage!.Contains("differ"));
        Assert.Contains(errors, e => e.MemberNames.Contains("ConfirmPassword"));
    }

    [Fact]
    public void Model_ShouldAcceptAValidChange()
    {
        var model = new ChangePasswordModel { CurrentPassword = "Abcdef1!x", NewPassword = "Zyxwvu9#k", ConfirmPassword = "Zyxwvu9#k" };

        Assert.Empty(Validate(model));
    }

    [Fact]
    public async Task GetProfile_ShouldReadTheIdentityAndCountTheAccess()
    {
        await using var provider = await BuildAsync(new ApiHandler());

        var profile = await provider.GetRequiredService<AccountService>().GetProfileAsync();

        Assert.NotNull(profile);
        Assert.Equal("alice", profile.Username);
        Assert.Equal("Alice Smith", profile.FullName);
        Assert.False(profile.IsAdmin);
        Assert.Equal(2, profile.PermissionCount);
        Assert.Equal(1, profile.PartitionCount);
    }

    [Fact]
    public async Task ChangePassword_ShouldSendTheUsernameAndBothPasswords()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<AccountService>().ChangePasswordAsync("alice", "Old1!passw", "New1!passw");

        Assert.Equal(PasswordChangeOutcome.Changed, result.Outcome);

        var request = Assert.Single(handler.Requests, r => r.Method == "PUT");
        Assert.EndsWith("/identity/password", request.Path);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("alice", body.RootElement.GetProperty("nameid").GetString());
        Assert.Equal("Old1!passw", body.RootElement.GetProperty("currentPassword").GetString());
        Assert.Equal("New1!passw", body.RootElement.GetProperty("newPassword").GetString());
    }

    [Fact]
    public async Task ChangePassword_WithAWrongCurrentPassword_ShouldNotLookLikeAnExpiredSession()
    {
        var handler = new ApiHandler { PasswordStatus = HttpStatusCode.Unauthorized, PasswordTitle = "Invalid credentials.", PasswordErrorCode = "Identity.InvalidCredentials" };
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<AccountService>().ChangePasswordAsync("alice", "bad", "New1!passw");

        Assert.Equal(PasswordChangeOutcome.WrongCurrentPassword, result.Outcome);
    }

    [Fact]
    public async Task ChangePassword_WithAnExpiredSession_ShouldPropagate()
    {
        var handler = new ApiHandler { PasswordStatus = HttpStatusCode.Unauthorized, PasswordTitle = "Unauthorized" };
        await using var provider = await BuildAsync(handler);

        await Assert.ThrowsAsync<Fargo.Client.ErrorHandling.UnauthorizedApiException>(
            () => provider.GetRequiredService<AccountService>().ChangePasswordAsync("alice", "Old1!passw", "New1!passw"));
    }

    [Fact]
    public async Task ChangePassword_WithValidationErrors_ShouldReturnThemByField()
    {
        var handler = new ApiHandler { PasswordStatus = HttpStatusCode.BadRequest, PasswordTitle = "Validation failed." };
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<AccountService>().ChangePasswordAsync("alice", "Old1!passw", "weak");

        Assert.Equal(PasswordChangeOutcome.Rejected, result.Outcome);
        var error = Assert.IsType<Fargo.Client.ErrorHandling.BadRequestApiException>(result.Error);
        Assert.Equal(["Too weak."], error.Problem!.GetValidationErrors()["newPassword"]);
    }

    [Fact]
    public async Task Renewal_ShouldChangeThePasswordWithoutASession()
    {
        var handler = new ApiHandler();
        await using var provider = await BuildAsync(handler);

        var result = await provider.GetRequiredService<PasswordRenewalService>().RenewAsync("alice", "Old1!passw", "New1!passw");

        Assert.Equal(PasswordChangeOutcome.Changed, result.Outcome);
        Assert.Contains(handler.Requests, r => r.Method == "PUT" && r.Path.EndsWith("/identity/password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Login_WithAnExpiredPassword_ShouldAskForARenewalInsteadOfFailing()
    {
        await using var provider = await BuildAsync(new ApiHandler { LoginStatus = HttpStatusCode.Unauthorized });

        var result = await provider.GetRequiredService<FargoLoginService>().LoginAsync("alice", "Old1!passw");

        Assert.True(result.PasswordChangeRequired);
        Assert.False(result.Success);
        Assert.Null(result.Error);
    }

    private static List<ValidationResult> Validate(ChangePasswordModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private static async Task<ServiceProvider> BuildAsync(ApiHandler handler)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddMemoryCache();
        services.AddFargo(new Uri("http://api.test"));
        services.AddHttpClient<FargoClientFactory>().ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<TokenSessionStore>();
        services.AddSingleton<UserFargoClients>();
        services.AddSingleton<AuthenticationStateProvider, SignedIn>();
        services.AddSingleton<CurrentUserApi>();
        services.AddSingleton<UserAccessService>();
        services.AddSingleton<AccountService>();
        services.AddSingleton<PasswordRenewalService>();
        services.AddSingleton<FargoLoginService>();
        services.AddSingleton(Localizers.For<Fargo.Web.Resources.PageText>());

        var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<TokenSessionStore>().SaveSessionAsync(
            SignedIn.SessionId, new AuthTokens("token", "refresh", DateTimeOffset.UtcNow.AddHours(1)));

        return provider;
    }

    private sealed class SignedIn : AuthenticationStateProvider
    {
        public const string SessionId = "session";

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(AuthConstants.SessionIdClaim, SessionId)], "test"))));
    }

    private sealed record Recorded(string Method, string Path, string Body);

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<Recorded> Requests { get; } = [];

        public HttpStatusCode? PasswordStatus { get; init; }

        public string PasswordTitle { get; init; } = string.Empty;

        public string? PasswordErrorCode { get; init; }

        public HttpStatusCode? LoginStatus { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;

            Requests.Add(new Recorded(request.Method.Method, path, body));

            if (path.EndsWith("/identity/me", StringComparison.Ordinal))
            {
                return Json("""{"guid":"11111111-1111-1111-1111-111111111111","nameid":"alice","firstName":"Alice","lastName":"Smith","description":"","isAdmin":false}""");
            }

            if (path.EndsWith("/identity/access", StringComparison.Ordinal))
            {
                return Json("""{"guid":"11111111-1111-1111-1111-111111111111","actorType":1,"permissions":[48,52],"partitions":["22222222-2222-2222-2222-222222222222"]}""");
            }

            if (LoginStatus is { } login && path.EndsWith("/identity/login", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(login)
                {
                    Content = new StringContent(
                        """{"title":"Password change required.","status":401,"errorCode":"Identity.PasswordChangeRequired"}""", Encoding.UTF8, "application/problem+json")
                };
            }

            if (PasswordStatus is { } status && path.EndsWith("/identity/password", StringComparison.Ordinal))
            {
                var errors = status == HttpStatusCode.BadRequest ? ""","errors":{"newPassword":["Too weak."]}""" : string.Empty;
                errors += PasswordErrorCode is null ? string.Empty : $$""","errorCode":"{{PasswordErrorCode}}" """.TrimEnd();

                return new HttpResponseMessage(status)
                {
                    Content = new StringContent(
                        $$"""{"title":"{{PasswordTitle}}","status":{{(int)status}}{{errors}}}""", Encoding.UTF8, "application/problem+json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Json(string json)
            => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
