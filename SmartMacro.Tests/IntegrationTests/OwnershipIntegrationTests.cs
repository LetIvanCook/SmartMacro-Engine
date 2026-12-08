using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// SEC-01: các endpoint có userId trong URL chỉ phục vụ chính người gọi (user id lấy từ JWT).
/// Id của người khác trả 404, giống hệt id không tồn tại, để không dò được tài khoản có thật.
/// </summary>
public class OwnershipIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public OwnershipIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, long UserId)> CreateUserAsync(string fullName)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Email = $"owner_{Guid.NewGuid():N}@example.com",
            Password = "Password123!",
            FullName = fullName,
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = "female",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth.UserId);
    }

    // ── GET /api/users/{id} ─────────────────────────────────────────

    [Fact]
    public async Task GetUser_Owner_ReturnsOk()
    {
        var (client, userId) = await CreateUserAsync("Owner A");

        var response = await client.GetAsync($"/api/users/{userId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var user = await response.Content.ReadFromJsonAsync<UserDto>();
        user!.UserId.Should().Be(userId);
    }

    [Fact]
    public async Task GetUser_OtherUser_ReturnsNotFound_SameAsNonExistentId()
    {
        var (clientA, _) = await CreateUserAsync("Owner A");
        var (_, userIdB) = await CreateUserAsync("Owner B");

        var otherResponse = await clientA.GetAsync($"/api/users/{userIdB}");
        var missingResponse = await clientA.GetAsync("/api/users/999999999");

        otherResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        missingResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Cùng một ProblemDetails (chỉ khác traceId của từng request), không lộ dữ liệu của B
        var otherProblem = await otherResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        var missingProblem = await missingResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        otherProblem.Should().NotBeNull();
        otherProblem!.Should().BeEquivalentTo(missingProblem!, o => o.Excluding(p => p.Extensions));
        (await otherResponse.Content.ReadAsStringAsync()).Should().NotContain("Owner B");
    }

    [Fact]
    public async Task GetUser_WithoutToken_ReturnsUnauthorized()
    {
        var (_, userId) = await CreateUserAsync("Owner A");
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync($"/api/users/{userId}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── PUT /api/users/{id} ─────────────────────────────────────────

    [Fact]
    public async Task UpdateUser_Owner_ReturnsNoContentAndUpdates()
    {
        var (client, userId) = await CreateUserAsync("Owner A");

        var response = await client.PutAsJsonAsync($"/api/users/{userId}",
            new UpdateUserRequestDto { FullName = "Owner A Renamed" });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var user = await client.GetFromJsonAsync<UserDto>($"/api/users/{userId}");
        user!.FullName.Should().Be("Owner A Renamed");
    }

    [Fact]
    public async Task UpdateUser_OtherUser_ReturnsNotFound_AndDoesNotChangeData()
    {
        var (clientA, _) = await CreateUserAsync("Owner A");
        var (clientB, userIdB) = await CreateUserAsync("Owner B");

        var response = await clientA.PutAsJsonAsync($"/api/users/{userIdB}",
            new UpdateUserRequestDto { FullName = "Hacked by A" });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var userB = await clientB.GetFromJsonAsync<UserDto>($"/api/users/{userIdB}");
        userB!.FullName.Should().Be("Owner B");
    }

    [Fact]
    public async Task UpdateUser_WithoutToken_ReturnsUnauthorized()
    {
        var (client, userId) = await CreateUserAsync("Owner A");
        var anonymous = _factory.CreateClient();

        var response = await anonymous.PutAsJsonAsync($"/api/users/{userId}",
            new UpdateUserRequestDto { FullName = "Anonymous" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var user = await client.GetFromJsonAsync<UserDto>($"/api/users/{userId}");
        user!.FullName.Should().Be("Owner A");
    }

    // ── DELETE /api/users/{id} ──────────────────────────────────────

    [Fact]
    public async Task DeleteUser_Owner_ReturnsNoContent()
    {
        var (client, userId) = await CreateUserAsync("Owner A");

        var response = await client.DeleteAsync($"/api/users/{userId}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteUser_OtherUser_ReturnsNotFound_AndUserStillExists()
    {
        var (clientA, _) = await CreateUserAsync("Owner A");
        var (clientB, userIdB) = await CreateUserAsync("Owner B");

        var response = await clientA.DeleteAsync($"/api/users/{userIdB}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var stillThere = await clientB.GetAsync($"/api/users/{userIdB}");
        stillThere.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteUser_WithoutToken_ReturnsUnauthorized()
    {
        var (client, userId) = await CreateUserAsync("Owner A");
        var anonymous = _factory.CreateClient();

        var response = await anonymous.DeleteAsync($"/api/users/{userId}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var stillThere = await client.GetAsync($"/api/users/{userId}");
        stillThere.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── GET /api/dashboard/{userId}/dashboard ───────────────────────

    [Fact]
    public async Task GetDashboard_Owner_ReturnsOk()
    {
        var (client, userId) = await CreateUserAsync("Owner A");

        var response = await client.GetAsync($"/api/dashboard/{userId}/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dashboard = await response.Content.ReadFromJsonAsync<UserDashboardResponseDto>();
        dashboard!.UserId.Should().Be(userId);
    }

    [Fact]
    public async Task GetDashboard_OtherUser_ReturnsNotFound()
    {
        var (clientA, _) = await CreateUserAsync("Owner A");
        var (_, userIdB) = await CreateUserAsync("Owner B");

        var response = await clientA.GetAsync($"/api/dashboard/{userIdB}/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain($"User with ID {userIdB} not found.");
        body.Should().NotContain("Owner B");
    }

    [Fact]
    public async Task GetDashboard_WithoutToken_ReturnsUnauthorized()
    {
        var (_, userId) = await CreateUserAsync("Owner A");
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync($"/api/dashboard/{userId}/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
