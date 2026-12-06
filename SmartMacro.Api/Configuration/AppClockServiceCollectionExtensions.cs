using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Services;

namespace SmartMacro.Api.Configuration;

public static class AppClockServiceCollectionExtensions
{
    public const string TimeZoneIdKey = "App:TimeZoneId";

    /// <summary>
    /// Đăng ký <see cref="IAppClock"/> (singleton). Múi giờ được resolve khi singleton được tạo,
    /// nên Program.cs phải resolve nó một lần sau Build() để lỗi múi giờ lộ ra lúc khởi động.
    /// </summary>
    public static IServiceCollection AddAppClock(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IAppClock>(sp =>
            new AppClock(sp.GetRequiredService<TimeProvider>(), configuration[TimeZoneIdKey]));
        return services;
    }
}
