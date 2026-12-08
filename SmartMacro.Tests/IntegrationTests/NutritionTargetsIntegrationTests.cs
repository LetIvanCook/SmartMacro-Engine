using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Engines;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// Integration test cho GET /api/nutrition-targets/recommendation (F5) trên SQLite in-memory.
/// Mỗi test tự đăng ký người dùng riêng; không phụ thuộc file cấu hình bị gitignore.
/// </summary>
public class NutritionTargetsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/api/nutrition-targets/recommendation";

    private readonly CustomWebApplicationFactory _factory;

    public NutritionTargetsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string activity = "moderate", string goal = "maintenance")
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"nutrition{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Nutrition Test User",
            DateOfBirth = new DateOnly(1990, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = activity,
            GoalType = goal
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync(Url);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WithoutBodyMetric_Returns200_InsufficientData()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(Url);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var r = await response.Content.ReadFromJsonAsync<MacroRecommendationResponseDto>();
        r!.Status.Should().Be(MacroRecommendationStatuses.InsufficientData);
        r.Message.Should().NotBeNullOrWhiteSpace();
        r.ProteinG.Should().BeNull();
    }

    [Fact]
    public async Task WithMetricsAndTodayTarget_ReturnsHandCalculatedMacros()
    {
        var client = await CreateAuthenticatedClientAsync(activity: "moderate", goal: "maintenance");
        var today = TestClock.Today;

        (await client.PutAsJsonAsync($"/api/body-metrics/{today:yyyy-MM-dd}",
            new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/daily-targets", new CreateDailyTargetRequestDto
        {
            TargetKcal = 2500m, TargetProteinG = 100m, TargetCarbsG = 300m, TargetFatG = 80m
        })).EnsureSuccessStatusCode();

        var r = await client.GetFromJsonAsync<MacroRecommendationResponseDto>(Url);

        // 70 × 1,6 = 112 g; 625 / 9 → 69 g; 1427 / 4 → 357 g
        r!.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.EnergyGoalKcal.Should().Be(2500m);
        r.EnergyGoalSource.Should().Be(EnergyGoalSources.DailyTarget);
        r.ProteinG.Should().Be(112);
        r.FatG.Should().Be(69);
        r.CarbsG.Should().Be(357);
        r.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task OnlyOwnData_IsUsed()
    {
        var owner = await CreateAuthenticatedClientAsync();
        var other = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;

        (await owner.PutAsJsonAsync($"/api/body-metrics/{today:yyyy-MM-dd}",
            new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m })).EnsureSuccessStatusCode();

        var ownerResult = await owner.GetFromJsonAsync<MacroRecommendationResponseDto>(Url);
        var otherResult = await other.GetFromJsonAsync<MacroRecommendationResponseDto>(Url);

        ownerResult!.Status.Should().Be(MacroRecommendationStatuses.Ok);
        ownerResult.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
        otherResult!.Status.Should().Be(MacroRecommendationStatuses.InsufficientData,
            "người dùng thứ hai chưa có số đo; số đo của người khác không được dùng");
    }

    [Fact]
    public async Task Recommendation_DoesNotCreateDailyTarget()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;
        (await client.PutAsJsonAsync($"/api/body-metrics/{today:yyyy-MM-dd}",
            new BodyMetricUpsertRequestDto { WeightKg = 70m, HeightCm = 175m })).EnsureSuccessStatusCode();

        (await client.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await client.GetAsync("/api/daily-targets/today")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
