namespace SmartMacro.Api.DTOs;

/// <summary>Body của POST /api/water-logs: một lần uống nước nhập tay.</summary>
public class CreateWaterLogRequestDto
{
    /// <summary>Lượng nước (ml), từ 1 đến 5000.</summary>
    public int AmountMl { get; set; }

    /// <summary>Ngày ghi (YYYY-MM-DD). Không gửi thì lấy hôm nay theo giờ Việt Nam.</summary>
    public DateOnly? LogDate { get; set; }
}

/// <summary>Một lần uống nước.</summary>
public class WaterLogItemResponseDto
{
    public long WaterLogId { get; set; }
    public DateOnly LogDate { get; set; }
    public int AmountMl { get; set; }

    /// <summary>Thời điểm ghi, UTC (có hậu tố Z trong JSON).</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>Các lần uống nước trong một ngày và tổng ml.</summary>
public class DailyWaterLogsResponseDto
{
    public DateOnly Date { get; set; }
    public int TotalMl { get; set; }
    public List<WaterLogItemResponseDto> Items { get; set; } = new();
}

/// <summary>
/// Body của PUT /api/daily-checkins/{date}. Ghi đè cả hai trường của ngày đó:
/// trường null thì ghi null (cả hai null là xóa dữ liệu ngày đó).
/// </summary>
public class DailyCheckinUpsertRequestDto
{
    /// <summary>Số bước chân, từ 0 đến 100000, hoặc null.</summary>
    public int? Steps { get; set; }

    /// <summary>Số phút ngủ đêm trước ngày này, từ 0 đến 1440, hoặc null.</summary>
    public int? SleepMinutes { get; set; }
}

/// <summary>Bước chân và giờ ngủ của một ngày. Chưa nhập thì hai trường là null.</summary>
public class DailyCheckinResponseDto
{
    public DateOnly Date { get; set; }
    public int? Steps { get; set; }
    public int? SleepMinutes { get; set; }
}
