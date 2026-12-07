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
    int FoodsSkipped)
{
    /// <summary>Dòng cũ chưa có mã được nhận lại: chỉ gán <c>SourceFoodCode</c> và <c>SourceRef</c>, không chèn dòng mới.</summary>
    public int FoodsReclaimed { get; init; }

    /// <summary>Mục có <c>DuplicateOf</c> không được chèn vì DB chưa có dòng của nó (chỉ chèn mục chuẩn).</summary>
    public int FoodsDuplicatesNotInserted { get; init; }

    /// <summary>Mục không chèn, không nhận lại vì DB còn dòng cũ cùng tên mà không ghép được một-một.</summary>
    public int FoodsAmbiguous { get; init; }

    /// <summary>
    /// Dòng có mã (có sẵn hoặc vừa nhận lại) mà dinh dưỡng khác bộ dữ liệu, với chính sách không ghi đè:
    /// giữ giá trị trong DB và ghi cảnh báo. Đây là số đếm phụ, đã nằm trong số không đổi/cập nhật/nhận lại.
    /// </summary>
    public int FoodsDiffering { get; init; }
}

/// <summary>Quy tắc seed của một bộ dữ liệu tham chiếu.</summary>
/// <param name="UpdateExistingValues">
/// true: dòng đã có mã được cập nhật tên, danh mục, dinh dưỡng, xơ và <c>SourceRef</c> theo bộ dữ liệu.
/// false: chỉ cập nhật <c>SourceRef</c>; dinh dưỡng khác thì giữ giá trị DB và cảnh báo.
/// </param>
/// <param name="ReclaimUncodedRows">
/// true: trước khi chèn, nhận lại các dòng cũ cùng <c>Source</c> chưa có mã và <c>CreatedBy IS NULL</c>.
/// </param>
public sealed record ReferenceSeedPolicy(bool UpdateExistingValues, bool ReclaimUncodedRows)
{
    /// <summary>VTN-FCT 2007: file dữ liệu là chuẩn, cập nhật tại chỗ, không nhận lại (hành vi S2-01).</summary>
    public static ReferenceSeedPolicy UpdateInPlace { get; } = new(UpdateExistingValues: true, ReclaimUncodedRows: false);

    /// <summary>USDA: không ghi đè dinh dưỡng của dòng đã có, nhận lại dòng cũ chưa có mã.</summary>
    public static ReferenceSeedPolicy InsertAndReclaim { get; } = new(UpdateExistingValues: false, ReclaimUncodedRows: true);
}

