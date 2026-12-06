using System.Data.Common;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
/// Test seeder dữ liệu tham chiếu VTN-FCT 2007 trên SQLite in-memory tạo bằng EnsureCreated
/// (đồng thời kiểm chứng unique index có lọc UQ_foods_source_code chạy được trên SQLite).
/// Mỗi lần seed dùng một DbContext mới để mô phỏng các lần khởi động riêng biệt.
/// </summary>
public sealed class ReferenceDataSeederTests : IDisposable
{
    private const string Vtn = "vtn_fct_2007";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ReferenceFoodDataset _dataset = VtnFct2007Data.Load();

    public ReferenceDataSeederTests()
    {
        _connection.Open();
        using var db = NewDb();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private SmartMacroDbContext NewDb()
        => new(new DbContextOptionsBuilder<SmartMacroDbContext>().UseSqlite(_connection).Options);

    private async Task<ReferenceSeedResult> SeedAsync(ReferenceFoodDataset dataset, ILogger<ReferenceDataSeeder>? logger = null)
    {
        await using var db = NewDb();
        var seeder = new ReferenceDataSeeder(db, logger ?? NullLogger<ReferenceDataSeeder>.Instance);
        return await seeder.SeedAsync(dataset);
    }

    private static ReferenceFoodDataset WithFood(ReferenceFoodDataset dataset, int code, Func<ReferenceFoodItem, ReferenceFoodItem> change)
        => dataset with { Foods = dataset.Foods.Select(f => f.Code == code ? change(f) : f).ToList() };

    private static User NewUser(long id) => new()
    {
        UserId = id,
        Email = $"seed{id}@test.com",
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

    // ── Thêm mới và idempotent ────────────────────────────────────────

    [Fact]
    public async Task Seed_OnEmptyDatabase_AddsAllFoodsAndTheFourCategories()
    {
        var result = await SeedAsync(_dataset);

        result.Should().Be(new ReferenceSeedResult(CategoriesAdded: 4, FoodsAdded: 114, FoodsUpdated: 0, FoodsUnchanged: 0, FoodsSkipped: 0));

        await using var db = NewDb();
        var foods = await db.Foods.Include(f => f.Category).Where(f => f.Source == Vtn).ToListAsync();
        foods.Should().HaveCount(114);
        foods.Should().OnlyContain(f =>
            f.SourceFoodCode != null && f.SourceRef != null && f.IsVerified && f.FiberGPer100g == null &&
            f.CreatedBy == null && f.Category != null);
        (await db.FoodCategories.Select(c => c.CategoryName).ToListAsync())
            .Should().BeEquivalentTo(_dataset.Categories);

        var egg = foods.Single(f => f.SourceFoodCode == 9001);
        var expected = _dataset.Foods.Single(f => f.Code == 9001);
        egg.FoodName.Should().Be(expected.Name);
        egg.KcalPer100g.Should().Be(expected.Kcal);
        egg.ProteinGPer100g.Should().Be(expected.ProteinG);
        egg.FatGPer100g.Should().Be(expected.FatG);
        egg.CarbsGPer100g.Should().Be(expected.CarbsG);
        egg.SourceRef.Should().Be(expected.SourceRef);
        egg.Category!.CategoryName.Should().Be(expected.Category);
    }

    [Fact]
    public async Task Seed_RunTwice_KeepsRowCounts_AndReportsEverythingUnchanged()
    {
        await SeedAsync(_dataset);
        int foodsAfterFirst, categoriesAfterFirst;
        await using (var db = NewDb())
        {
            foodsAfterFirst = await db.Foods.CountAsync();
            categoriesAfterFirst = await db.FoodCategories.CountAsync();
        }

        var second = await SeedAsync(_dataset);

        second.Should().Be(new ReferenceSeedResult(0, 0, 0, 114, 0));
        await using var check = NewDb();
        (await check.Foods.CountAsync()).Should().Be(foodsAfterFirst);
        (await check.FoodCategories.CountAsync()).Should().Be(categoriesAfterFirst);
    }

    // ── Cập nhật ─────────────────────────────────────────────────────

    [Fact]
    public async Task Seed_WhenNutritionChangesInDataset_UpdatesTheExistingRowInPlace()
    {
        await SeedAsync(_dataset);
        long foodId;
        await using (var db = NewDb())
        {
            foodId = (await db.Foods.SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 1004)).FoodId;
        }

        var changed = WithFood(_dataset, 1004, f => f with
        {
            Kcal = f.Kcal + 1, ProteinG = f.ProteinG + 0.5m, FatG = f.FatG + 0.1m, CarbsG = f.CarbsG - 0.2m,
            SourceRef = "VTN-FCT 2007, tr.4; thải bỏ 1%",
        });
        var result = await SeedAsync(changed);

        result.Should().Be(new ReferenceSeedResult(0, 0, 1, 113, 0));
        var expected = changed.Foods.Single(f => f.Code == 1004);
        await using var check = NewDb();
        var food = await check.Foods.SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 1004);
        food.FoodId.Should().Be(foodId, "seeder cập nhật tại chỗ, không xóa rồi thêm lại");
        food.KcalPer100g.Should().Be(expected.Kcal);
        food.ProteinGPer100g.Should().Be(expected.ProteinG);
        food.FatGPer100g.Should().Be(expected.FatG);
        food.CarbsGPer100g.Should().Be(expected.CarbsG);
        food.SourceRef.Should().Be(expected.SourceRef);
    }

