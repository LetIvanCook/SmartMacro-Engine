using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;

namespace SmartMacro.Tests.IntegrationTests;

public class MealLogsIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public MealLogsIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"meallog_{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "MealLog Test User",
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintain"
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var authData = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authData!.AccessToken);
        return client;
    }

    private static async Task<FoodResponseDto> CreateFoodAsync(
        HttpClient client,
        string name,
        decimal kcal,
        decimal protein,
        decimal carbs,
        decimal fat)
    {
        var resp = await client.PostAsJsonAsync("/api/foods", new CreateFoodRequestDto
        {
            FoodName = $"{name}_{Guid.NewGuid():N}",
            KcalPer100g = kcal,
            ProteinGPer100g = protein,
            CarbsGPer100g = carbs,
            FatGPer100g = fat
        });
        resp.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await resp.Content.ReadFromJsonAsync<FoodResponseDto>())!;
    }

    [Fact]
    public async Task GetDailyMealLogs_Unauthenticated_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/meal-logs");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FullCrudAndSummaryFlow_ComputesMacrosAndRemainingAccurately()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var dateStr = today.ToString("yyyy-MM-dd");

        var chicken = await CreateFoodAsync(client, "UcGa", 165m, 31m, 0m, 3.6m);
        var rice = await CreateFoodAsync(client, "ComTrang", 130m, 2.7m, 28m, 0.3m);

        var targetResp = await client.PostAsJsonAsync("/api/daily-targets", new CreateDailyTargetRequestDto
        {
            Date = today,
            TargetKcal = 2000m,
            TargetProteinG = 150m,
            TargetCarbsG = 200m,
            TargetFatG = 60m
        });
        targetResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // 1. POST Breakfast: 200g ức gà -> 330 kcal, 62P, 0C, 7.2F
        var post1 = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            Date = today,
            MealSlot = "Breakfast",
            FoodId = chicken.FoodId,
            ConsumedGrams = 200m,
            Note = "Bữa sáng"
        });
        post1.StatusCode.Should().Be(HttpStatusCode.Created);
        var log1 = (await post1.Content.ReadFromJsonAsync<MealLogItemResponseDto>())!;
        log1.Kcal.Should().Be(330m);
        log1.ProteinG.Should().Be(62m);

        // 2. POST Lunch: 250g cơm -> 325 kcal, 6.75P, 70C, 0.75F
        var post2 = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            Date = today,
            MealSlot = "Lunch",
            FoodId = rice.FoodId,
            ConsumedGrams = 250m
        });
        post2.StatusCode.Should().Be(HttpStatusCode.Created);
        var log2 = (await post2.Content.ReadFromJsonAsync<MealLogItemResponseDto>())!;

        // 3. GET daily logs
        var getLogs = await client.GetAsync($"/api/meal-logs?date={dateStr}");
        getLogs.StatusCode.Should().Be(HttpStatusCode.OK);
        var dailyLogs = (await getLogs.Content.ReadFromJsonAsync<DailyMealLogsResponseDto>())!;
        dailyLogs.Meals.Should().HaveCount(4);
        dailyLogs.Meals.Single(m => m.MealSlot == "Breakfast").Items.Should().ContainSingle(i => i.LogId == log1.LogId);
        dailyLogs.Meals.Single(m => m.MealSlot == "Lunch").Items.Should().ContainSingle(i => i.LogId == log2.LogId);

        // 4. GET summary: 655 kcal, 68.75P, 70C, 7.95F
        var getSummary = await client.GetAsync($"/api/meal-logs/summary?date={dateStr}");
        getSummary.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = (await getSummary.Content.ReadFromJsonAsync<DailyMacroSummaryResponseDto>())!;
        summary.TotalItems.Should().Be(2);
        summary.Consumed.Kcal.Should().Be(655m);
        summary.Consumed.ProteinG.Should().Be(68.75m);
        summary.Consumed.CarbsG.Should().Be(70m);
        summary.Consumed.FatG.Should().Be(7.95m);
        summary.Remaining!.Kcal.Should().Be(1345m);

        // 5. PUT update log1 to 100g -> 165 kcal
        var putResp = await client.PutAsJsonAsync($"/api/meal-logs/{log1.LogId}", new UpdateMealLogRequestDto
        {
            ConsumedGrams = 100m,
            MealSlot = "Breakfast",
            Note = "Giảm khẩu phần"
        });
        putResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await putResp.Content.ReadFromJsonAsync<MealLogItemResponseDto>())!;
        updated.Kcal.Should().Be(165m);
        updated.Note.Should().Be("Giảm khẩu phần");

        // 6. DELETE single item (log1)
        var delItem = await client.DeleteAsync($"/api/meal-logs/{log1.LogId}");
        delItem.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 7. DELETE meal slot (Lunch)
        var delSlot = await client.DeleteAsync($"/api/meal-logs/slot?date={dateStr}&mealSlot=Lunch");
        delSlot.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 8. Verify summary is now 0
        var finalSummary = await client.GetFromJsonAsync<DailyMacroSummaryResponseDto>($"/api/meal-logs/summary?date={dateStr}");
        finalSummary!.TotalItems.Should().Be(0);
        finalSummary.Consumed.Kcal.Should().Be(0m);
    }

    [Fact]
    public async Task CrossUserAccess_UpdateAndDeleteOtherUserLog_Returns404NotFound()
    {
        var userAClient = await CreateAuthenticatedClientAsync();
        var userBClient = await CreateAuthenticatedClientAsync();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var dateStr = today.ToString("yyyy-MM-dd");

        var food = await CreateFoodAsync(userAClient, "TrungGa", 155m, 13m, 1.1m, 11m);

        var createResp = await userAClient.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            Date = today,
            MealSlot = "Breakfast",
            FoodId = food.FoodId,
            ConsumedGrams = 100m
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var userALog = (await createResp.Content.ReadFromJsonAsync<MealLogItemResponseDto>())!;

        // User B không được thấy log của User A
        var userBLogs = await userBClient.GetFromJsonAsync<DailyMealLogsResponseDto>($"/api/meal-logs?date={dateStr}");
        userBLogs!.Meals.SelectMany(m => m.Items).Should().BeEmpty();

        // User B sửa log của User A -> 404 NotFound (ProblemDetails)
        var putByB = await userBClient.PutAsJsonAsync($"/api/meal-logs/{userALog.LogId}", new UpdateMealLogRequestDto
        {
            ConsumedGrams = 500m
        });
        putByB.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var putProblem = await putByB.Content.ReadFromJsonAsync<ProblemDetails>();
        putProblem!.Status.Should().Be(404);

        // User B xóa log của User A -> 404 NotFound (ProblemDetails)
        var deleteByB = await userBClient.DeleteAsync($"/api/meal-logs/{userALog.LogId}");
        deleteByB.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Log của User A vẫn nguyên vẹn
        var userALogs = await userAClient.GetFromJsonAsync<DailyMealLogsResponseDto>($"/api/meal-logs?date={dateStr}");
        var intactItem = userALogs!.Meals.Single(m => m.MealSlot == "Breakfast").Items.Single();
        intactItem.LogId.Should().Be(userALog.LogId);
        intactItem.ConsumedGrams.Should().Be(100m);
    }

    [Fact]
    public async Task CreateMealLog_InvalidInput_Returns400ProblemDetails()
    {
        var client = await CreateAuthenticatedClientAsync();
        var food = await CreateFoodAsync(client, "KhoaiLang", 86m, 1.6m, 20m, 0.1m);

        // Grams > 5000
        var overLimitResp = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            MealSlot = "Lunch",
            FoodId = food.FoodId,
            ConsumedGrams = 6000m
        });
        overLimitResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await overLimitResp.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);

        // Date too far in future
        var futureResp = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            Date = DateOnly.FromDateTime(DateTime.Now).AddDays(5),
            MealSlot = "Lunch",
            FoodId = food.FoodId,
            ConsumedGrams = 100m
        });
        futureResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Invalid meal slot
        var badSlotResp = await client.PostAsJsonAsync("/api/meal-logs", new CreateMealLogRequestDto
        {
            MealSlot = "Supper",
            FoodId = food.FoodId,
            ConsumedGrams = 100m
        });
        badSlotResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
