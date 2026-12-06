using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Configuration;
using SmartMacro.Api.Data;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>Số bản ghi sau một lần seed (chỉ là số đếm, không chứa giá trị dữ liệu).</summary>
public sealed record ReferenceSeedResult(
    int CategoriesAdded,
    int FoodsAdded,
    int FoodsUpdated,
    int FoodsUnchanged,
    int FoodsSkipped);

/// <summary>
/// Nạp dữ liệu thực phẩm tham chiếu (danh mục + món) một cách idempotent.
/// <list type="bullet">
/// <item>Danh mục nhận diện theo <c>CategoryName</c>; chưa có thì thêm.</item>
/// <item>Món nhận diện theo khóa tự nhiên <c>(Source, SourceFoodCode)</c>. Chưa có thì thêm; đã có và
/// <c>CreatedBy IS NULL</c> thì cập nhật tên, danh mục, dinh dưỡng, <c>FiberGPer100g = NULL</c> và <c>SourceRef</c>
/// nếu khác; đã có nhưng <c>CreatedBy</c> khác NULL thì bỏ qua và ghi cảnh báo.</item>
/// <item>Không bao giờ xóa bản ghi, không chạm món có <c>Source</c> khác.</item>
/// </list>
/// Toàn bộ thay đổi ghi bằng một lần <c>SaveChanges</c> (một transaction), bọc trong execution strategy
/// để tương thích với <c>EnableRetryOnFailure</c>.
/// </summary>
public class ReferenceDataSeeder
{
    private readonly SmartMacroDbContext _db;
    private readonly ILogger<ReferenceDataSeeder> _logger;

    public ReferenceDataSeeder(SmartMacroDbContext db, ILogger<ReferenceDataSeeder> logger)
    {
        _db = db;
        _logger = logger;
    }

    public Task<ReferenceSeedResult> SeedAsync(ReferenceFoodDataset dataset, CancellationToken cancellationToken = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async ct =>
        {
            // Lần thử lại (retry) phải bắt đầu từ trạng thái sạch.
            _db.ChangeTracker.Clear();
            var result = await SeedCoreAsync(dataset, ct);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
            return result;
        }, cancellationToken);
    }

    private async Task<ReferenceSeedResult> SeedCoreAsync(ReferenceFoodDataset dataset, CancellationToken ct)
    {
        // Bảng danh mục nhỏ: đọc hết. Collation SQL Server mặc định không phân biệt hoa thường.
        var categories = (await _db.FoodCategories.ToListAsync(ct))
            .GroupBy(c => c.CategoryName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var categoriesAdded = 0;
        foreach (var name in dataset.Categories)
        {
            if (!categories.ContainsKey(name))
            {
                var category = new FoodCategory { CategoryName = name };
                _db.FoodCategories.Add(category);
                categories[name] = category;
                categoriesAdded++;
            }
        }

        var existing = (await _db.Foods
                .Where(f => f.Source == dataset.Source && f.SourceFoodCode != null)
                .ToListAsync(ct))
            .ToDictionary(f => f.SourceFoodCode!.Value);

        int added = 0, updated = 0, unchanged = 0, skipped = 0;
        foreach (var item in dataset.Foods)
        {
            if (!categories.TryGetValue(item.Category, out var category))
            {
                throw new InvalidOperationException(
                    $"Món mã {item.Code} thuộc danh mục '{item.Category}' không nằm trong danh sách danh mục của bộ dữ liệu.");
            }

            if (!existing.TryGetValue(item.Code, out var food))
            {
                _db.Foods.Add(new Food
                {
                    FoodName = item.Name,
                    Category = category,
                    KcalPer100g = item.Kcal,
                    ProteinGPer100g = item.ProteinG,
                    CarbsGPer100g = item.CarbsG,
                    FatGPer100g = item.FatG,
                    FiberGPer100g = null,
                    IsVerified = true,
                    Source = dataset.Source,
                    SourceFoodCode = item.Code,
                    SourceRef = item.SourceRef,
                    CreatedBy = null,
                    CreatedAt = DateTime.UtcNow,
                });
                added++;
                continue;
            }

            if (food.CreatedBy is not null)
            {
                _logger.LogWarning(
                    "Bỏ qua món {Source}/{SourceFoodCode} (FoodId {FoodId}) vì có CreatedBy; seeder không sửa món do người dùng tạo.",
                    dataset.Source, item.Code, food.FoodId);
                skipped++;
                continue;
            }

            if (ApplyReferenceValues(food, item, category))
            {
                updated++;
            }
            else
            {
                unchanged++;
            }
        }

        return new ReferenceSeedResult(categoriesAdded, added, updated, unchanged, skipped);
    }

    /// <summary>Ghi giá trị từ bộ dữ liệu vào bản ghi có sẵn; trả về true nếu có trường thay đổi.</summary>
    private static bool ApplyReferenceValues(Food food, ReferenceFoodItem item, FoodCategory category)
    {
        var changed = false;

        if (food.FoodName != item.Name) { food.FoodName = item.Name; changed = true; }
        // Danh mục mới thêm trong lần seed này có CategoryId = 0 nên luôn khác.
        if (food.CategoryId != category.CategoryId) { food.Category = category; changed = true; }
        if (food.KcalPer100g != item.Kcal) { food.KcalPer100g = item.Kcal; changed = true; }
        if (food.ProteinGPer100g != item.ProteinG) { food.ProteinGPer100g = item.ProteinG; changed = true; }
        if (food.CarbsGPer100g != item.CarbsG) { food.CarbsGPer100g = item.CarbsG; changed = true; }
        if (food.FatGPer100g != item.FatG) { food.FatGPer100g = item.FatG; changed = true; }
        if (food.FiberGPer100g is not null) { food.FiberGPer100g = null; changed = true; }
        if (food.SourceRef != item.SourceRef) { food.SourceRef = item.SourceRef; changed = true; }

        return changed;
    }
}

/// <summary>
/// Gọi seeder lúc khởi động theo cờ <see cref="StartupSettings.SeedReferenceDataKey"/>.
/// Cờ tắt thì không tạo scope, không tạo DbContext, nên không mở kết nối DB.
/// </summary>
public static class ReferenceDataStartup
{
    public static async Task SeedIfEnabledAsync(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        if (!StartupSettings.ResolveSeedReferenceData(configuration, environment))
        {
            return;
        }

        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ReferenceDataSeeder>>();
        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
            var result = await seeder.SeedAsync(VtnFct2007Data.Load(), cancellationToken);
            logger.LogInformation(
                "Seed dữ liệu tham chiếu {Source}: danh mục thêm {CategoriesAdded}; món thêm {FoodsAdded}, cập nhật {FoodsUpdated}, không đổi {FoodsUnchanged}, bỏ qua {FoodsSkipped}.",
                VtnFct2007Data.Source, result.CategoriesAdded, result.FoodsAdded, result.FoodsUpdated,
                result.FoodsUnchanged, result.FoodsSkipped);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Seed dữ liệu tham chiếu {Source} thất bại.", VtnFct2007Data.Source);

            // Ngoài Development không chạy tiếp với dữ liệu tham chiếu thiếu.
            if (!environment.IsDevelopment())
            {
                throw;
            }
        }
    }
}
