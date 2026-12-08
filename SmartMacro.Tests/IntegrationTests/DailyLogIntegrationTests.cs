using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SmartMacro.Api.DTOs;
using SmartMacro.Tests.Helpers;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// Integration test cho /api/water-logs và /api/daily-checkins (F2) trên SQLite in-memory.
/// Mỗi test tự đăng ký người dùng riêng; "hôm nay" lấy từ TestClock (giờ Việt Nam) giống service.
/// </summary>
public class DailyLogIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DailyLogIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var request = new RegisterRequestDto
        {
            Email = $"dailylog{Guid.NewGuid()}@example.com",
            Password = "Password123!",
            FullName = "Daily Log Test User",
            DateOfBirth = new DateOnly(1995, 1, 1),
            BiologicalSex = "female",
            ActivityLevel = "light",
            GoalType = "maintenance"
        };

        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Theory]
    [InlineData("GET", "/api/water-logs")]
    [InlineData("POST", "/api/water-logs")]
    [InlineData("DELETE", "/api/water-logs/1")]
    [InlineData("GET", "/api/daily-checkins")]
    [InlineData("PUT", "/api/daily-checkins/2026-01-01")]
    public async Task Endpoints_WithoutToken_Return401(string method, string url)
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "POST")
            request.Content = JsonContent.Create(new CreateWaterLogRequestDto { AmountMl = 250 });
        if (method == "PUT")
            request.Content = JsonContent.Create(new DailyCheckinUpsertRequestDto { Steps = 8000, SleepMinutes = 420 });

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── Nước ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Water_AddTwice_ThenGet_ReturnsItemsAndTotal_ThenDelete_Removes()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;

        var first = await client.PostAsJsonAsync("/api/water-logs", new CreateWaterLogRequestDto { AmountMl = 250 });
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstItem = await first.Content.ReadFromJsonAsync<WaterLogItemResponseDto>();
        firstItem!.LogDate.Should().Be(today);

        var second = await client.PostAsJsonAsync("/api/water-logs", new CreateWaterLogRequestDto { AmountMl = 500 });
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var daily = await client.GetFromJsonAsync<DailyWaterLogsResponseDto>("/api/water-logs");
        daily!.Date.Should().Be(today);
        daily.TotalMl.Should().Be(750);
        daily.Items.Select(i => i.AmountMl).Should().Equal(250, 500);

        var delete = await client.DeleteAsync($"/api/water-logs/{firstItem.WaterLogId}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await client.GetFromJsonAsync<DailyWaterLogsResponseDto>($"/api/water-logs?date={today:yyyy-MM-dd}");
        after!.TotalMl.Should().Be(500);
        after.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Water_DeleteOtherUsersItem_Returns404_AndItemStays()
    {
        var owner = await CreateAuthenticatedClientAsync();
        var other = await CreateAuthenticatedClientAsync();

        var created = await owner.PostAsJsonAsync("/api/water-logs", new CreateWaterLogRequestDto { AmountMl = 300 });
        var item = await created.Content.ReadFromJsonAsync<WaterLogItemResponseDto>();

        var response = await other.DeleteAsync($"/api/water-logs/{item!.WaterLogId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(404);

        var ownerDaily = await owner.GetFromJsonAsync<DailyWaterLogsResponseDto>("/api/water-logs");
        ownerDaily!.TotalMl.Should().Be(300);

        var otherDaily = await other.GetFromJsonAsync<DailyWaterLogsResponseDto>("/api/water-logs");
        otherDaily!.TotalMl.Should().Be(0);
        otherDaily.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5001)]
    public async Task Water_AmountOutOfRange_Returns400ProblemDetails(int amountMl)
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/water-logs", new CreateWaterLogRequestDto { AmountMl = amountMl });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);
        problem.Detail.Should().Contain("5000 ml");
    }

    [Fact]
    public async Task Water_FutureDate_Returns400_ForPostAndGet()
    {
        var client = await CreateAuthenticatedClientAsync();
        var tomorrow = TestClock.Today.AddDays(1);

        var post = await client.PostAsJsonAsync("/api/water-logs", new CreateWaterLogRequestDto { AmountMl = 250, LogDate = tomorrow });
        post.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var get = await client.GetAsync($"/api/water-logs?date={tomorrow:yyyy-MM-dd}");
        get.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await get.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Contain("tương lai");
    }

    // ── Bước chân và giờ ngủ ─────────────────────────────────────────

    [Fact]
    public async Task Checkin_GetBeforeSave_ReturnsNulls_ThenPut_ThenGet_ReturnsValues()
    {
        var client = await CreateAuthenticatedClientAsync();
        var today = TestClock.Today;

        var empty = await client.GetFromJsonAsync<DailyCheckinResponseDto>("/api/daily-checkins");
        empty!.Date.Should().Be(today);
        empty.Steps.Should().BeNull();
        empty.SleepMinutes.Should().BeNull();

        var put = await client.PutAsJsonAsync($"/api/daily-checkins/{today:yyyy-MM-dd}",
            new DailyCheckinUpsertRequestDto { Steps = 8000, SleepMinutes = 450 });
        put.StatusCode.Should().Be(HttpStatusCode.OK);

        var read = await client.GetFromJsonAsync<DailyCheckinResponseDto>($"/api/daily-checkins?date={today:yyyy-MM-dd}");
        read!.Steps.Should().Be(8000);
        read.SleepMinutes.Should().Be(450);
    }

    [Fact]
    public async Task Checkin_PutBothNull_ClearsDay_Returns200()
    {
        var client = await CreateAuthenticatedClientAsync();
        var url = $"/api/daily-checkins/{TestClock.Today:yyyy-MM-dd}";
        await client.PutAsJsonAsync(url, new DailyCheckinUpsertRequestDto { Steps = 8000, SleepMinutes = 450 });

        var put = await client.PutAsJsonAsync(url, new DailyCheckinUpsertRequestDto { Steps = null, SleepMinutes = null });

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await put.Content.ReadFromJsonAsync<DailyCheckinResponseDto>();
        body!.Steps.Should().BeNull();
        body.SleepMinutes.Should().BeNull();

        var read = await client.GetFromJsonAsync<DailyCheckinResponseDto>("/api/daily-checkins");
        read!.Steps.Should().BeNull();
        read.SleepMinutes.Should().BeNull();
    }

    [Fact]
    public async Task Checkin_IsPerUser_OtherUserSeesNothing()
    {
        var owner = await CreateAuthenticatedClientAsync();
        var other = await CreateAuthenticatedClientAsync();
        await owner.PutAsJsonAsync($"/api/daily-checkins/{TestClock.Today:yyyy-MM-dd}",
            new DailyCheckinUpsertRequestDto { Steps = 8000, SleepMinutes = 450 });

        var read = await other.GetFromJsonAsync<DailyCheckinResponseDto>("/api/daily-checkins");

        read!.Steps.Should().BeNull();
        read.SleepMinutes.Should().BeNull();
    }

    [Theory]
    [InlineData(100001, 420, "bước chân")]
    [InlineData(-1, 420, "bước chân")]
    [InlineData(8000, 1441, "ngủ")]
    [InlineData(8000, -1, "ngủ")]
    public async Task Checkin_ValueOutOfRange_Returns400ProblemDetails(int steps, int sleepMinutes, string expected)
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"/api/daily-checkins/{TestClock.Today:yyyy-MM-dd}",
            new DailyCheckinUpsertRequestDto { Steps = steps, SleepMinutes = sleepMinutes });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(400);
        problem.Detail.Should().Contain(expected);
    }

    [Fact]
    public async Task Checkin_FutureDate_Returns400_ForPutAndGet()
    {
        var client = await CreateAuthenticatedClientAsync();
        var tomorrow = TestClock.Today.AddDays(1);

        var put = await client.PutAsJsonAsync($"/api/daily-checkins/{tomorrow:yyyy-MM-dd}",
            new DailyCheckinUpsertRequestDto { Steps = 8000, SleepMinutes = 420 });
        put.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var get = await client.GetAsync($"/api/daily-checkins?date={tomorrow:yyyy-MM-dd}");
        get.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