/// <summary>
/// Nạp dữ liệu thực phẩm tham chiếu (danh mục + món) một cách idempotent.
/// <list type="bullet">
/// <item>Danh mục nhận diện theo <c>CategoryName</c> (không phân biệt hoa thường); chưa có thì thêm.</item>
/// <item>Món nhận diện theo khóa tự nhiên <c>(Source, SourceFoodCode)</c>. Đã có nhưng <c>CreatedBy</c> khác NULL thì bỏ qua
/// và ghi cảnh báo; đã có thì xử lý theo <see cref="ReferenceSeedPolicy.UpdateExistingValues"/>.</item>
/// <item>Chưa có mã: nếu chính sách cho phép thì nhận lại dòng cũ (xem <see cref="ReclaimAsync"/>); còn lại thì chèn,
/// trừ mục có <c>DuplicateOf</c>.</item>
/// <item>Không bao giờ xóa bản ghi, không chạm món có <c>Source</c> khác hay món do người dùng tạo.</item>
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

    /// <summary>Seed với chính sách <see cref="ReferenceSeedPolicy.UpdateInPlace"/> (hành vi của VTN-FCT 2007).</summary>
    public Task<ReferenceSeedResult> SeedAsync(ReferenceFoodDataset dataset, CancellationToken cancellationToken = default)
        => SeedAsync(dataset, ReferenceSeedPolicy.UpdateInPlace, cancellationToken);

    public Task<ReferenceSeedResult> SeedAsync(
        ReferenceFoodDataset dataset,
        ReferenceSeedPolicy policy,
        CancellationToken cancellationToken = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async ct =>
        {
            // Lần thử lại (retry) phải bắt đầu từ trạng thái sạch.
            _db.ChangeTracker.Clear();
            var result = await SeedCoreAsync(dataset, policy, ct);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
            return result;
        }, cancellationToken);
    }

    private sealed class Counts
    {
        public int CategoriesAdded, Added, Updated, Unchanged, Skipped, Reclaimed, DuplicatesNotInserted, Ambiguous, Differing;
    }

    private async Task<ReferenceSeedResult> SeedCoreAsync(ReferenceFoodDataset dataset, ReferenceSeedPolicy policy, CancellationToken ct)
    {
        var counts = new Counts();

        // Bảng danh mục nhỏ: đọc hết. Collation SQL Server mặc định không phân biệt hoa thường.
        var categories = (await _db.FoodCategories.ToListAsync(ct))
            .GroupBy(c => c.CategoryName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var name in dataset.Categories)
        {
            if (!categories.ContainsKey(name))
            {
                var category = new FoodCategory { CategoryName = name };
                _db.FoodCategories.Add(category);
                categories[name] = category;
                counts.CategoriesAdded++;
            }
        }

        var existing = (await _db.Foods
                .Where(f => f.Source == dataset.Source && f.SourceFoodCode != null)
                .ToListAsync(ct))
            .ToDictionary(f => f.SourceFoodCode!.Value);

        var pending = new List<ReferenceFoodItem>();
        foreach (var item in dataset.Foods)
        {
            if (!categories.TryGetValue(item.Category, out var category))
            {
                throw new InvalidOperationException(
                    $"Món mã {item.Code} thuộc danh mục '{item.Category}' không nằm trong danh sách danh mục của bộ dữ liệu.");
            }

            if (!existing.TryGetValue(item.Code, out var food))
            {
                pending.Add(item);
                continue;
            }

            if (food.CreatedBy is not null)
            {
                _logger.LogWarning(
                    "Bỏ qua món {Source}/{SourceFoodCode} (FoodId {FoodId}) vì có CreatedBy; seeder không sửa món do người dùng tạo.",
                    dataset.Source, item.Code, food.FoodId);
                counts.Skipped++;
                continue;
            }

            var changed = policy.UpdateExistingValues
                ? ApplyReferenceValues(food, item, category)
                : ApplySourceRefOnly(food, item, dataset.Source, counts);
            if (changed) counts.Updated++; else counts.Unchanged++;
        }

        var toInsert = policy.ReclaimUncodedRows
            ? await ReclaimAsync(dataset.Source, pending, counts, ct)
            : pending;

        foreach (var item in toInsert)
        {
            if (item.DuplicateOf is not null)
            {
                counts.DuplicatesNotInserted++;
                continue;
            }

            _db.Foods.Add(new Food
            {
                FoodName = item.Name,
                Category = categories[item.Category],
                KcalPer100g = item.Kcal,
                ProteinGPer100g = item.ProteinG,
                CarbsGPer100g = item.CarbsG,
                FatGPer100g = item.FatG,
                FiberGPer100g = item.FiberG,
                IsVerified = true,
                Source = dataset.Source,
                SourceFoodCode = item.Code,
                SourceRef = item.SourceRef,
                CreatedBy = null,
                CreatedAt = DateTime.UtcNow,
            });
            counts.Added++;
        }

        return new ReferenceSeedResult(counts.CategoriesAdded, counts.Added, counts.Updated, counts.Unchanged, counts.Skipped)
        {
            FoodsReclaimed = counts.Reclaimed,
            FoodsDuplicatesNotInserted = counts.DuplicatesNotInserted,
            FoodsAmbiguous = counts.Ambiguous,
            FoodsDiffering = counts.Differing,
        };
    }

    /// <summary>
    /// Nhận lại các dòng cũ cùng <c>Source</c>, chưa có mã và <c>CreatedBy IS NULL</c>, cho các mục chưa có dòng mang mã.
    /// Nhận lại chỉ gán <c>SourceFoodCode</c> và <c>SourceRef</c>: không chèn, không đổi FoodId, tên, danh mục hay dinh dưỡng.
    /// <list type="number">
    /// <item>Ghép chính xác theo (tên chuẩn hóa, kcal, protein, carbs, fat, xơ). Trong một nhóm giống hệt nhau, ghép theo thứ tự:
    /// mã tăng dần với FoodId tăng dần.</item>
    /// <item>Phần còn lại của một tên có đúng 1 mục và 1 dòng: nhận lại, giữ giá trị trong DB, đếm "lệch" và cảnh báo.</item>
    /// <item>Tên vẫn còn dòng cũ mà không ghép được: không chèn, không nhận lại, đếm "mơ hồ" và cảnh báo.</item>
    /// </list>
    /// Trả về các mục cần chèn (tên không còn dòng cũ nào), theo thứ tự mã.
    /// </summary>
    private async Task<List<ReferenceFoodItem>> ReclaimAsync(
        string source, List<ReferenceFoodItem> pending, Counts counts, CancellationToken ct)
    {
        var candidates = await _db.Foods
            .Where(f => f.Source == source && f.SourceFoodCode == null && f.CreatedBy == null)
            .OrderBy(f => f.FoodId)
            .ToListAsync(ct);
        if (candidates.Count == 0 || pending.Count == 0)
        {
            return pending;
        }

        // Bước 1: ghép chính xác. Hàng đợi giữ thứ tự FoodId tăng dần.
        var exact = candidates
            .GroupBy(f => MatchKey.Of(f))
            .ToDictionary(g => g.Key, g => new Queue<Food>(g));
        var unmatched = new List<ReferenceFoodItem>();
        foreach (var item in pending.OrderBy(i => i.Code))
        {
            if (exact.TryGetValue(MatchKey.Of(item), out var queue) && queue.Count > 0)
            {
                Reclaim(queue.Dequeue(), item, source, counts);
            }
            else
            {
                unmatched.Add(item);
            }
        }

        // Bước 2 và 3: theo tên chuẩn hóa.
        var leftoverByName = exact.Values
            .SelectMany(q => q)
            .GroupBy(f => NormalizeName(f.FoodName))
            .ToDictionary(g => g.Key, g => g.ToList());
        var toInsert = new List<ReferenceFoodItem>();
        foreach (var group in unmatched.GroupBy(i => NormalizeName(i.Name)))
        {
            var items = group.ToList();
            if (!leftoverByName.TryGetValue(group.Key, out var rows))
            {
                toInsert.AddRange(items);
            }
            else if (items.Count == 1 && rows.Count == 1)
            {
                Reclaim(rows[0], items[0], source, counts);
            }
            else
            {
                counts.Ambiguous += items.Count;
                _logger.LogWarning(
                    "Không nhận lại, không chèn các mã {SourceFoodCodes} của {Source}: còn {RowCount} dòng cũ cùng tên nhưng không ghép được một-một.",
                    string.Join(", ", items.Select(i => i.Code)), source, rows.Count);
            }
        }

        return toInsert.OrderBy(i => i.Code).ToList();
    }

    private void Reclaim(Food food, ReferenceFoodItem item, string source, Counts counts)
    {
        food.SourceFoodCode = item.Code;
        food.SourceRef = item.SourceRef;
        counts.Reclaimed++;

        if (NutritionDiffers(food, item))
        {
            counts.Differing++;
            _logger.LogWarning(
                "Nhận lại món {Source}/{SourceFoodCode} (FoodId {FoodId}) nhưng dinh dưỡng trong DB khác bộ dữ liệu; giữ giá trị trong DB.",
                source, item.Code, food.FoodId);
        }
    }

    /// <summary>Chính sách không ghi đè: chỉ cập nhật <c>SourceRef</c>; dinh dưỡng khác thì cảnh báo.</summary>
    private bool ApplySourceRefOnly(Food food, ReferenceFoodItem item, string source, Counts counts)
    {
        if (NutritionDiffers(food, item))
        {
            counts.Differing++;
            _logger.LogWarning(
                "Món {Source}/{SourceFoodCode} (FoodId {FoodId}) có dinh dưỡng khác bộ dữ liệu; giữ giá trị trong DB.",
                source, item.Code, food.FoodId);
        }

        if (food.SourceRef == item.SourceRef)
        {
            return false;
        }

        food.SourceRef = item.SourceRef;
        return true;
    }

    private static bool NutritionDiffers(Food food, ReferenceFoodItem item)
        => food.KcalPer100g != item.Kcal
           || food.ProteinGPer100g != item.ProteinG
           || food.CarbsGPer100g != item.CarbsG
           || food.FatGPer100g != item.FatG
           || food.FiberGPer100g != item.FiberG;

    /// <summary>Gộp mọi khoảng trắng (kể cả NBSP) thành một dấu cách, bỏ đầu/cuối, không phân biệt hoa thường.</summary>
    internal static string NormalizeName(string name)
        => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private readonly record struct MatchKey(string Name, decimal Kcal, decimal Protein, decimal Carbs, decimal Fat, decimal? Fiber)
    {
        public static MatchKey Of(Food f)
            => new(NormalizeName(f.FoodName), f.KcalPer100g, f.ProteinGPer100g, f.CarbsGPer100g, f.FatGPer100g, f.FiberGPer100g);

        public static MatchKey Of(ReferenceFoodItem i)
            => new(NormalizeName(i.Name), i.Kcal, i.ProteinG, i.CarbsG, i.FatG, i.FiberG);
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
        // VTN không có xơ trong bộ dữ liệu (FiberG = NULL), nên giữ đúng hành vi S2-01: đặt về NULL.
        if (food.FiberGPer100g != item.FiberG) { food.FiberGPer100g = item.FiberG; changed = true; }
        if (food.SourceRef != item.SourceRef) { food.SourceRef = item.SourceRef; changed = true; }

        return changed;
    }
}

