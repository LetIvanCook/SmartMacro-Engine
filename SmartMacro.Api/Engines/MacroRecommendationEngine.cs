using SmartMacro.Api.DTOs;

namespace SmartMacro.Api.Engines;

/// <summary>
/// Hằng số của đề xuất macro (F5). Các con số do chủ dự án đã xác minh nguồn; KHÔNG tự đổi.
/// Xem docs/decisions/0007-macro-recommendation.md.
/// </summary>
public static class MacroRecommendationConstants
{
    // ── Protein theo cân nặng (g/kg/ngày) ───────────────────────────────────────
    // 0,8 g/kg: mức RDA protein cho người trưởng thành của IOM (Institute of Medicine, Dietary Reference
    // Intakes for Energy, Carbohydrate, Fiber, Fat, Fatty Acids, Cholesterol, Protein, and Amino Acids).
    // Áp dụng cho activity_level sedentary, light.
    public const decimal ProteinRdaGPerKg = 0.8m;

    // 1,6 và 2,0 g/kg: nằm trong khoảng 1,4–2,0 g/kg/ngày cho người tập luyện của ISSN Position Stand:
    // Jäger R và cộng sự. International Society of Sports Nutrition Position Stand: protein and exercise.
    // J Int Soc Sports Nutr. 2017;14:20. doi:10.1186/s12970-017-0177-8.
    // Chọn 1,6 (moderate, heavy, athlete) và 2,0 (riêng khi goal = cutting) là LỰA CHỌN THIẾT KẾ.
    public const decimal ProteinActiveGPerKg = 1.6m;
    public const decimal ProteinActiveCuttingGPerKg = 2.0m;

    /// <summary>activity_level dùng mức 0,8 g/kg. Các mức hợp lệ còn lại dùng 1,6 hoặc 2,0 g/kg.</summary>
    public static readonly IReadOnlySet<string> RdaActivityLevels = new HashSet<string> { "sedentary", "light" };

    // ── Tỷ lệ năng lượng ────────────────────────────────────────────────────────
    // Chất béo = 25% E: mức tối đa theo khuyến nghị của Bộ Y tế cho người Việt Nam (chủ dự án đã xác minh),
    // nằm trong AMDR 20–35% của IOM.
    public const decimal FatEnergyFraction = 0.25m;

    // AMDR của IOM (cùng tài liệu DRI ở trên): protein 10–35%, chất béo 20–35%, carbohydrate 45–65% năng lượng.
    // Chỉ dùng: trần protein 35% (hạ xuống đúng 35% nếu vượt) và khoảng carbohydrate 45–65% (chỉ cảnh báo).
    public const decimal ProteinMaxEnergyFraction = 0.35m;
    public const decimal CarbsMinPercent = 45m;
    public const decimal CarbsMaxPercent = 65m;

    // ── Hệ số năng lượng (kcal/g): protein 4, chất béo 9, carbohydrate 4 ──────────
    public const decimal KcalPerGramProtein = 4m;
    public const decimal KcalPerGramFat = 9m;
    public const decimal KcalPerGramCarbs = 4m;

    // ── Văn bản ─────────────────────────────────────────────────────────────────
    public const string RdaProteinNote =
        "Mức 0,8 g/kg là mức khuyến nghị tối thiểu cho người trưởng thành; nếu bạn tập luyện thường xuyên, hãy cập nhật mức vận động.";

    public const string MissingWeightMessage =
        "Chưa có cân nặng. Hãy nhập cân nặng và chiều cao ở mục \"Gợi ý tập luyện\" trên trang chính để nhận đề xuất.";

    public const string MissingEnergyMessage =
        "Chưa tính được mục tiêu năng lượng hôm nay. Hãy bổ sung chiều cao và kiểm tra hồ sơ (giới tính, mức vận động, mục tiêu), hoặc đặt mục tiêu năng lượng cho hôm nay.";

    public const string InvalidActivityMessage =
        "Mức vận động trong hồ sơ không thuộc tập sedentary/light/moderate/heavy/athlete; hãy cập nhật hồ sơ.";

    public const string Disclaimer =
        "Đề xuất chỉ mang tính tham khảo cho người trưởng thành khỏe mạnh, không thay thế tư vấn của bác sĩ hay chuyên gia dinh dưỡng. " +
        "Người có bệnh lý (đặc biệt bệnh thận) hoặc đang mang thai nên hỏi ý kiến chuyên môn trước khi thay đổi chế độ ăn.";

    public static readonly IReadOnlyList<string> Sources =
    [
        "Protein 0,8 g/kg và AMDR (protein 10–35%, chất béo 20–35%, carbohydrate 45–65% năng lượng): Institute of Medicine. Dietary Reference Intakes for Energy, Carbohydrate, Fiber, Fat, Fatty Acids, Cholesterol, Protein, and Amino Acids. National Academies Press.",
        "Protein 1,6 và 2,0 g/kg (trong khoảng 1,4–2,0 g/kg): Jäger R và cộng sự. International Society of Sports Nutrition Position Stand: protein and exercise. J Int Soc Sports Nutr. 2017;14:20. doi:10.1186/s12970-017-0177-8.",
        "Chất béo 25% năng lượng: mức tối đa theo khuyến nghị của Bộ Y tế cho người Việt Nam.",
        "Mục tiêu năng lượng E: lấy từ GET /api/workout-suggestions/today (xem ADR 0002).",
    ];
}

