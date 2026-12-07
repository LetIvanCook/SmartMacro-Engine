using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SmartMacro.Api.Configuration;
using SmartMacro.Api.Data;
using SmartMacro.Api.Models;
using SmartMacro.Api.Services;

namespace SmartMacro.Tests;

/// <summary>
/// Test seeder với bộ dữ liệu USDA và chính sách <see cref="ReferenceSeedPolicy.InsertAndReclaim"/> (S2-02),
/// trên SQLite in-memory tạo bằng EnsureCreated. Mỗi lần seed dùng một DbContext mới để mô phỏng các lần khởi động riêng.
/// <list type="bullet">
/// <item>DB mới: chỉ chèn 328 mục chuẩn, bỏ 49 mục có DuplicateOf.</item>
/// <item>DB cũ có 377 dòng USDA chưa có mã: nhận lại đủ 377, không chèn, không đổi FoodId hay giá trị.</item>
/// <item>DB của app có 35 món sẵn (34 system_verified + 1 user_submitted): giữ nguyên, chèn 114 VTN + 328 USDA.</item>
/// </list>
/// </summary>
public sealed class UsdaReferenceSeederTests : IDisposable
{
    private const string Usda = "usda";
    private const string Vtn = "vtn_fct_2007";
    private const int CanonicalCount = 328;
    private const int DuplicateCount = 49;

