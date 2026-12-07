using Microsoft.EntityFrameworkCore.Infrastructure;

namespace SmartMacro.Api.Configuration;

/// <summary>
/// Các quyết định cấu hình lúc khởi động, tách khỏi Program.cs để test độc lập.
/// </summary>
public static class StartupSettings
{
    public const string AutoMigrateKey = "Database:AutoMigrateOnStartup";
    public const string FileLoggingKey = "FileLogging:Enabled";
    public const string SeedReferenceDataKey = "Database:SeedReferenceData";

    public const int SqlMaxRetryCount = 5;
    public static readonly TimeSpan SqlMaxRetryDelay = TimeSpan.FromSeconds(15);
    public const int SqlCommandTimeoutSeconds = 60;

    /// <summary>
    /// Đặt tường minh trong cấu hình thì dùng giá trị đó; nếu không đặt thì
    /// chỉ bật ở Development (Azure SQL serverless không bị đánh thức mỗi lần restart).
    /// </summary>
    public static bool ResolveAutoMigrate(IConfiguration configuration, IHostEnvironment environment)
        => configuration.GetValue<bool?>(AutoMigrateKey) ?? environment.IsDevelopment();

    /// <summary>
    /// Nạp dữ liệu tham chiếu (thực phẩm VTN-FCT 2007) lúc khởi động. Giống <see cref="ResolveAutoMigrate"/>:
    /// đặt tường minh thì dùng giá trị đó, không đặt thì chỉ bật ở Development.
    /// </summary>
    public static bool ResolveSeedReferenceData(IConfiguration configuration, IHostEnvironment environment)
        => configuration.GetValue<bool?>(SeedReferenceDataKey) ?? environment.IsDevelopment();

    /// <summary>
    /// Ghi log ra file chỉ khi bật tường minh (mặc định tắt; Azure Log Stream đã nhận Console).
    /// </summary>
    public static bool IsFileLoggingEnabled(IConfiguration configuration)
        => configuration.GetValue<bool?>(FileLoggingKey) ?? false;

    /// <summary>
    /// Chịu lỗi tạm thời khi Azure SQL serverless đang resume sau auto-pause (ví dụ lỗi 40613).
    /// Không tương thích với transaction thủ công: nếu sau này dùng BeginTransaction,
    /// phải bọc trong Database.CreateExecutionStrategy().ExecuteAsync(...).
    /// </summary>
    public static void ConfigureSqlServer(SqlServerDbContextOptionsBuilder sql)
    {
        sql.EnableRetryOnFailure(
            maxRetryCount: SqlMaxRetryCount,
            maxRetryDelay: SqlMaxRetryDelay,
            errorNumbersToAdd: null);
        sql.CommandTimeout(SqlCommandTimeoutSeconds);
    }
}
