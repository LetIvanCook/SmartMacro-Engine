using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SmartMacro.Api.Configuration;
using SmartMacro.Api.Models;

namespace SmartMacro.Tests;

/// <summary>
/// Unit tests cho cấu hình khởi động (D0-01): cờ auto-migrate, fail-fast validator,
/// cờ file logging và cấu hình retry SQL Server. Mọi cấu hình nằm trong chính test.
/// </summary>
public class StartupConfigurationTests
{
    private const string ValidJwtKey = "TestOnly_0123456789_abcdefghijklmnop_XYZ"; // 40 byte
    private const string ValidConnection = "Server=tcp:db.local,1433;Database=Test;Encrypt=True;";

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "SmartMacro.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration BuildConfig(params (string Key, string? Value)[] values)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    private static IConfiguration ValidConfig(string? jwtKey = ValidJwtKey, string? connection = ValidConnection)
        => BuildConfig(
            (StartupConfigurationValidator.JwtKeyName, jwtKey),
            (StartupConfigurationValidator.ConnectionStringName, connection));

    // ── Auto-migrate ────────────────────────────────────────────────

    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Production", null, false)]
    [InlineData("Staging", null, false)]
    [InlineData("Development", "false", false)]
    [InlineData("Production", "true", true)]
    [InlineData("Production", "false", false)]
    [InlineData("Development", "true", true)]
    public void ResolveAutoMigrate_UsesExplicitValue_OrDefaultsToDevelopmentOnly(
        string environment, string? configured, bool expected)
    {
        var config = configured is null
            ? BuildConfig()
            : BuildConfig((StartupSettings.AutoMigrateKey, configured));

        StartupSettings.ResolveAutoMigrate(config, new FakeHostEnvironment(environment))
            .Should().Be(expected);
    }

    // ── Seed dữ liệu tham chiếu ─────────────────────────────────────

    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Production", null, false)]
    [InlineData("Staging", null, false)]
    [InlineData("Development", "false", false)]
    [InlineData("Production", "true", true)]
    [InlineData("Production", "false", false)]
    public void ResolveSeedReferenceData_UsesExplicitValue_OrDefaultsToDevelopmentOnly(
        string environment, string? configured, bool expected)
    {
        var config = configured is null
            ? BuildConfig()
            : BuildConfig((StartupSettings.SeedReferenceDataKey, configured));

        StartupSettings.ResolveSeedReferenceData(config, new FakeHostEnvironment(environment))
            .Should().Be(expected);
    }

    // ── File logging ────────────────────────────────────────────────

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void IsFileLoggingEnabled_DefaultsToFalse_UnlessExplicitlyEnabled(string? configured, bool expected)
    {
        var config = configured is null
            ? BuildConfig()
            : BuildConfig((StartupSettings.FileLoggingKey, configured));

        StartupSettings.IsFileLoggingEnabled(config).Should().Be(expected);
    }

    // ── Validator ───────────────────────────────────────────────────

    [Fact]
    public void FindInvalidKeys_WithValidValues_ReturnsEmpty()
    {
        StartupConfigurationValidator.FindInvalidKeys(ValidConfig()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0123456789012345678901234567890")] // 31 byte
    [InlineData("YOUR_JWT_SECRET_KEY_MUST_BE_AT_LEAST_32_BYTES_LONG")]
    [InlineData("your_jwt_secret_key_must_be_at_least_32_bytes_long")]
    [InlineData("CHANGE_ME_DEVELOPMENT_JWT_SECRET_KEY_MIN_32_CHARS")]
    [InlineData("change_me_development_jwt_secret_key_min_32_chars")]
    public void FindInvalidKeys_WithBadJwtKey_ReportsOnlyJwtKey(string? jwtKey)
    {
        StartupConfigurationValidator.FindInvalidKeys(ValidConfig(jwtKey: jwtKey))
            .Should().Equal(StartupConfigurationValidator.JwtKeyName);
    }

    [Fact]
    public void FindInvalidKeys_JwtKeyLength_IsMeasuredInUtf8Bytes()
    {
        // 11 ký tự tiếng Việt có dấu × 3 byte = 33 byte UTF-8 dù chỉ 11 ký tự.
        var key = new string('ễ', 11);

        StartupConfigurationValidator.FindInvalidKeys(ValidConfig(jwtKey: key)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Server=YOUR_SERVER;Database=SmartMacroDb;User Id=YOUR_USER;Password=YOUR_PASSWORD;")]
    [InlineData("Server=your_server;Database=SmartMacroDb;")]
    [InlineData("Server=tcp:x.database.windows.net;Password=CHANGE_ME_PASSWORD;")]
    [InlineData("Server=tcp:x.database.windows.net;Password=change_me;")]
    public void FindInvalidKeys_WithBadConnectionString_ReportsOnlyConnectionString(string? connection)
    {
        StartupConfigurationValidator.FindInvalidKeys(ValidConfig(connection: connection))
            .Should().Equal(StartupConfigurationValidator.ConnectionStringName);
    }

    [Fact]
    public void EnsureValid_InDevelopment_DoesNotThrowEvenWhenMissing()
    {
        var act = () => StartupConfigurationValidator.EnsureValid(
            BuildConfig(), new FakeHostEnvironment(Environments.Development));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void EnsureValid_OutsideDevelopment_WhenMissing_ThrowsListingBothKeyNames(string environment)
    {
        var act = () => StartupConfigurationValidator.EnsureValid(
            BuildConfig(), new FakeHostEnvironment(environment));

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should()
            .Contain(StartupConfigurationValidator.JwtKeyName)
            .And.Contain(StartupConfigurationValidator.ConnectionStringName);
    }

    [Fact]
    public void EnsureValid_OutsideDevelopment_WithValidValues_DoesNotThrow()
    {
        var act = () => StartupConfigurationValidator.EnsureValid(
            ValidConfig(), new FakeHostEnvironment(Environments.Production));

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureValid_ErrorMessage_NeverContainsConfiguredValues()
    {
        const string shortSecret = "s3cr3t-value-123";
        const string connectionWithPlaceholder = "Server=YOUR_SERVER;User Id=admin_user;Password=Hunter2Pass!;";

        var act = () => StartupConfigurationValidator.EnsureValid(
            ValidConfig(jwtKey: shortSecret, connection: connectionWithPlaceholder),
            new FakeHostEnvironment(Environments.Production));

        var message = act.Should().Throw<InvalidOperationException>().Which.Message;
        message.Should().NotContain(shortSecret);
        message.Should().NotContain("Hunter2Pass!");
        message.Should().NotContain("admin_user");
        message.Should().NotContain("YOUR_SERVER");
    }

    // ── Retry SQL Server ────────────────────────────────────────────

    [Fact]
    public void ConfigureSqlServer_EnablesRetryingStrategyAndCommandTimeout()
    {
        // Không mở kết nối: chỉ dựng options và đọc cấu hình đã áp dụng.
        var options = new DbContextOptionsBuilder<SmartMacroDbContext>()
            .UseSqlServer("Server=unused.invalid;Database=Unused;", StartupSettings.ConfigureSqlServer)
            .Options;

        using var db = new SmartMacroDbContext(options);

        db.Database.GetCommandTimeout().Should().Be(StartupSettings.SqlCommandTimeoutSeconds);
        var strategy = db.Database.CreateExecutionStrategy();
        strategy.Should().BeOfType<SqlServerRetryingExecutionStrategy>();
        strategy.RetriesOnFailure.Should().BeTrue();
    }
}
