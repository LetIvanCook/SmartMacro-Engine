using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// Integration test cho /api/exercise-logs (F3, ADR 0006) trên SQLite in-memory.
/// Mỗi test tự đăng ký người dùng riêng (activity "moderate", goal "maintenance");
/// "hôm nay" lấy từ TestClock (giờ Việt Nam) giống service. Cân nặng là dữ liệu giả lập.
/// </summary>
public class ExerciseLogIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Jogging = "12020";        // aerobic, 7.5 MET
    private const string WeightTraining = "02054"; // strength, 3.5 MET

    private readonly CustomWebApplicationFactory _factory;

    public ExerciseLogIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"exercise{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Exercise Log Test User",
            DateOfBirth = new DateOnly(1995, 1, 1),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task PutWeightAsync(HttpClient client, DateOnly date, decimal weightKg)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/body-metrics/{date:yyyy-MM-dd}", new BodyMetricUpsertRequestDto { WeightKg = weightKg, HeightCm = 170m });
        response.EnsureSuccessStatusCode();
    }

    private static CreateStrengthExerciseRequestDto SquatRequest() => new()
    {
        ExerciseName = "Squat",
        Sets = new List<ExerciseSetRequestDto>
        {
            new() { Reps = 10, WeightKg = 60m },
            new() { Reps = 8, WeightKg = 70m }
        }
    };

    private static async Task ShouldBe400ProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);
    }

    [Theory]
    [InlineData("GET", "/api/exercise-logs")]
    [InlineData("GET", "/api/exercise-logs/activities")]
    [InlineData("GET", "/api/exercise-logs/estimate?compendiumCode=12020&durationMinutes=30")]
    [InlineData("POST", "/api/exercise-logs/cardio")]
    [InlineData("POST", "/api/exercise-logs/strength")]
    [InlineData("DELETE", "/api/exercise-logs/1")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (url.EndsWith("cardio"))
            request.Content = JsonContent.Create(new CreateCardioExerciseRequestDto { CompendiumCode = Jogging, DurationMinutes = 30 });
        if (url.EndsWith("strength"))
            request.Content = JsonContent.Create(SquatRequest());

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Activities_ReturnsCompendiumCatalog()
    {
        var client = await CreateAuthenticatedClientAsync();

        var activities = await client.GetFromJsonAsync<List<ExerciseActivityResponseDto>>("/api/exercise-logs/activities");

        activities.Should().NotBeEmpty();
        activities!.Should().Contain(a => a.CompendiumCode == Jogging && a.Met == 7.5m && a.Category == "aerobic");
        activities.Should().Contain(a => a.CompendiumCode == WeightTraining && a.Category == "strength");
    }

    [Fact]
    public async Task Cardio_And_Strength_AddGetDelete_RoundTrip()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;
        await PutWeightAsync(client, today, 60m);

        var cardio = await client.PostAsJsonAsync("/api/exercise-logs/cardio",
            new CreateCardioExerciseRequestDto { CompendiumCode = Jogging, DurationMinutes = 30 });
        cardio.StatusCode.Should().Be(HttpStatusCode.Created);
        var cardioItem = await cardio.Content.ReadFromJsonAsync<ExerciseLogItemResponseDto>();
        cardioItem!.LogDate.Should().Be(today);
        cardioItem.EstimatedKcal.Should().Be(195m); // (7,5 − 1) × 60 × 0,5
        cardioItem.BodyWeightKg.Should().Be(60m);

        var strength = await client.PostAsJsonAsync("/api/exercise-logs/strength", SquatRequest());
        strength.StatusCode.Should().Be(HttpStatusCode.Created);
        var strengthItem = await strength.Content.ReadFromJsonAsync<ExerciseLogItemResponseDto>();
        strengthItem!.EstimatedKcal.Should().BeNull();
        strengthItem.KcalNote.Should().NotBeNullOrWhiteSpace();
        strengthItem.Sets.Select(s => (s.SetNumber, s.Reps, s.WeightKg)).Should().Equal((1, 10, 60m), (2, 8, 70m));

        var daily = await client.GetFromJsonAsync<DailyExerciseLogsResponseDto>("/api/exercise-logs");
        daily!.Date.Should().Be(today);
        daily.Items.Should().HaveCount(2);
        daily.TotalEstimatedKcal.Should().Be(195m);
        daily.Disclaimer.Should().Contain("không ảnh hưởng gợi ý tập luyện");
        daily.Items[1].Sets.Should().HaveCount(2);

        var delete = await client.DeleteAsync($"/api/exercise-logs/{strengthItem.ExerciseLogId}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await client.GetFromJsonAsync<DailyExerciseLogsResponseDto>($"/api/exercise-logs?date={today:yyyy-MM-dd}");
        after!.Items.Should().ContainSingle().Which.ExerciseLogId.Should().Be(cardioItem.ExerciseLogId);
    }

    [Fact]
    public async Task Cardio_WithoutWeight_Returns201WithNullKcal()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/exercise-logs/cardio",
            new CreateCardioExerciseRequestDto { CompendiumCode = Jogging, DurationMinutes = 30 });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var item = await response.Content.ReadFromJsonAsync<ExerciseLogItemResponseDto>();
        item!.EstimatedKcal.Should().BeNull();
        item.KcalNote.Should().Contain("cân nặng");
    }

    [Fact]
    public async Task Strength_WithActivityAndMinutes_EstimatesKcal()
    {
        var client = await CreateAuthenticatedClientAsync();
        await PutWeightAsync(client, TestClock.Today, 70m);
        var request = SquatRequest();
        request.CompendiumCode = WeightTraining;
        request.DurationMinutes = 45;

        var response = await client.PostAsJsonAsync("/api/exercise-logs/strength", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var item = await response.Content.ReadFromJsonAsync<ExerciseLogItemResponseDto>();
        item!.EstimatedKcal.Should().Be(131.25m); // (3,5 − 1) × 70 × 0,75
    }

    [Fact]
    public async Task Estimate_ReturnsKcal_AndDoesNotWrite()
    {
        var client = await CreateAuthenticatedClientAsync();
        await PutWeightAsync(client, TestClock.Today, 60m);

        var estimate = await client.GetFromJsonAsync<ExerciseKcalEstimateResponseDto>(
            $"/api/exercise-logs/estimate?compendiumCode={Jogging}&durationMinutes=30");

        estimate!.EstimatedKcal.Should().Be(195m);
        estimate.Met.Should().Be(7.5m);

        var daily = await client.GetFromJsonAsync<DailyExerciseLogsResponseDto>("/api/exercise-logs");
        daily!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteOtherUsersLog_Returns404_AndLogStays()
    {
        var owner = await CreateAuthenticatedClientAsync();
        var other = await CreateAuthenticatedClientAsync();

        var created = await owner.PostAsJsonAsync("/api/exercise-logs/strength", SquatRequest());
        var item = await created.Content.ReadFromJsonAsync<ExerciseLogItemResponseDto>();

        var response = await other.DeleteAsync($"/api/exercise-logs/{item!.ExerciseLogId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(404);

        var ownerDaily = await owner.GetFromJsonAsync<DailyExerciseLogsResponseDto>("/api/exercise-logs");
        ownerDaily!.Items.Should().ContainSingle();

        var otherDaily = await other.GetFromJsonAsync<DailyExerciseLogsResponseDto>("/api/exercise-logs");
        otherDaily!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteMissing_Returns404()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/api/exercise-logs/999999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData("99999", 30)]
    [InlineData(WeightTraining, 30)] // strength code cho cardio
    [InlineData(Jogging, 0)]
    [InlineData(Jogging, 601)]
    public async Task Cardio_InvalidInput_Returns400ProblemDetails(string? code, int minutes)
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/exercise-logs/cardio",
            new CreateCardioExerciseRequestDto { CompendiumCode = code, DurationMinutes = minutes });

        await ShouldBe400ProblemAsync(response);
    }

    [Fact]
    public async Task Cardio_FutureDate_Returns400ProblemDetails()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/exercise-logs/cardio", new CreateCardioExerciseRequestDto
        {
            CompendiumCode = Jogging,
            DurationMinutes = 30,
            LogDate = TestClock.Today.AddDays(1)
        });

        await ShouldBe400ProblemAsync(response);
    }

    [Fact]
    public async Task Strength_InvalidInput_Returns400ProblemDetails()
    {
        var client = await CreateAuthenticatedClientAsync();

        var emptyName = SquatRequest();
        emptyName.ExerciseName = "  ";
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", emptyName));

        var noSets = SquatRequest();
        noSets.Sets = new List<ExerciseSetRequestDto>();
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", noSets));

        var badReps = SquatRequest();
        badReps.Sets![0].Reps = 101;
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", badReps));

        var badWeight = SquatRequest();
        badWeight.Sets![0].WeightKg = 500.5m;
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", badWeight));

        var codeWithoutMinutes = SquatRequest();
        codeWithoutMinutes.CompendiumCode = WeightTraining;
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", codeWithoutMinutes));

        var aerobicCode = SquatRequest();
        aerobicCode.CompendiumCode = Jogging;
        aerobicCode.DurationMinutes = 30;
        await ShouldBe400ProblemAsync(await client.PostAsJsonAsync("/api/exercise-logs/strength", aerobicCode));

        var daily = await client.GetFromJsonAsync<DailyExerciseLogsResponseDto>("/api/exercise-logs");
        daily!.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/api/exercise-logs/estimate?compendiumCode=12020")]
    [InlineData("/api/exercise-logs/estimate?compendiumCode=12020&durationMinutes=0")]
    [InlineData("/api/exercise-logs/estimate?durationMinutes=30")]
    public async Task Estimate_InvalidInput_Returns400ProblemDetails(string url)
    {
        var client = await CreateAuthenticatedClientAsync();

        await ShouldBe400ProblemAsync(await client.GetAsync(url));
    }

    [Fact]
    public async Task GetDaily_FutureDate_Returns400ProblemDetails()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/api/exercise-logs?date={TestClock.Today.AddDays(1):yyyy-MM-dd}");

        await ShouldBe400ProblemAsync(response);
    }
}