/// <summary>
/// Gọi seeder lúc khởi động theo cờ <see cref="StartupSettings.SeedReferenceDataKey"/>, lần lượt cho từng bộ dữ liệu.
/// Cờ tắt thì không tạo scope, không tạo DbContext, nên không mở kết nối DB.
/// </summary>
public static class ReferenceDataStartup
{
    /// <summary>Các bộ dữ liệu tham chiếu theo thứ tự seed, mỗi bộ một chính sách và một transaction.</summary>
    public static IReadOnlyList<(string Source, Func<ReferenceFoodDataset> Load, ReferenceSeedPolicy Policy)> Datasets { get; } =
    [
        (VtnFct2007Data.Source, VtnFct2007Data.Load, ReferenceSeedPolicy.UpdateInPlace),
        (UsdaFoodsData.Source, UsdaFoodsData.Load, ReferenceSeedPolicy.InsertAndReclaim),
    ];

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
        foreach (var (source, load, policy) in Datasets)
        {
            try
            {
                var seeder = scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>();
                var r = await seeder.SeedAsync(load(), policy, cancellationToken);
                logger.LogInformation(
                    "Seed dữ liệu tham chiếu {Source}: danh mục thêm {CategoriesAdded}; món thêm {FoodsAdded}, nhận lại {FoodsReclaimed}, cập nhật {FoodsUpdated}, không đổi {FoodsUnchanged}, bỏ qua {FoodsSkipped}, trùng không chèn {FoodsDuplicatesNotInserted}, mơ hồ {FoodsAmbiguous}; lệch giá trị {FoodsDiffering}.",
                    source, r.CategoriesAdded, r.FoodsAdded, r.FoodsReclaimed, r.FoodsUpdated, r.FoodsUnchanged,
                    r.FoodsSkipped, r.FoodsDuplicatesNotInserted, r.FoodsAmbiguous, r.FoodsDiffering);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Seed dữ liệu tham chiếu {Source} thất bại.", source);

                // Ngoài Development không chạy tiếp với dữ liệu tham chiếu thiếu.
                if (!environment.IsDevelopment())
                {
                    throw;
                }
            }
        }
    }
}
