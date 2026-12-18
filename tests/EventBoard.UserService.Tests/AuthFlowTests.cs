using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EventBoard.UserService.Contracts;
using Xunit;

namespace EventBoard.UserService.Tests;

/// <summary>Register, login, refresh against a real PostgreSQL (skipped when TEST_PG_CONNECTION is not set).</summary>
public class AuthFlowTests : IClassFixture<TestAppFactory>
{
    private readonly HttpClient _client;

    public AuthFlowTests(TestAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static string NewEmail() => $"flow{Guid.NewGuid():N}@example.com";

    [PostgresFact]
    public async Task Register_then_login_then_refresh_works()
    {
        var email = NewEmail();

        var register = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = "pass123", DisplayName = "Flow User" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var registered = await register.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(registered);
        Assert.False(string.IsNullOrEmpty(registered!.Token));
        Assert.Equal(email, registered.User.UserName);
        Assert.Equal("flow_user", registered.User.ProfileSlug);

        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = "pass123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loggedIn = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(loggedIn);

        // The token works on a user endpoint.
        var me = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loggedIn!.Token);
        var meResponse = await _client.SendAsync(me);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var profile = await meResponse.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.Equal(email, profile!.Email);

        // Refresh gives a new token for the same user.
        var refresh = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refresh.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loggedIn.Token);
        var refreshed = await _client.SendAsync(refresh);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var refreshedBody = await refreshed.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.Equal(loggedIn.User.Id, refreshedBody!.User.Id);
    }

    [PostgresFact]
    public async Task Login_with_wrong_password_returns_401()
    {
        var email = NewEmail();
        await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = "pass123", DisplayName = "Wrong Pw" });

        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = "not-the-password1" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [PostgresFact]
    public async Task Duplicate_register_returns_400_with_the_identity_message()
    {
        var email = NewEmail();
        var first = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = "pass123", DisplayName = "Dup One" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = "pass123", DisplayName = "Dup Two" });
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var body = await second.Content.ReadAsStringAsync();
        Assert.Contains("is already taken", body);
    }

    [Fact]
    public async Task Refresh_with_a_garbage_token_returns_401()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-token");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_token_returns_401()
    {
        var response = await _client.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
