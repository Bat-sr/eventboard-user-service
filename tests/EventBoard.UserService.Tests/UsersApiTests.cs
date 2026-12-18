using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EventBoard.UserService.Contracts;
using Xunit;

namespace EventBoard.UserService.Tests;

public class UsersApiTests : IClassFixture<TestAppFactory>
{
    private readonly HttpClient _client;

    public UsersApiTests(TestAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private HttpRequestMessage With(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return request;
    }

    private async Task<AuthResponse> RegisterAsync(string displayName)
    {
        var email = $"u{Guid.NewGuid():N}@example.com";
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest { Email = email, Password = "pass123", DisplayName = displayName });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    [PostgresFact]
    public async Task Lookup_with_a_service_token_returns_names()
    {
        var user = await RegisterAsync("Lookup Person");

        var response = await _client.SendAsync(With(HttpMethod.Post, "/api/users/lookup", TestKeys.ServiceToken(),
            new LookupRequest { Ids = new List<string> { user.User.Id, "missing-id" } }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<List<UserLookupDto>>();
        Assert.Single(list!);
        Assert.Equal("Lookup Person", list![0].DisplayName);
    }

    [PostgresFact]
    public async Task Get_by_id_works_for_service_and_user_tokens_but_not_anonymously()
    {
        var user = await RegisterAsync("By Id");

        var anonymous = await _client.GetAsync("/api/users/" + user.User.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var service = await _client.SendAsync(With(HttpMethod.Get, "/api/users/" + user.User.Id, TestKeys.ServiceToken()));
        Assert.Equal(HttpStatusCode.OK, service.StatusCode);

        var asUser = await _client.SendAsync(With(HttpMethod.Get, "/api/users/" + user.User.Id, user.Token));
        Assert.Equal(HttpStatusCode.OK, asUser.StatusCode);
    }

    [PostgresFact]
    public async Task Public_endpoint_needs_no_token()
    {
        var user = await RegisterAsync("Public Person");

        var response = await _client.GetAsync($"/api/users/{user.User.Id}/public");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<PublicUserDto>();
        Assert.Equal("public_person", body!.ProfileSlug);
    }

    [PostgresFact]
    public async Task Update_me_changes_only_the_token_user()
    {
        var user = await RegisterAsync("Before Name");

        var update = await _client.SendAsync(With(HttpMethod.Put, "/api/users/me", user.Token,
            new UpdateProfileRequest { DisplayName = "After Name", About = "hello", Tags = "a,b", Interests = "Sports", AvatarUrl = null }));
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var me = await _client.SendAsync(With(HttpMethod.Get, "/api/users/me", user.Token));
        var profile = await me.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.Equal("After Name", profile!.DisplayName);
        Assert.Equal("hello", profile.About);
    }
}
