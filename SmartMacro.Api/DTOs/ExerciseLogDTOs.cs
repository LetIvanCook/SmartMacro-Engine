namespace SmartMacro.Api.DTOs;

/// <summary>Một hoạt động trong danh mục 2024 Adult Compendium có sẵn (GET /api/exercise-logs/activities).</summary>
public class ExerciseActivityResponseDto
{
    public string CompendiumCode { get; set; } = null!;
    public string NameVi { get; set; } = null!;
    public string DescriptionEn { get; set; } = null!;
    public decimal Met { get; set; }

    /// <summary>"aerobic" (dùng cho Cardio) hoặc "strength" (dùng để ước tính kcal cho Strength).</summary>
    public string Category { get; set; } = null!;
}

/// <summary>Body của POST /api/exercise-logs/cardio.</summary>
public class CreateCardioExerciseRequestDto
{
    /// <summary>Ngày ghi (YYYY-MM-DD). Không gửi thì lấy hôm nay theo giờ Việt Nam.</summary>
    public DateOnly? LogDate { get; set; }

    /// <summary>Mã Compendium thuộc nhóm aerobic trong danh mục có sẵn.</summary>
    public string? CompendiumCode { get; set; }

    /// <summary>Thời lượng (phút), từ 1 đến 600.</summary>
    public int DurationMinutes { get; set; }
}

/// <summary>Một set trong body của POST /api/exercise-logs/strength.</summary>
public class ExerciseSetRequestDto
{
    /// <summary>Số lần lặp, từ 1 đến 100.</summary>
    public int Reps { get; set; }

    /// <summary>Mức tạ (kg), từ 0 đến 500. 0 với bài bodyweight.</summary>
    public decimal WeightKg { get; set; }
}

/// <summary>
/// Body của POST /api/exercise-logs/strength. CompendiumCode và DurationMinutes là tùy chọn,
/// nhưng phải đi cùng nhau: chỉ khi có cả hai mới ước tính kcal.
/// </summary>
public class CreateStrengthExerciseRequestDto
{
    public DateOnly? LogDate { get; set; }

    /// <summary>Tên bài tập (tự nhập hoặc chọn từ gợi ý), tối đa 150 ký tự.</summary>
    public string? ExerciseName { get; set; }

    /// <summary>Từ 1 đến 20 set.</summary>
    public List<ExerciseSetRequestDto>? Sets { get; set; }

    /// <summary>Mã Compendium nhóm strength (02054 hoặc 02022 trong danh mục hiện có), tùy chọn.</summary>
    public string? CompendiumCode { get; set; }

    /// <summary>Thời lượng (phút), từ 1 đến 600, tùy chọn.</summary>
    public int? DurationMinutes { get; set; }
}

/// <summary>Một set đã ghi.</summary>
public class ExerciseSetResponseDto
{
    public int SetNumber { get; set; }
    public int Reps { get; set; }
    public decimal WeightKg { get; set; }
}

/// <summary>Một bài tập đã ghi. Các giá trị MET, cân nặng và kcal là snapshot lúc ghi.</summary>
public class ExerciseLogItemResponseDto
{
    public long ExerciseLogId { get; set; }
    public DateOnly LogDate { get; set; }

    /// <summary>"cardio" hoặc "strength".</summary>
    public string ExerciseType { get; set; } = null!;

    public string? CompendiumCode { get; set; }
    public string ExerciseName { get; set; } = null!;
    public int? DurationMinutes { get; set; }
    public decimal? Met { get; set; }
    public decimal? BodyWeightKg { get; set; }

    /// <summary>kcal ước tính, chỉ để tham khảo. Null khi không ước tính được (xem KcalNote).</summary>
    public decimal? EstimatedKcal { get; set; }

    /// <summary>Lý do không có kcal, null khi đã có kcal.</summary>
    public string? KcalNote { get; set; }

    public List<ExerciseSetResponseDto> Sets { get; set; } = new();

    /// <summary>Thời điểm ghi, UTC (có hậu tố Z trong JSON).</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>Các bài tập trong một ngày và tổng kcal ước tính (chỉ cộng các giá trị khác null).</summary>
public class DailyExerciseLogsResponseDto
{
    public DateOnly Date { get; set; }
    public decimal TotalEstimatedKcal { get; set; }
    public string Disclaimer { get; set; } = null!;
    public List<ExerciseLogItemResponseDto> Items { get; set; } = new();
}

/// <summary>Ước tính kcal trước khi lưu (GET /api/exercise-logs/estimate). Không ghi gì vào DB.</summary>
public class ExerciseKcalEstimateResponseDto
{
    public DateOnly Date { get; set; }
    public string CompendiumCode { get; set; } = null!;
    public string NameVi { get; set; } = null!;
    public decimal Met { get; set; }
    public int DurationMinutes { get; set; }
    public decimal? BodyWeightKg { get; set; }
    public decimal? EstimatedKcal { get; set; }
    public string? KcalNote { get; set; }
    public string Disclaimer { get; set; } = null!;
}