/// <summary>
/// Đề xuất macro (F5, ADR 0007):
/// protein = hệ số × cân nặng (hạ xuống đúng 35% E nếu vượt); chất béo = 25% E / 9;
/// tinh bột = phần năng lượng còn lại / 4. Phần trăm tính trên giá trị chưa làm tròn;
/// gam làm tròn đến số nguyên (làm tròn nửa lên).
/// </summary>
public sealed class MacroRecommendationEngine : IMacroRecommendationEngine
{
    public MacroRecommendationResponseDto Recommend(MacroRecommendationInput input)
    {
        var activity = EnergyRuleConstants.NormalizeProfileValue(input.ActivityLevel);
        var goal = EnergyRuleConstants.NormalizeProfileValue(input.GoalType);

        var result = new MacroRecommendationResponseDto
        {
            WeightKg = input.WeightKg,
            ActivityLevel = input.ActivityLevel,
            GoalType = input.GoalType,
            Disclaimer = MacroRecommendationConstants.Disclaimer,
            Sources = MacroRecommendationConstants.Sources.ToList()
        };

        // ── Thiếu dữ liệu: không trả con số ──
        if (input.WeightKg is not { } weight || weight <= 0m)
            return Insufficient(result, MacroRecommendationConstants.MissingWeightMessage);

        if (input.EnergyGoalKcal is not { } energy || energy <= 0m)
        {
            var message = string.IsNullOrWhiteSpace(input.EnergyUnavailableReason)
                ? MacroRecommendationConstants.MissingEnergyMessage
                : $"{MacroRecommendationConstants.MissingEnergyMessage} Chi tiết: {input.EnergyUnavailableReason}";
            return Insufficient(result, message);
        }

        if (activity is null || !EnergyRuleConstants.PalByActivityLevel.ContainsKey(activity))
            return Insufficient(result, MacroRecommendationConstants.InvalidActivityMessage);

        // ── Protein ──
        var isRdaLevel = MacroRecommendationConstants.RdaActivityLevels.Contains(activity);
        var gPerKg = isRdaLevel
            ? MacroRecommendationConstants.ProteinRdaGPerKg
            : goal == EnergyRuleConstants.GoalCutting
                ? MacroRecommendationConstants.ProteinActiveCuttingGPerKg
                : MacroRecommendationConstants.ProteinActiveGPerKg;

        var proteinKcal = gPerKg * weight * MacroRecommendationConstants.KcalPerGramProtein;
        var proteinCapKcal = MacroRecommendationConstants.ProteinMaxEnergyFraction * energy;
        var capped = proteinKcal > proteinCapKcal;
        if (capped)
            proteinKcal = proteinCapKcal;

        // ── Chất béo và tinh bột ──
        var fatKcal = MacroRecommendationConstants.FatEnergyFraction * energy;
        var carbsKcal = energy - proteinKcal - fatKcal;

        var proteinPercent = proteinKcal / energy * 100m;
        var fatPercent = fatKcal / energy * 100m;
        var carbsPercent = carbsKcal / energy * 100m;

        result.Status = MacroRecommendationStatuses.Ok;
        result.EnergyGoalKcal = energy;
        result.EnergyGoalSource = input.EnergyGoalSource;
        result.ProteinGPerKg = gPerKg;
        result.ProteinCapped = capped;
        result.ProteinG = RoundToInt(proteinKcal / MacroRecommendationConstants.KcalPerGramProtein);
        result.FatG = RoundToInt(fatKcal / MacroRecommendationConstants.KcalPerGramFat);
        result.CarbsG = RoundToInt(carbsKcal / MacroRecommendationConstants.KcalPerGramCarbs);
        result.ProteinPercent = Round1(proteinPercent);
        result.FatPercent = Round1(fatPercent);
        result.CarbsPercent = Round1(carbsPercent);

        if (isRdaLevel)
            result.Notes.Add(MacroRecommendationConstants.RdaProteinNote);

        if (capped)
            result.Notes.Add(
                $"Protein theo mức {Format(gPerKg)} g/kg vượt 35% năng lượng nên đã được hạ xuống đúng 35% (cận trên AMDR của IOM).");

        if (carbsPercent < MacroRecommendationConstants.CarbsMinPercent ||
            carbsPercent > MacroRecommendationConstants.CarbsMaxPercent)
        {
            result.Warnings.Add(
                $"Tinh bột chiếm {Format(Round1(carbsPercent))}% năng lượng, nằm ngoài khoảng 45–65% (AMDR của IOM). " +
                "Đây chỉ là cảnh báo; bạn vẫn có thể dùng đề xuất hoặc tự điều chỉnh.");
        }

        return result;
    }

    private static MacroRecommendationResponseDto Insufficient(MacroRecommendationResponseDto result, string message)
    {
        result.Status = MacroRecommendationStatuses.InsufficientData;
        result.Message = message;
        return result;
    }

    private static int RoundToInt(decimal value) => (int)Math.Round(value, 0, MidpointRounding.AwayFromZero);

    private static decimal Round1(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) =>
        value.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
}
