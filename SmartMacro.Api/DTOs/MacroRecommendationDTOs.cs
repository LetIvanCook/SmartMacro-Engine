namespace SmartMacro.Api.DTOs;

/// <summary>
/// Kết quả GET /api/nutrition-targets/recommendation (F5, ADR 0007). Chỉ là gợi ý, không ghi vào DB.
/// Khi Status = insufficient_data, mọi trường số macro là null và Message cho biết cần bổ sung gì.
/// </summary>
public class MacroRecommendationResponseDto
{
    /// <summary>ok | insufficient_data.</summary>
    public string Status { get; set; } = null!;

    /// <summary>Hướng dẫn khi chưa đủ dữ liệu; null khi Status = ok.</summary>
    public string? Message { get; set; }

    /// <summary>Mục tiêu năng lượng E đã dùng (kcal/ngày), đúng giá trị của GET /api/workout-suggestions/today.</summary>
    public decimal? EnergyGoalKcal { get; set; }

    /// <summary>daily_target | tdee_rule (nguồn của E).</summary>
    public string? EnergyGoalSource { get; set; }

    public decimal? WeightKg { get; set; }
    public string? ActivityLevel { get; set; }
    public string? GoalType { get; set; }

    /// <summary>Hệ số protein theo quy tắc (g/kg), trước khi áp trần 35% E.</summary>
    public decimal? ProteinGPerKg { get; set; }

    /// <summary>true nếu protein theo hệ số vượt 35% E và đã bị hạ xuống đúng 35% E.</summary>
    public bool ProteinCapped { get; set; }

    /// <summary>Gam làm tròn đến số nguyên.</summary>
    public int? ProteinG { get; set; }
    public int? FatG { get; set; }
    public int? CarbsG { get; set; }

    /// <summary>Phần trăm năng lượng (tính trên giá trị chưa làm tròn gam, làm tròn 1 chữ số).</summary>
    public decimal? ProteinPercent { get; set; }
    public decimal? FatPercent { get; set; }
    public decimal? CarbsPercent { get; set; }

    /// <summary>Thông tin thêm (ví dụ: mức 0,8 g/kg là mức tối thiểu; protein đã bị hạ trần).</summary>
    public List<string> Notes { get; set; } = [];

    /// <summary>Cảnh báo (tinh bột ngoài 45–65% E). Không chặn việc dùng đề xuất.</summary>
    public List<string> Warnings { get; set; } = [];

    public string Disclaimer { get; set; } = null!;

    public List<string> Sources { get; set; } = [];
}
