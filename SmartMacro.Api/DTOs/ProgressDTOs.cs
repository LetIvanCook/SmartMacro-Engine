namespace SmartMacro.Api.DTOs;

/// <summary>
/// Kết quả GET /api/progress (F1). Một chỉ số (metric) gồm một hoặc nhiều chuỗi (series),
/// mỗi chuỗi có đúng một điểm cho mỗi ngày trong khoảng [From, To] (giờ Việt Nam, tăng dần).
/// Thêm chỉ số mới chỉ cần thêm giá trị Metric và Key mới, không đổi cấu trúc (F1b thêm nước, bước chân, giấc ngủ).
/// </summary>
public class ProgressResponseDto
{
    /// <summary>calories | macros | weight | water | steps | sleep (chữ thường).</summary>
    public string Metric { get; set; } = string.Empty;

    /// <summary>Số ngày của khoảng: 7, 30 hoặc 90.</summary>
    public int Days { get; set; }

    public DateOnly From { get; set; }

    /// <summary>Ngày cuối khoảng = hôm nay theo IAppClock.Today.</summary>
    public DateOnly To { get; set; }

    public List<ProgressSeriesDto> Series { get; set; } = [];
}

/// <summary>Một chuỗi số liệu theo ngày, ví dụ kcal hoặc protein_g.</summary>
public class ProgressSeriesDto
{
    /// <summary>kcal | protein_g | carbs_g | fat_g | weight_kg | water_ml | steps | sleep_hours.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>kcal | g | kg | ml | bước | giờ.</summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>Mục tiêu hiệu lực của ngày cuối khoảng (To), để hiển thị ở tiêu đề. Null nếu không có.</summary>
    public decimal? Target { get; set; }

    public List<ProgressPointDto> Points { get; set; } = [];

    public ProgressSummaryDto Summary { get; set; } = new();
}

/// <summary>Một ngày của chuỗi.</summary>
public class ProgressPointDto
{
    public DateOnly Date { get; set; }

    /// <summary>Giá trị của ngày. Null khi ngày đó không có dữ liệu (không phải 0).</summary>
    public decimal? Value { get; set; }

    /// <summary>
    /// Mục tiêu hiệu lực của ngày: DailyTarget có TargetDate lớn nhất mà ≤ Date.
    /// Null nếu ngày nằm trước mục tiêu đầu tiên, hoặc chỉ số không có mục tiêu (weight, water, steps, sleep).
    /// </summary>
    public decimal? Target { get; set; }
}

/// <summary>
/// Thống kê của chuỗi. Với calories/macros/water/steps, hôm nay (ngày chưa kết thúc) KHÔNG được tính vào
/// các số dưới đây dù vẫn có điểm trong Points; với weight và sleep, hôm nay được tính.
/// </summary>
public class ProgressSummaryDto
{
    /// <summary>Trung bình trên các ngày có dữ liệu được tính. Null nếu không có ngày nào.</summary>
    public decimal? Average { get; set; }

    /// <summary>Số ngày có dữ liệu được tính.</summary>
    public int DaysWithData { get; set; }

    /// <summary>Số ngày có dữ liệu được tính và có mục tiêu hiệu lực (mẫu số của "đạt X/Y ngày").</summary>
    public int DaysWithTarget { get; set; }

    /// <summary>
    /// Số ngày trong DaysWithTarget có |giá trị − mục tiêu| ≤ TolerancePercent% × mục tiêu.
    /// Null khi DaysWithTarget = 0.
    /// </summary>
    public int? DaysWithinTarget { get; set; }

    /// <summary>Sai số cho phép khi so với mục tiêu, tính theo phần trăm của mục tiêu.</summary>
    public decimal TolerancePercent { get; set; }

    /// <summary>True nếu hôm nay không được tính vào thống kê (calories, macros, water, steps).</summary>
    public bool ExcludesToday { get; set; }
}