    [Fact]
    public async Task Seed_WhenNameOrCategoryChanges_UpdatesFoodNameAndCategory_AndResetsFiber()
    {
        await SeedAsync(_dataset);
        await using (var db = NewDb())
        {
            // Giả lập ai đó đã ghi xơ vào bản ghi VTN: seeder phải đưa về NULL (celluloza không ánh xạ sang xơ).
            var food = await db.Foods.SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 3017);
            food.FiberGPer100g = 2.5m;
            await db.SaveChangesAsync();
        }

        var original = _dataset.Foods.Single(f => f.Code == 3017);
        original.Category.Should().NotBe("Béo & sữa");
        var changed = WithFood(_dataset, 3017, f => f with { Name = f.Name + " (sửa tên)", Category = "Béo & sữa" });

        var result = await SeedAsync(changed);

        result.FoodsUpdated.Should().Be(1);
        result.FoodsUnchanged.Should().Be(113);
        await using var check = NewDb();
        var updated = await check.Foods.Include(f => f.Category).SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 3017);
        updated.FoodName.Should().Be(original.Name + " (sửa tên)");
        updated.Category!.CategoryName.Should().Be("Béo & sữa");
        updated.FiberGPer100g.Should().BeNull();
        (await check.FoodCategories.CountAsync()).Should().Be(4, "không tạo thêm danh mục khi đổi danh mục của món");
    }

    [Fact]
    public async Task Seed_UsesExistingCategoryWithSameName_InsteadOfCreatingDuplicates()
    {
        await using (var db = NewDb())
        {
            db.FoodCategories.Add(new FoodCategory { CategoryName = "Tinh bột" });
            await db.SaveChangesAsync();
        }

        var result = await SeedAsync(_dataset);

        result.CategoriesAdded.Should().Be(3);
        await using var check = NewDb();
        (await check.FoodCategories.CountAsync(c => c.CategoryName == "Tinh bột")).Should().Be(1);
    }

    // ── Không đụng dữ liệu khác ───────────────────────────────────────

    [Fact]
    public async Task Seed_WithExistingRowThatHasCreatedBy_SkipsIt_AndLogsWarning()
    {
        await using (var db = NewDb())
        {
            db.Users.Add(NewUser(7));
            db.Foods.Add(new Food
            {
                FoodName = "Món người dùng trùng khóa", KcalPer100g = 1, ProteinGPer100g = 2, CarbsGPer100g = 3, FatGPer100g = 4,
                FiberGPer100g = 5, Source = Vtn, SourceFoodCode = 1001, SourceRef = "ghi chú người dùng",
                IsVerified = false, CreatedBy = 7, CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var logger = new CapturingLogger<ReferenceDataSeeder>();
        var result = await SeedAsync(_dataset, logger);

        result.Should().Be(new ReferenceSeedResult(4, 113, 0, 0, 1));
        logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning && e.Message.Contains("1001"));

        await using var check = NewDb();
        var food = await check.Foods.SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 1001);
        food.FoodName.Should().Be("Món người dùng trùng khóa");
        food.KcalPer100g.Should().Be(1);
        food.FiberGPer100g.Should().Be(5);
        food.SourceRef.Should().Be("ghi chú người dùng");
        food.CategoryId.Should().BeNull();
    }

    [Fact]
    public async Task Seed_DoesNotChangeExistingUsdaFoods_OrUserFoods()
    {
        await using (var db = NewDb())
        {
            db.Users.Add(NewUser(11));
            for (var i = 1; i <= 377; i++)
            {
                db.Foods.Add(new Food
                {
                    FoodName = $"USDA food {i}, raw", KcalPer100g = 100 + i % 50, ProteinGPer100g = i % 30,
                    CarbsGPer100g = i % 40, FatGPer100g = i % 20, FiberGPer100g = i % 3 == 0 ? null : 1.5m,
                    Source = "usda", IsVerified = true, CreatedAt = DateTime.UtcNow,
                });
            }

            // Món người dùng có tên trùng một món VTN: seeder nhận diện theo (Source, SourceFoodCode), không theo tên.
            db.Foods.Add(new Food
            {
                FoodName = "Trứng gà", KcalPer100g = 150, ProteinGPer100g = 13, CarbsGPer100g = 1, FatGPer100g = 10,
                Source = "user_submitted", IsVerified = false, CreatedBy = 11, CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var before = await SnapshotNonVtnFoodsAsync();

        await SeedAsync(_dataset);
        await SeedAsync(WithFood(_dataset, 9001, f => f with { Kcal = f.Kcal + 1 }));

        var after = await SnapshotNonVtnFoodsAsync();
        before.Should().HaveCount(378);
        after.Should().Equal(before);
    }

    private async Task<List<string>> SnapshotNonVtnFoodsAsync()
    {
        await using var db = NewDb();
        var foods = await db.Foods.Where(f => f.Source != Vtn).OrderBy(f => f.FoodId).ToListAsync();
        return foods.Select(f => string.Join('|', f.FoodId, f.FoodName, f.CategoryId, f.KcalPer100g, f.ProteinGPer100g,
            f.CarbsGPer100g, f.FatGPer100g, f.FiberGPer100g, f.IsVerified, f.Source, f.SourceFoodCode, f.SourceRef,
            f.CreatedBy)).ToList();
    }

    [Fact]
    public async Task Seed_NeverDeletesVtnFoods_ReferencedByMealLogOrInventory()
    {
        await SeedAsync(_dataset);
        long foodId;
        await using (var db = NewDb())
        {
            db.Users.Add(NewUser(21));
            var food = await db.Foods.SingleAsync(f => f.Source == Vtn && f.SourceFoodCode == 9001);
            foodId = food.FoodId;
            var inventory = new UserFoodInventory { UserId = 21, FoodId = foodId, QuantityGrams = 300, UpdatedAt = DateTime.UtcNow };
            db.UserFoodInventories.Add(inventory);
            db.MealLogs.Add(new MealLog
            {
                UserId = 21, FoodId = foodId, Inventory = inventory, LogDate = new DateOnly(2026, 12, 6), MealSlot = "breakfast",
                ConsumedGrams = 100, KcalSnapshot = 166, ProteinGSnapshot = 14.8m, CarbsGSnapshot = 0.5m, FatGSnapshot = 11.6m,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        // Lần seed sau: món 9001 bị bỏ khỏi bộ dữ liệu, một món khác đổi số.
        var withoutEgg = _dataset with { Foods = _dataset.Foods.Where(f => f.Code != 9001).ToList() };
        var result = await SeedAsync(WithFood(withoutEgg, 1004, f => f with { Kcal = f.Kcal + 1 }));

        result.FoodsUpdated.Should().Be(1);
        await using var check = NewDb();
        (await check.Foods.CountAsync(f => f.Source == Vtn)).Should().Be(114, "seeder không bao giờ xóa");
        (await check.Foods.AnyAsync(f => f.FoodId == foodId)).Should().BeTrue();
        (await check.MealLogs.SingleAsync()).FoodId.Should().Be(foodId);
        (await check.UserFoodInventories.SingleAsync()).FoodId.Should().Be(foodId);
    }

    // ── Unique index có lọc trên SQLite ───────────────────────────────

    [Fact]
    public async Task FilteredUniqueIndex_RejectsDuplicateSourceCode_ButAllowsManyNullCodes()
    {
        await SeedAsync(_dataset);

        await using (var db = NewDb())
        {
            db.Foods.Add(new Food { FoodName = "a", Source = "user_submitted", CreatedAt = DateTime.UtcNow });
            db.Foods.Add(new Food { FoodName = "b", Source = "user_submitted", CreatedAt = DateTime.UtcNow });
            await db.Invoking(d => d.SaveChangesAsync()).Should().NotThrowAsync();
        }

        await using (var db = NewDb())
        {
            db.Foods.Add(new Food { FoodName = "trùng mã", Source = Vtn, SourceFoodCode = 1001, CreatedAt = DateTime.UtcNow });
            await db.Invoking(d => d.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
        }
    }

    // ── Cờ Database:SeedReferenceData lúc khởi động ───────────────────

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Staging", null)]
    [InlineData("Production", "false")]
    [InlineData("Development", "false")]
    public async Task Startup_WhenFlagIsOff_DoesNotTouchTheDatabase(string environment, string? flag)
    {
        var probe = new DbAccessProbe();
        await using var services = BuildServices(probe, sqliteConnectionString: "DataSource=:memory:");

        await ReferenceDataStartup.SeedIfEnabledAsync(services, Config(flag), new TestHostEnvironment(environment));

        probe.ConnectionsOpened.Should().Be(0);
        probe.CommandsExecuted.Should().Be(0);
    }

    [Fact]
    public async Task Startup_WhenFlagIsOnInDevelopment_TouchesTheDatabase_AndLogsErrorsWithoutThrowing()
    {
        // Không có bảng (chưa tạo schema) nên seed lỗi; ở Development chỉ log, không ném.
        var probe = new DbAccessProbe();
        await using var services = BuildServices(probe, sqliteConnectionString: "DataSource=:memory:");

        var act = () => ReferenceDataStartup.SeedIfEnabledAsync(services, Config(null), new TestHostEnvironment("Development"));

        await act.Should().NotThrowAsync();
        probe.ConnectionsOpened.Should().BeGreaterThan(0, "bộ đếm phải phát hiện được truy cập DB khi cờ bật");
    }

    [Fact]
    public async Task Startup_WhenSeedFailsOutsideDevelopment_Rethrows()
    {
        var probe = new DbAccessProbe();
        await using var services = BuildServices(probe, sqliteConnectionString: "DataSource=:memory:");

        var act = () => ReferenceDataStartup.SeedIfEnabledAsync(services, Config("true"), new TestHostEnvironment("Production"));

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task Startup_WhenFlagIsOn_SeedsTheEmbeddedDataset()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SmartMacroDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<ReferenceDataSeeder>();
        await using var provider = services.BuildServiceProvider();

        await ReferenceDataStartup.SeedIfEnabledAsync(provider, Config("true"), new TestHostEnvironment("Production"));

        await using var check = NewDb();
        (await check.Foods.CountAsync(f => f.Source == Vtn)).Should().Be(114);
    }

    private static IConfiguration Config(string? flag)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(flag is null
                ? []
                : [new KeyValuePair<string, string?>(StartupSettings.SeedReferenceDataKey, flag)])
            .Build();

    private static ServiceProvider BuildServices(DbAccessProbe probe, string sqliteConnectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SmartMacroDbContext>(o => o.UseSqlite(sqliteConnectionString).AddInterceptors(probe, probe.Commands));
        services.AddScoped<ReferenceDataSeeder>();
        return services.BuildServiceProvider();
    }

    private sealed class DbAccessProbe : DbConnectionInterceptor
    {
        public DbAccessProbe() => Commands = new CommandProbe(this);

        public int ConnectionsOpened;
        public int CommandsExecuted;
        public CommandProbe Commands { get; }

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            Interlocked.Increment(ref ConnectionsOpened);
            return result;
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref ConnectionsOpened);
            return ValueTask.FromResult(result);
        }

        public sealed class CommandProbe(DbAccessProbe owner) : DbCommandInterceptor
        {
            public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
            {
                Interlocked.Increment(ref owner.CommandsExecuted);
                return result;
            }
        }
    }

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
