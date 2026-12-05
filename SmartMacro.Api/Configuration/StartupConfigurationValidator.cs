using System.Text;

namespace SmartMacro.Api.Configuration;

/// <summary>
/// Fail-fast khi thiếu cấu hình bắt buộc ở môi trường khác Development.
/// Thông báo lỗi chỉ nêu TÊN khóa, không bao giờ in giá trị.
/// </summary>
public static class StartupConfigurationValidator
{
    public const string JwtKeyName = "Jwt:Key";
    public const string ConnectionStringName = "ConnectionStrings:DefaultConnection";

    // HMAC-SHA256 cần khóa tối thiểu 256 bit.
    public const int MinJwtKeyBytes = 32;

    private const string ChangeMeMarker = "CHANGE_ME";
    private static readonly string[] JwtPlaceholders = ["YOUR_JWT_SECRET", ChangeMeMarker];
    private static readonly string[] ConnectionPlaceholders = ["YOUR_SERVER", ChangeMeMarker];

    /// <summary>Trả về danh sách tên khóa không hợp lệ (rỗng nếu hợp lệ).</summary>
    public static IReadOnlyList<string> FindInvalidKeys(IConfiguration configuration)
    {
        var invalid = new List<string>();

        var jwtKey = configuration[JwtKeyName];
        if (string.IsNullOrWhiteSpace(jwtKey)
            || Encoding.UTF8.GetByteCount(jwtKey) < MinJwtKeyBytes
            || ContainsAny(jwtKey, JwtPlaceholders))
        {
            invalid.Add(JwtKeyName);
        }

        var connectionString = configuration[ConnectionStringName];
        if (string.IsNullOrWhiteSpace(connectionString)
            || ContainsAny(connectionString, ConnectionPlaceholders))
        {
            invalid.Add(ConnectionStringName);
        }

        return invalid;
    }

    /// <summary>
    /// Ném <see cref="InvalidOperationException"/> nếu môi trường khác Development
    /// và có khóa bắt buộc bị thiếu, quá ngắn hoặc còn placeholder.
    /// </summary>
    public static void EnsureValid(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return;
        }

        var invalid = FindInvalidKeys(configuration);
        if (invalid.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Cấu hình bắt buộc bị thiếu hoặc không hợp lệ (rỗng, quá ngắn hoặc còn placeholder): {string.Join(", ", invalid)}. "
            + "Đặt các khóa này qua biến môi trường (dùng '__' thay cho ':') hoặc App Settings trước khi khởi động.");
    }

    private static bool ContainsAny(string value, IEnumerable<string> markers)
        => markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
