namespace SmartMacro.Api.Interfaces;

/// <summary>
/// Đồng hồ ứng dụng. API chạy trên Azure (UTC) nhưng "ngày nghiệp vụ" (hôm nay của DailyTarget,
/// MealLog, Dashboard, Optimization, hạn dùng Inventory) phải tính theo giờ Việt Nam (UTC+7).
/// </summary>
public interface IAppClock
{
    /// <summary>Thời điểm hiện tại theo UTC. Dùng cho CreatedAt/UpdatedAt.</summary>
    DateTime UtcNow { get; }

    /// <summary>Giờ hiện tại theo múi giờ ứng dụng (mặc định giờ Việt Nam).</summary>
    DateTime Now { get; }

    /// <summary>Ngày hiện tại theo múi giờ ứng dụng. Dùng cho mọi "ngày nghiệp vụ".</summary>
    DateOnly Today { get; }
}
