using System;

namespace SmartMacro.Api.Models;

/// <summary>
/// Một lần uống nước do người dùng nhập tay (F2). Mỗi ngày có thể có nhiều dòng.
/// Bảng water_logs, migration AddDailyLogs.
/// </summary>
public partial class WaterLog
{
    public long WaterLogId { get; set; }

    public long UserId { get; set; }

    /// <summary>Ngày nghiệp vụ theo giờ Việt Nam (IAppClock.Today).</summary>
    public DateOnly LogDate { get; set; }

    public int AmountMl { get; set; }

    /// <summary>Thời điểm ghi, UTC.</summary>
    public DateTime CreatedAt { get; set; }
}
