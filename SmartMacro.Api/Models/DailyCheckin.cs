using System;

namespace SmartMacro.Api.Models;

/// <summary>
/// Số bước chân và giờ ngủ do người dùng nhập tay (F2). Một dòng mỗi người mỗi ngày.
/// Bảng daily_checkins, migration AddDailyLogs.
/// Giờ ngủ được tính cho ngày thức dậy: đêm 7→8 ghi vào ngày 8 (ADR 0005).
/// </summary>
public partial class DailyCheckin
{
    public long CheckinId { get; set; }

    public long UserId { get; set; }

    /// <summary>Ngày nghiệp vụ theo giờ Việt Nam (IAppClock.Today).</summary>
    public DateOnly CheckinDate { get; set; }

    /// <summary>Số bước chân trong ngày. null = chưa nhập.</summary>
    public int? Steps { get; set; }

    /// <summary>Số phút ngủ của đêm trước ngày này. null = chưa nhập.</summary>
    public int? SleepMinutes { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC, do service gán (không có trigger).</summary>
    public DateTime UpdatedAt { get; set; }
}
