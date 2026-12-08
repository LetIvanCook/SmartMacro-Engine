using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Models;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// SEC-01: chưa có vai trò admin, nên PUT/DELETE trên danh mục thực phẩm dùng chung
/// (/api/foods/{id}, /api/food-categories/{id}) luôn trả 403 ProblemDetails, không gọi service, không chạm DB.
/// </summary>
public class SharedCatalogWriteProtectionTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string FoodForbiddenDetail = "Dữ liệu thực phẩm dùng chung không được sửa hoặc xóa qua API.";
    private const string CategoryForbiddenDetail = "Danh mục thực phẩm dùng chung không được sửa hoặc xóa qua API.";

    // Mã nguồn giả cho món VTN chèn trong test; tăng dần để không trùng UQ_foods_source_code.
    private static int _nextSourceFoodCode = 900_000;

    private readonly CustomWebApplicationFactory _factory;

    public SharedCatalogWriteProtectionTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Email = $"catalog_{Guid.NewGuid():N}@example.com",
            Password = "Password123!",
            FullName = "Catalog Test User",
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    /// <summary>Thêm thẳng vào DB một danh mục và một món giống bản ghi VTN-FCT 2007 do seeder tạo.</summary>
    private async Task<(short CategoryId, long FoodId)> SeedVtnFoodAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartMacroDbContext>();

        var category = new FoodCategory { CategoryName = $"VTN_Cat_{Guid.NewGuid():N}" };
        db.FoodCategories.Add(category);
        await db.SaveChangesAsync();

        var food = new Food
        {
            FoodName = $"Gạo tẻ máy {Guid.NewGuid():N}",
            CategoryId = category.CategoryId,
            KcalPer100g = 344m,
            ProteinGPer100g = 7.9m,
            CarbsGPer100g = 75.9m,
            FatGPer100g = 1m,
            IsVerified = true,
            Source = "vtn_fct_2007",
            SourceFoodCode = Interlocked.Increment(ref _nextSourceFoodCode),
            SourceRef = "VTN-FCT 2007, tr.1",
            CreatedAt = DateTime.UtcNow
        };
        db.Foods.Add(food);
        await db.SaveChangesAsync();

        return (category.CategoryId, food.FoodId);
    }

    private async Task<Food?> ReadFoodAsync(long foodId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartMacroDbContext>();
        return await db.Foods.AsNoTracking().SingleOrDefaultAsync(f => f.FoodId == foodId);
    }

    private async Task<FoodCategory?> ReadCategoryAsync(short categoryId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartMacroDbContext>();
        return await db.FoodCategories.AsNoTracking().SingleOrDefaultAsync(c => c.CategoryId == categoryId);
    }

    private static async Task AssertForbiddenProblemAsync(HttpResponseMessage response, string expectedDetail)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(403);
        problem.Detail.Should().Be(expectedDetail);
    }

    // ── /api/foods/{id} ─────────────────────────────────────────────

    [Fact]
    public async Task UpdateFood_VtnFood_ReturnsForbidden_AndFoodUnchanged()
    {
        var client = await CreateAuthenticatedClientAsync();
        var (_, foodId) = await SeedVtnFoodAsync();
        var before = await ReadFoodAsync(foodId);

        var response = await client.PutAsJsonAsync($"/api/foods/{foodId}", new UpdateFoodRequestDto
        {
            FoodName = "Bị sửa",
            KcalPer100g = 1m,
            ProteinGPer100g = 1m,
            CarbsGPer100g = 1m,
            FatGPer100g = 1m
        });

        await AssertForbiddenProblemAsync(response, FoodForbiddenDetail);
        var after = await ReadFoodAsync(foodId);
        after.Should().NotBeNull();
        after!.Should().BeEquivalentTo(before!, o => o.Excluding(f => f.Category).Excluding(f => f.CreatedByNavigation));
    }

    [Fact]
    public async Task DeleteFood_VtnFood_ReturnsForbidden_AndFoodStillExists()
    {
        var client = await CreateAuthenticatedClientAsync();
        var (_, foodId) = await SeedVtnFoodAsync();
        var before = await ReadFoodAsync(foodId);

        var response = await client.DeleteAsync($"/api/foods/{foodId}");

        await AssertForbiddenProblemAsync(response, FoodForbiddenDetail);
        var after = await ReadFoodAsync(foodId);
        after.Should().NotBeNull();
        after!.Should().BeEquivalentTo(before!, o => o.Excluding(f => f.Category).Excluding(f => f.CreatedByNavigation));
    }

    [Fact]
    public async Task UpdateAndDeleteFood_WithoutToken_ReturnUnauthorized()
    {
        var (_, foodId) = await SeedVtnFoodAsync();
        var anonymous = _factory.CreateClient();

        var put = await anonymous.PutAsJsonAsync($"/api/foods/{foodId}", new UpdateFoodRequestDto
        {
            FoodName = "Anonymous",
            KcalPer100g = 1m,
            ProteinGPer100g = 1m,
            CarbsGPer100g = 1m,
            FatGPer100g = 1m
        });
        var delete = await anonymous.DeleteAsync($"/api/foods/{foodId}");

        put.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        delete.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadFoodAsync(foodId)).Should().NotBeNull();
    }

    [Fact]
    public async Task GetAndCreateFood_StillAllowed()
    {
        var client = await CreateAuthenticatedClientAsync();
        var (_, foodId) = await SeedVtnFoodAsync();

        var get = await client.GetAsync($"/api/foods/{foodId}");
        var post = await client.PostAsJsonAsync("/api/foods", new CreateFoodRequestDto
        {
            FoodName = $"Food_{Guid.NewGuid():N}",
            KcalPer100g = 100m,
            ProteinGPer100g = 10m,
            CarbsGPer100g = 10m,
            FatGPer100g = 2m
        });

        get.StatusCode.Should().Be(HttpStatusCode.OK);
        post.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ── /api/food-categories/{id} ───────────────────────────────────

    [Fact]
    public async Task UpdateCategory_ReturnsForbidden_AndCategoryUnchanged()
    {
        var client = await CreateAuthenticatedClientAsync();
        var (categoryId, _) = await SeedVtnFoodAsync();
        var before = await ReadCategoryAsync(categoryId);

        var response = await client.PutAsJsonAsync($"/api/food-categories/{categoryId}",
            new UpdateFoodCategoryRequestDto { CategoryName = $"Renamed_{Guid.NewGuid():N}" });

        await AssertForbiddenProblemAsync(response, CategoryForbiddenDetail);
        var after = await ReadCategoryAsync(categoryId);
        after!.CategoryName.Should().Be(before!.CategoryName);
    }

    [Fact]
    public async Task DeleteCategory_ReturnsForbidden_AndCategoryAndFoodStillExist()
    {
        var client = await CreateAuthenticatedClientAsync();
        var (categoryId, foodId) = await SeedVtnFoodAsync();

        var response = await client.DeleteAsync($"/api/food-categories/{categoryId}");

        await AssertForbiddenProblemAsync(response, CategoryForbiddenDetail);
        (await ReadCategoryAsync(categoryId)).Should().NotBeNull();
        (await ReadFoodAsync(foodId))!.CategoryId.Should().Be(categoryId);
    }

    [Fact]
    public async Task UpdateAndDeleteCategory_WithoutToken_ReturnUnauthorized()
    {
        var (categoryId, _) = await SeedVtnFoodAsync();
        var anonymous = _factory.CreateClient();

        var put = await anonymous.PutAsJsonAsync($"/api/food-categories/{categoryId}",
            new UpdateFoodCategoryRequestDto { CategoryName = "Anonymous" });
        var delete = await anonymous.DeleteAsync($"/api/food-categories/{categoryId}");

        put.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        delete.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadCategoryAsync(categoryId)).Should().NotBeNull();
    }
}