    // Hai tên trong DB cũ có NBSP; file seed đã đổi thành khoảng trắng thường.
    private static readonly Dictionary<int, string> LegacyNbspNames = new()
    {
        [324] = "Corn, sweet, yellow and white kernels,  fresh, raw",
        [349] = "Beef, tenderloin steak, raw",
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ReferenceFoodDataset _usda = UsdaFoodsData.Load();

    public UsdaReferenceSeederTests()
    {
        _connection.Open();
        using var db = NewDb();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private SmartMacroDbContext NewDb()
        => new(new DbContextOptionsBuilder<SmartMacroDbContext>().UseSqlite(_connection).Options);

    private async Task<ReferenceSeedResult> SeedUsdaAsync(ReferenceFoodDataset? dataset = null, ILogger<ReferenceDataSeeder>? logger = null)
    {
        await using var db = NewDb();
        var seeder = new ReferenceDataSeeder(db, logger ?? NullLogger<ReferenceDataSeeder>.Instance);
        return await seeder.SeedAsync(dataset ?? _usda, ReferenceSeedPolicy.InsertAndReclaim);
    }

    private static User NewUser(long id) => new()
    {
        UserId = id,
        Email = $"usda{id}@test.com",
        PasswordHash = new string('x', 60),
        FullName = $"User {id}",
        DateOfBirth = new DateOnly(1998, 3, 10),
        ActivityLevel = "moderate",
        BiologicalSex = "male",
        GoalType = "maintain",
        Status = "active",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
    };

    /// <summary>Dòng USDA kiểu DB cũ: chưa có mã, chưa có SourceRef, tên gốc (có NBSP ở 2 dòng).</summary>
    private static Food LegacyRow(ReferenceFoodItem item, FoodCategory category) => new()
    {
        FoodName = LegacyNbspNames.GetValueOrDefault(item.Code, item.Name),
        Category = category,
        KcalPer100g = item.Kcal,
        ProteinGPer100g = item.ProteinG,
        CarbsGPer100g = item.CarbsG,
        FatGPer100g = item.FatG,
        FiberGPer100g = item.FiberG,
        IsVerified = true,
        Source = Usda,
        CreatedAt = DateTime.UtcNow,
    };

    /// <summary>Dựng DB cũ: 19 danh mục USDA và 377 dòng USDA chưa có mã, chèn theo thứ tự cho trước.</summary>
    private async Task SeedLegacyUsdaRowsAsync(IEnumerable<ReferenceFoodItem> order)
    {
        await using var db = NewDb();
        var categories = _usda.Categories.ToDictionary(c => c, c => new FoodCategory { CategoryName = c });
        db.FoodCategories.AddRange(categories.Values);
        await db.SaveChangesAsync();

        // Lưu từng dòng để FoodId tăng theo đúng thứ tự chèn.
        foreach (var item in order)
        {
            db.Foods.Add(LegacyRow(item, categories[item.Category]));
            await db.SaveChangesAsync();
        }
    }

    private async Task<List<string>> SnapshotAsync(Func<Food, bool> filter, bool includeSourceColumns = true)
    {
        await using var db = NewDb();
        var foods = (await db.Foods.OrderBy(f => f.FoodId).ToListAsync()).Where(filter);
        return foods.Select(f => string.Join('|', f.FoodId, f.FoodName, f.CategoryId, f.KcalPer100g, f.ProteinGPer100g,
            f.CarbsGPer100g, f.FatGPer100g, f.FiberGPer100g, f.IsVerified, f.Source, f.CreatedBy,
            includeSourceColumns ? $"{f.SourceFoodCode}|{f.SourceRef}" : "")).ToList();
    }

    private static ReferenceFoodDataset WithFood(ReferenceFoodDataset dataset, int code, Func<ReferenceFoodItem, ReferenceFoodItem> change)
        => dataset with { Foods = dataset.Foods.Select(f => f.Code == code ? change(f) : f).ToList() };

    // ── DB mới ────────────────────────────────────────────────────────

    [Fact]
    public async Task Seed_OnEmptyDatabase_InsertsOnlyCanonicalItems_WithUsdaCategories()
    {
        var result = await SeedUsdaAsync();

        result.Should().Be(new ReferenceSeedResult(CategoriesAdded: 19, FoodsAdded: CanonicalCount, FoodsUpdated: 0, FoodsUnchanged: 0, FoodsSkipped: 0)
        {
            FoodsDuplicatesNotInserted = DuplicateCount,
        });

        await using var db = NewDb();
        var foods = await db.Foods.Include(f => f.Category).Where(f => f.Source == Usda).ToListAsync();
        foods.Should().HaveCount(CanonicalCount);
        foods.Select(f => f.SourceFoodCode!.Value).Should().BeEquivalentTo(
            _usda.Foods.Where(f => f.DuplicateOf is null).Select(f => f.Code));
        foods.Select(f => ReferenceDataSeederNameKey(f.FoodName)).Should().OnlyHaveUniqueItems("DB mới không có tên USDA trùng");

        var hummus = foods.Single(f => f.SourceFoodCode == 1);
        hummus.FoodName.Should().Be("Hummus, commercial");
        hummus.Category!.CategoryName.Should().Be("Legumes and Legume Products");
        hummus.FiberGPer100g.Should().Be(5.4m, "USDA có xơ thì lưu xơ");
        hummus.SourceRef.Should().Be("USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro 1");
        hummus.IsVerified.Should().BeTrue();
        hummus.CreatedBy.Should().BeNull();

        // Nhóm trùng có giá trị khác nhẹ: chỉ mục chuẩn (mã nhỏ nhất) được chèn.
        foods.Should().ContainSingle(f => f.FoodName == "Broccoli, raw").Which.KcalPer100g.Should().Be(32m);
        foods.Should().NotContain(f => f.SourceFoodCode == 104);
    }

    [Fact]
    public async Task Seed_RunTwice_KeepsRowCounts_AndReportsEverythingUnchanged()
    {
        await SeedUsdaAsync();
        var before = await SnapshotAsync(_ => true);

        var second = await SeedUsdaAsync();

        second.Should().Be(new ReferenceSeedResult(0, 0, 0, CanonicalCount, 0) { FoodsDuplicatesNotInserted = DuplicateCount });
        (await SnapshotAsync(_ => true)).Should().Equal(before);
        await using var db = NewDb();
        (await db.FoodCategories.CountAsync()).Should().Be(19);
    }

    // ── DB cũ có sẵn 377 dòng USDA chưa có mã ─────────────────────────

    [Fact]
    public async Task Seed_OnLegacyDatabase_Reclaims377Rows_WithoutInsertingDeletingOrChangingValues()
    {
        await SeedLegacyUsdaRowsAsync(_usda.Foods.OrderBy(f => f.Code));
        long broccoliId, duplicateBroccoliId;
        await using (var db = NewDb())
        {
            // Nhật ký và tồn kho tham chiếu một mục chuẩn và một mục trùng.
            db.Users.Add(NewUser(31));
            broccoliId = (await db.Foods.SingleAsync(f => f.FoodId == 5)).FoodId;
            duplicateBroccoliId = (await db.Foods.SingleAsync(f => f.FoodId == 104)).FoodId;
            var inventory = new UserFoodInventory { UserId = 31, FoodId = duplicateBroccoliId, QuantityGrams = 200, UpdatedAt = DateTime.UtcNow };
            db.UserFoodInventories.Add(inventory);
            db.MealLogs.Add(new MealLog
            {
                UserId = 31, FoodId = broccoliId, LogDate = new DateOnly(2026, 12, 8), MealSlot = "lunch",
                ConsumedGrams = 150, KcalSnapshot = 48, ProteinGSnapshot = 3.86m, CarbsGSnapshot = 9.44m, FatGSnapshot = 0.51m,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var before = await SnapshotAsync(f => f.Source == Usda, includeSourceColumns: false);

        var result = await SeedUsdaAsync();

        result.Should().Be(new ReferenceSeedResult(0, 0, 0, 0, 0) { FoodsReclaimed = 377 });
        (await SnapshotAsync(f => f.Source == Usda, includeSourceColumns: false)).Should().Equal(before,
            "nhận lại không chèn, không xóa, không đổi FoodId, tên, danh mục hay dinh dưỡng");

        await using (var check = NewDb())
        {
            var usda = await check.Foods.Where(f => f.Source == Usda).ToListAsync();
            usda.Should().HaveCount(377);
            usda.Should().OnlyContain(f => f.SourceFoodCode == f.FoodId, "DB cũ chèn theo thứ tự mã nên ghép ra FoodId = mã");
            usda.Should().OnlyContain(f => f.SourceRef == $"USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro {f.SourceFoodCode}");
            usda.Single(f => f.SourceFoodCode == 349).FoodName.Should().Be(LegacyNbspNames[349], "không ghi đè tên khi nhận lại");
            (await check.MealLogs.SingleAsync()).FoodId.Should().Be(broccoliId);
            (await check.UserFoodInventories.SingleAsync()).FoodId.Should().Be(duplicateBroccoliId);
        }

        var second = await SeedUsdaAsync();
        second.Should().Be(new ReferenceSeedResult(0, 0, 0, 377, 0));
    }

    [Fact]
    public async Task Seed_OnLegacyDatabase_InReverseOrder_PairsByValues_ThenByAscendingFoodId()
    {
        await SeedLegacyUsdaRowsAsync(_usda.Foods.OrderByDescending(f => f.Code));

        var result = await SeedUsdaAsync();

        result.FoodsReclaimed.Should().Be(377);
        result.FoodsAdded.Should().Be(0);
        result.FoodsDiffering.Should().Be(0, "mỗi dòng được ghép với mục có cùng tên và cùng 5 giá trị");

        await using var db = NewDb();
        var rows = await db.Foods.Where(f => f.Source == Usda).ToDictionaryAsync(f => f.SourceFoodCode!.Value);
        foreach (var item in _usda.Foods)
        {
            var row = rows[item.Code];
            (row.KcalPer100g, row.ProteinGPer100g, row.CarbsGPer100g, row.FatGPer100g, row.FiberGPer100g)
                .Should().Be((item.Kcal, item.ProteinG, item.CarbsG, item.FatG, item.FiberG), $"mã {item.Code}");
        }

        // Broccoli 5 (32 kcal) và 104 (31 kcal) khác giá trị: ghép theo giá trị, không theo thứ tự.
        rows[5].KcalPer100g.Should().Be(32m);
        rows[104].KcalPer100g.Should().Be(31m);
        // Strawberries 38 và 105 giống hệt nhau: ghép theo thứ tự, mã nhỏ hơn nhận FoodId nhỏ hơn.
        rows[38].FoodId.Should().BeLessThan(rows[105].FoodId);
    }

    [Fact]
    public async Task Seed_WhenLegacyRowValuesDiffer_ReclaimsIt_KeepsDbValues_AndWarns()
    {
        await using (var db = NewDb())
        {
            var hummus = _usda.Foods.Single(f => f.Code == 1);
            var category = new FoodCategory { CategoryName = hummus.Category };
            db.Foods.Add(LegacyRow(hummus, category));
            await db.SaveChangesAsync();
            var row = await db.Foods.SingleAsync();
            row.KcalPer100g = 230m;
            row.FiberGPer100g = null;
            await db.SaveChangesAsync();
        }

        var logger = new CapturingLogger<ReferenceDataSeeder>();
        var result = await SeedUsdaAsync(logger: logger);

        result.FoodsReclaimed.Should().Be(1);
        result.FoodsDiffering.Should().Be(1);
        result.FoodsAdded.Should().Be(CanonicalCount - 1);
        result.FoodsAmbiguous.Should().Be(0);
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("usda/1 "));

        await using var check = NewDb();
        var reclaimed = await check.Foods.SingleAsync(f => f.Source == Usda && f.SourceFoodCode == 1);
        reclaimed.KcalPer100g.Should().Be(230m, "giữ giá trị trong DB, để chủ dự án quyết định");
        reclaimed.FiberGPer100g.Should().BeNull();
        (await check.Foods.CountAsync(f => f.Source == Usda && f.FoodName == "Hummus, commercial")).Should().Be(1);
    }

    [Fact]
    public async Task Seed_WhenSeveralLegacyRowsShareANameButNoneMatches_IsAmbiguous_AndInsertsNothingForIt()
    {
        await using (var db = NewDb())
        {
            foreach (var kcal in new[] { 200m, 210m })
            {
                db.Foods.Add(new Food
                {
                    FoodName = "HUMMUS,  commercial", KcalPer100g = kcal, ProteinGPer100g = 7, CarbsGPer100g = 15, FatGPer100g = 17,
                    Source = Usda, IsVerified = true, CreatedAt = DateTime.UtcNow,
                });
            }

            await db.SaveChangesAsync();
        }

        var logger = new CapturingLogger<ReferenceDataSeeder>();
        var result = await SeedUsdaAsync(logger: logger);

        result.FoodsAmbiguous.Should().Be(1);
        result.FoodsReclaimed.Should().Be(0);
        result.FoodsAdded.Should().Be(CanonicalCount - 1);
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("không ghép được"));

        await using var check = NewDb();
        (await check.Foods.CountAsync(f => f.Source == Usda)).Should().Be(CanonicalCount - 1 + 2);
        (await check.Foods.AnyAsync(f => f.SourceFoodCode == 1 && f.Source == Usda)).Should().BeFalse();
    }

    [Fact]
    public async Task Seed_NeverReclaimsOrChangesUsdaRowCreatedByAUser()
    {
        await using (var db = NewDb())
        {
            db.Users.Add(NewUser(41));
            var hummus = _usda.Foods.Single(f => f.Code == 1);
            var row = LegacyRow(hummus, new FoodCategory { CategoryName = hummus.Category });
            row.CreatedBy = 41;
            row.IsVerified = false;
            db.Foods.Add(row);
            await db.SaveChangesAsync();
        }

        var before = await SnapshotAsync(f => f.CreatedBy == 41);

        var result = await SeedUsdaAsync();

        result.FoodsReclaimed.Should().Be(0);
        result.FoodsAdded.Should().Be(CanonicalCount, "món người dùng không phải ứng viên nhận lại");
        (await SnapshotAsync(f => f.CreatedBy == 41)).Should().Equal(before);
    }

    [Fact]
    public async Task Seed_WhenCodedRowNutritionDiffers_DoesNotOverwriteIt_ButRestoresSourceRef()
    {
        await SeedUsdaAsync();
        await using (var db = NewDb())
        {
            var row = await db.Foods.SingleAsync(f => f.Source == Usda && f.SourceFoodCode == 1);
            row.KcalPer100g = 999m;
            row.SourceRef = "đã sửa tay";
            await db.SaveChangesAsync();
        }

        var result = await SeedUsdaAsync(WithFood(_usda, 2, f => f with { ProteinG = f.ProteinG + 1 }));

        result.Should().Be(new ReferenceSeedResult(0, 0, 1, CanonicalCount - 1, 0)
        {
            FoodsDuplicatesNotInserted = DuplicateCount,
            FoodsDiffering = 2,
        });

        await using var check = NewDb();
        var one = await check.Foods.SingleAsync(f => f.Source == Usda && f.SourceFoodCode == 1);
        one.KcalPer100g.Should().Be(999m, "USDA dùng chính sách không ghi đè dinh dưỡng");
        one.SourceRef.Should().Be("USDA (bộ dữ liệu chưa xác định); mã nội bộ SmartMacro 1");
        var two = await check.Foods.SingleAsync(f => f.Source == Usda && f.SourceFoodCode == 2);
        two.ProteinGPer100g.Should().Be(3.35m, "đổi số trong file không làm đổi dòng đã có");
    }

    // ── DB của app có sẵn 35 món ──────────────────────────────────────

    [Fact]
    public async Task Startup_OnAppDatabaseWith35ExistingFoods_KeepsThem_AndSeedsVtnAndUsda()
    {
        await using (var db = NewDb())
        {
            db.Users.Add(NewUser(51));
            for (var i = 1; i <= 34; i++)
            {
                db.Foods.Add(new Food
                {
                    FoodName = $"Món hệ thống {i}", KcalPer100g = 100 + i, ProteinGPer100g = i % 25, CarbsGPer100g = i % 30,
                    FatGPer100g = i % 10, FiberGPer100g = i % 2 == 0 ? 1.5m : null,
                    Source = "system_verified", IsVerified = true, CreatedAt = DateTime.UtcNow,
                });
            }

            db.Foods.Add(new Food
            {
                FoodName = "cà phê sữa", KcalPer100g = 80, ProteinGPer100g = 2, CarbsGPer100g = 12, FatGPer100g = 3,
                Source = "user_submitted", IsVerified = false, CreatedBy = 51, CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();

            var systemFood = await db.Foods.FirstAsync(f => f.Source == "system_verified");
            var userFood = await db.Foods.SingleAsync(f => f.Source == "user_submitted");
            foreach (var food in new[] { systemFood, userFood })
            {
                db.MealLogs.Add(new MealLog
                {
                    UserId = 51, FoodId = food.FoodId, LogDate = new DateOnly(2026, 12, 8), MealSlot = "breakfast",
                    ConsumedGrams = 100, KcalSnapshot = food.KcalPer100g, ProteinGSnapshot = food.ProteinGPer100g,
                    CarbsGSnapshot = food.CarbsGPer100g, FatGSnapshot = food.FatGPer100g, CreatedAt = DateTime.UtcNow,
                });
            }

            db.UserFoodInventories.Add(new UserFoodInventory { UserId = 51, FoodId = systemFood.FoodId, QuantityGrams = 500, UpdatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var before = await SnapshotAsync(f => f.Source is "system_verified" or "user_submitted");
        var mealLogsBefore = await MealLogFoodIdsAsync();

        var logger = new CapturingLogger<ReferenceDataSeeder>();
        var services = new ServiceCollection();
        services.AddDbContext<SmartMacroDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<ReferenceDataSeeder>();
        services.AddSingleton<ILogger<ReferenceDataSeeder>>(logger);
        await using var provider = services.BuildServiceProvider();

        await ReferenceDataStartup.SeedIfEnabledAsync(provider, Config("true"), new TestHostEnvironment("Development"));

        logger.Entries.Should().NotContain(e => e.Level >= LogLevel.Warning);
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Information && e.Message.Contains("vtn_fct_2007:")
                                                   && e.Message.Contains("món thêm 114"));
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Information && e.Message.Contains("usda:")
                                                   && e.Message.Contains($"món thêm {CanonicalCount}, nhận lại 0")
                                                   && e.Message.Contains($"trùng không chèn {DuplicateCount}"));

        await using var check = NewDb();
        (await check.Foods.CountAsync(f => f.Source == Vtn)).Should().Be(114);
        (await check.Foods.CountAsync(f => f.Source == Usda)).Should().Be(CanonicalCount);
        (await check.Foods.CountAsync()).Should().Be(35 + 114 + CanonicalCount);
        (await SnapshotAsync(f => f.Source is "system_verified" or "user_submitted")).Should().Equal(before,
            "seeder không đổi hay xóa 35 món sẵn có");
        (await MealLogFoodIdsAsync()).Should().Equal(mealLogsBefore);
        (await check.UserFoodInventories.CountAsync()).Should().Be(1);
    }

    private async Task<List<long>> MealLogFoodIdsAsync()
    {
        await using var db = NewDb();
        return await db.MealLogs.OrderBy(m => m.LogId).Select(m => m.FoodId).ToListAsync();
    }

    [Fact]
    public void Startup_SeedsVtnBeforeUsda_WithTheirOwnPolicies()
    {
        ReferenceDataStartup.Datasets.Select(d => (d.Source, d.Policy)).Should().Equal(
            (Vtn, ReferenceSeedPolicy.UpdateInPlace),
            (Usda, ReferenceSeedPolicy.InsertAndReclaim));
    }

    private static string ReferenceDataSeederNameKey(string name)
        => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static IConfiguration Config(string? flag)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(flag is null
                ? []
                : [new KeyValuePair<string, string?>(StartupSettings.SeedReferenceDataKey, flag)])
            .Build();

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "SmartMacro.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }
}
