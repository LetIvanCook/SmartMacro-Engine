namespace SmartMacro.Api.DTOs;

/// <summary>
/// Kết quả GET /api/workout-suggestions/today (theo bản phác S3-01 mục 7, thêm Notes theo quyết định Q2a).
/// Số kcal làm tròn 2 chữ số. Trường null nghĩa là không tính được hoặc không áp dụng.
/// </summary>
public class WorkoutSuggestionResponseDto
{
    /// <summary>Ngày nghiệp vụ, luôn là IAppClock.Today của server.</summary>
    public DateOnly Date { get; set; }

    /// <summary>on_target | surplus | below_target | not_applicable.</summary>
    public string Status { get; set; } = null!;

    public string? NotApplicableReason { get; set; }

    public WorkoutProfileDto Profile { get; set; } = new();

    public decimal? BmrKcal { get; set; }
    public decimal? Pal { get; set; }
    public decimal? TdeeKcal { get; set; }

    /// <summary>Mục tiêu năng lượng hôm nay E.</summary>
    public decimal? EnergyGoalKcal { get; set; }

    /// <summary>daily_target | tdee_rule.</summary>
    public string? EnergyGoalSource { get; set; }

    /// <summary>Tổng KcalSnapshot nhật ký bữa ăn hôm nay (C).</summary>
    public decimal ConsumedKcal { get; set; }

    /// <summary>G = C − E.</summary>
    public decimal? GapKcal { get; set; }

    /// <summary>T = 5% × E.</summary>
    public decimal? ToleranceKcal { get; set; }

    /// <summary>F = max(BMR, 1200 nữ / 1500 nam).</summary>
    public decimal? SafeFloorKcal { get; set; }

    /// <summary>Các phương án thay thế: người dùng chọn một hoạt động.</summary>
    public List<WorkoutActivitySuggestionDto> Suggestions { get; set; } = [];

    /// <summary>
    /// Phần năng lượng dư còn lại của phương án tốt nhất (0 nếu có hoạt động bù đủ trong 60 phút);
    /// null khi không tính bù. Phần còn lại của từng gợi ý = GapKcal − EstimatedKcal khi CappedAtLimit.
    /// </summary>
    public decimal? UncoveredKcal { get; set; }

    /// <summary>Thông điệp thông tin (R3, R4, R6).</summary>
    public List<string> Notes { get; set; } = [];

    /// <summary>Cảnh báo (R1, R5).</summary>
    public List<string> Warnings { get; set; } = [];

    /// <summary>R7: luôn có.</summary>
    public string Disclaimer { get; set; } = null!;

    public List<string> Sources { get; set; } = [];
}

/// <summary>Hồ sơ dùng để tính. Chuỗi trả nguyên giá trị đã lưu của người dùng.</summary>
public class WorkoutProfileDto
{
    public int AgeYears { get; set; }
    public string? BiologicalSex { get; set; }
    public decimal WeightKg { get; set; }
    public decimal? HeightCm { get; set; }
    public string? ActivityLevel { get; set; }
    public string? GoalType { get; set; }
}

/// <summary>Một hoạt động được gợi ý.</summary>
public class WorkoutActivitySuggestionDto
{
    /// <summary>Mã 2024 Adult Compendium.</summary>
    public string ActivityCode { get; set; } = null!;
    public string ActivityName { get; set; } = null!;
    public decimal Met { get; set; }

    /// <summary>Thời lượng (bội số 5 phút, tối đa 60). Null với gợi ý tập sức mạnh (R6).</summary>
    public int? Minutes { get; set; }

    /// <summary>(MET − 1) × kg × giờ. Null với gợi ý tập sức mạnh (R6).</summary>
    public decimal? EstimatedKcal { get; set; }

    /// <summary>true nếu đã chạm trần 60 phút mà chưa bù đủ.</summary>
    public bool CappedAtLimit { get; set; }
}
