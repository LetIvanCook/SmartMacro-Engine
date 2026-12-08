using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// Integration test cho GET /api/progress (F1) trên SQLite in-memory.
/// Mỗi test tự đăng ký người dùng riêng; không phụ thuộc file cấu hình bị gitignore.
/// </summary>
public class ProgressIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ProgressIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"progress_{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Progress Test User",
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<FoodResponseDto> CreateFoodAsync(HttpClient client)
    {
        var resp = await client.PostAsJsonAsync("/api/foods", new CreateFoodRequestDto
        {
            FoodName = $"ProgressFood_{Guid.NewGuid():N}",
            KcalPer100g = 200m,
            ProteinGPer100g = 20m,
            CarbsGPer100g = 25m,
            FatGPer100g = 5m
        });
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await resp.Content.ReadFromJsonAsync<FoodResponseDto>())!;
    }

    private static async Task LogAsync(HttpClient client, long foodId, DateOnly date, decimal grams)
    {
        var resp = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            FoodId = foodId,
            Date = date,
            MealSlot = "Lunch",
            ConsumedGrams = grams
        });
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task GetProgress_WithoutToken_Returns401()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/progress?metric=calories&days=7");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/progress?metric=foo&days=7")]
    [InlineData("/api/progress?metric=calories&days=10")]
    [InlineData("/api/progress?days=7")]
    [InlineData("/api/progress?metric=calories")]
    [InlineData("/api/progress?metric=calories&days=abc")]
    public async Task GetProgress_InvalidParameters_Returns400ProblemDetails(string url)
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(url);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // GlobalExceptionHandler (có sẵn) ghi ProblemDetails với Content-Type application/json,
        // còn lỗi model binding (days=abc) dùng application/problem+json; kiểm tra nội dung thay vì media type.
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);
        problem.Title.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetProgress_Calories_ReturnsOwnDataPerDay_WithNullGapsAndStepTargets()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;
        var food = await CreateFoodAsync(client);

        var targetResp = await client.PostAsJsonAsync("/api/daily-targets", new CreateDailyTargetRequestDto
        {
            Date = today.AddDays(-3),
            TargetKcal = 2000m,
            TargetProteinG = 150m,
            TargetCarbsG = 200m,
            TargetFatG = 60m
        });
        targetResp.StatusCode.Should().Be(HttpStatusCode.Created);

        await LogAsync(client, food.FoodId, today.AddDays(-5), 500m); // 1000 kcal, trước mục tiêu
        await LogAsync(client, food.FoodId, today.AddDays(-2), 1000m); // 2000 kcal, đạt
        await LogAsync(client, food.FoodId, today, 300m);              // 600 kcal, hôm nay

        var response = await client.GetAsync("/api/progress?metric=calories&days=7");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = (await response.Content.ReadFromJsonAsync<ProgressResponseDto>())!;
        result.Metric.Should().Be("calories");
        result.To.Should().Be(today);

        var series = result.Series.Single();
        series.Points.Should().HaveCount(7);
        series.Points.Select(p => p.Value).Should().Equal(null, 1000m, null, null, 2000m, null, 600m);
        series.Points.Select(p => p.Target).Should().Equal(null, null, null, 2000m, 2000m, 2000m, 2000m);
        series.Summary.DaysWithData.Should().Be(2);
        series.Summary.DaysWithTarget.Should().Be(1);
        series.Summary.DaysWithinTarget.Should().Be(1);
        series.Summary.Average.Should().Be(1500m);

        // Cùng con số với /api/meal-logs/summary cho hôm nay.
        var summary = await client.GetFromJsonAsync<DailyMacroSummaryResponseDto>(
            $"/api/meal-logs/summary?date={today:yyyy-MM-dd}");
        series.Points[^1].Value.Should().Be(summary!.Consumed.Kcal);
    }

    [Fact]
    public async Task GetProgress_OtherUserCannotSeeData()
    {
        var owner = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;
        var food = await CreateFoodAsync(owner);
        await LogAsync(owner, food.FoodId, today.AddDays(-1), 500m);
        var weightResp = await owner.PutAsJsonAsync(
            $"/api/body-metrics/{today:yyyy-MM-dd}", new BodyMetricUpsertRequestDto { WeightKg = 70m });
        weightResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var targetResp = await owner.PostAsJsonAsync("/api/daily-targets", new CreateDailyTargetRequestDto
        {
            Date = today.AddDays(-6),
            TargetKcal = 2000m,
            TargetProteinG = 150m,
            TargetCarbsG = 200m,
            TargetFatG = 60m
        });
        targetResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var other = await CreateAuthenticatedClientAsync();

        foreach (var metric in new[] { "calories", "macros", "weight" })
        {
            var result = await other.GetFromJsonAsync<ProgressResponseDto>($"/api/progress?metric={metric}&days=30");
            result!.Series.Should().NotBeEmpty();
            result.Series.SelectMany(s => s.Points).Should().OnlyContain(p => p.Value == null && p.Target == null);
            result.Series.Should().OnlyContain(s => s.Summary.DaysWithData == 0 && s.Target == null);
        }
    }

    [Fact]
    public async Task GetProgress_Weight_ReturnsRecordedWeights()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;
        foreach (var (offset, weight) in new[] { (-10, 72m), (-4, 71.4m), (0, 70.8m) })
        {
            var resp = await client.PutAsJsonAsync(
                $"/api/body-metrics/{today.AddDays(offset):yyyy-MM-dd}",
                new BodyMetricUpsertRequestDto { WeightKg = weight, HeightCm = 175m });
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var result = await client.GetFromJsonAsync<ProgressResponseDto>("/api/progress?metric=weight&days=7");

        var series = result!.Series.Single();
        series.Key.Should().Be("weight_kg");
        series.Points.Select(p => p.Value).Should().Equal(null, null, 71.4m, null, null, null, 70.8m);
        series.Summary.DaysWithData.Should().Be(2);
        series.Summary.ExcludesToday.Should().BeFalse();
    }
}
