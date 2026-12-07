using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Engines;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// Integration test cho /api/body-metrics và /api/workout-suggestions (S3-02) trên SQLite in-memory.
/// Mỗi test tự đăng ký một người dùng riêng; không phụ thuộc file cấu hình bị gitignore.
/// </summary>
public class WorkoutSuggestionsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly DateOnly DateOfBirth = new(1990, 1, 1);

    private readonly CustomWebApplicationFactory _factory;

    public WorkoutSuggestionsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"workout{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Workout Test User",
            DateOfBirth = DateOfBirth,
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "cutting"
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Theory]
    [InlineData("GET", "/api/workout-suggestions/today")]
    [InlineData("GET", "/api/body-metrics/latest")]
    [InlineData("PUT", "/api/body-metrics/2026-01-01")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PutMetrics_ThenGetLatest_ThenGetSuggestions_ReturnsComputedResult()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;

        var put = await client.PutAsJsonAsync($"/api/body-metrics/{today:yyyy-MM-dd}",
            new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m });
        put.StatusCode.Should().Be(HttpStatusCode.OK);

        var latest = await client.GetFromJsonAsync<BodyMetricResponseDto>("/api/body-metrics/latest");
        latest!.RecordedDate.Should().Be(today);
        latest.WeightKg.Should().Be(70m);
        latest.HeightCm.Should().Be(175m);

        var response = await client.GetAsync("/api/workout-suggestions/today");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<WorkoutSuggestionResponseDto>();

        var age = new EnergyCalculator().CalculateAgeYears(DateOfBirth, today);
        result!.Date.Should().Be(today);
        result.Profile.AgeYears.Should().Be(age);
        result.BmrKcal.Should().Be(10m * 70m + 6.25m * 175m - 5m * age + 5m);
        result.Pal.Should().Be(1.85m);
        result.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
        result.ConsumedKcal.Should().Be(0m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.BelowTarget, "chưa ghi bữa ăn nào hôm nay");
        result.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetSuggestions_WithoutAnyBodyMetric_Returns404()
    {
        var client = await CreateAuthenticatedClientAsync();

        var suggestions = await client.GetAsync("/api/workout-suggestions/today");
        var latest = await client.GetAsync("/api/body-metrics/latest");

        suggestions.StatusCode.Should().Be(HttpStatusCode.NotFound);
        latest.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PutMetrics_FutureDate_Returns400()
    {
        var client = await CreateAuthenticatedClientAsync();
        var tomorrow = TestClock.Today.AddDays(1);

        var response = await client.PutAsJsonAsync($"/api/body-metrics/{tomorrow:yyyy-MM-dd}",
            new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
