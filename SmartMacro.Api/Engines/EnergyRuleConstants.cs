namespace SmartMacro.Api.Engines;

/// <summary>
/// Hằng số dùng cho tính năng lượng và gợi ý bài tập (S3). Mỗi nhóm ghi rõ nguồn hoặc ghi rõ là
/// lựa chọn thiết kế. Xem docs/decisions/0002-workout-suggestions.md.
/// </summary>
public static class EnergyRuleConstants
{
    // ── Giới tính sinh học (tập giá trị đã chốt, khớp RegisterPage của frontend) ──
    public const string SexMale = "male";
    public const string SexFemale = "female";

    // ── Hệ số hoạt động thể lực PAL (TDEE = BMR × PAL) ──────────────────────────
    // Nguồn khoảng giá trị: FAO/WHO/UNU. Human energy requirements. FAO Food and Nutrition Technical
    // Report Series 1, Rome 2004, chương 5, Bảng 5.3 (https://www.fao.org/4/y5686e/y5686e07.htm):
    //   "Sedentary or light activity lifestyle" 1.40–1.69;
    //   "Active or moderately active" 1.70–1.99;
    //   "Vigorous or vigorously active" 2.00–2.40 (PAL > 2.40 khó duy trì lâu dài).
    // Năm số dưới đây là LỰA CHỌN THIẾT KẾ của dự án (chủ dự án duyệt ở S3-02), nằm trong các khoảng trên;
    // FAO không ánh xạ trực tiếp 5 mức của frontend. Lưu ý: FAO tính BMR bằng phương trình Schofield,
    // dự án dùng Mifflin-St Jeor (giới hạn đã ghi trong ADR 0002).
    public const decimal PalSedentary = 1.40m; // cận dưới nhóm 1.40–1.69
    public const decimal PalLight = 1.55m;     // gần giữa nhóm 1.40–1.69
    public const decimal PalModerate = 1.85m;  // gần giữa nhóm 1.70–1.99
    public const decimal PalHeavy = 2.20m;     // giữa nhóm 2.00–2.40
    public const decimal PalAthlete = 2.40m;   // cận trên nhóm 2.00–2.40

    /// <summary>Ánh xạ activity_level (đã chuẩn hóa) sang PAL. Giá trị ngoài bảng là không hợp lệ.</summary>
    public static readonly IReadOnlyDictionary<string, decimal> PalByActivityLevel = new Dictionary<string, decimal>
    {
        ["sedentary"] = PalSedentary,
        ["light"] = PalLight,
        ["moderate"] = PalModerate,
        ["heavy"] = PalHeavy,
        ["athlete"] = PalAthlete,
    };

    // ── Mục tiêu (goal_type, tập giá trị đã chốt, khớp RegisterPage của frontend) ──
    public const string GoalCutting = "cutting";
    public const string GoalMaintenance = "maintenance";
    public const string GoalBulking = "bulking";

    public static readonly IReadOnlySet<string> GoalTypes = new HashSet<string>
    {
        GoalCutting,
        GoalMaintenance,
        GoalBulking,
    };

    // ── Phạm vi tuổi áp dụng gợi ý bài tập ─────────────────────────────────────
    // 2024 Adult Compendium "tailored for adults 19–59 years of age" (người từ 60 tuổi có Older Adult
    // Compendium riêng). Ngoài khoảng này: not_applicable nhưng vẫn trả BMR/TDEE.
    public const int MinAgeYears = 19;
    public const int MaxAgeYears = 59;

    // ── Ngưỡng an toàn F và mức thâm hụt khi cutting ────────────────────────────
    // Nguồn (chủ dự án đã đọc trực tiếp): Hướng dẫn 2013 AHA/ACC/TOS về quản lý thừa cân và béo phì ở
    // người lớn, Circulation 129(25 Suppl 2):S102-S138, doi:10.1161/01.cir.0000437739.71477.ee,
    // Bảng 4, khuyến nghị 3a: chế độ giảm cân 1200–1500 kcal/ngày (nữ), 1500–1800 kcal/ngày (nam),
    // hoặc thâm hụt 500 hay 750 kcal/ngày; dưới 800 kcal/ngày chỉ khi có giám sát y tế.
    // F = max(BMR, cận dưới theo giới) chỉ dùng làm NGƯỠNG CẢNH BÁO; đây là cận dưới của chế độ giảm cân,
    // không phải "mức tối thiểu sinh lý".
    public const decimal SafeFloorFemaleKcal = 1200m;
    public const decimal SafeFloorMaleKcal = 1500m;

    /// <summary>E = TDEE − 500 khi goal = cutting và không có DailyTarget (mức 500 trong khuyến nghị 3a).</summary>
    public const decimal CuttingDeficitKcal = 500m;

    // ── Ngưỡng đạt T = 5% × E ───────────────────────────────────────────────────
    // Lựa chọn thiết kế, khớp biên ±5% mà MacroOptimizationEngine dùng cho macro.
    public const decimal ToleranceFraction = 0.05m;

    // ── MET ─────────────────────────────────────────────────────────────────────
    // 1 MET ≈ 1 kcal/kg/giờ lúc ngồi yên (định nghĩa trong 2024 Adult Compendium). Năng lượng tập thêm
    // dùng MET thuần (MET − 1) × kg × giờ, vì BMR × PAL đã gồm phần năng lượng lúc nghỉ; đây là suy luận
    // thiết kế từ định nghĩa MET (S3-01 Q7), không phải công thức trích từ nguồn.
    public const decimal RestingMet = 1m;

    // Nguồn: WHO 2020 guidelines on physical activity and sedentary behaviour (Br J Sports Med 2020,
    // PMC7719906), mục Glossary: cường độ vừa = 3 đến < 6 MET; cường độ mạnh = 6.0 MET trở lên.
    // sedentary/light chỉ được gợi ý hoạt động có MET < 6, tức không gợi ý hoạt động cường độ mạnh.
    public const decimal VigorousIntensityMinMet = 6.0m;

    // ── Thời lượng và số gợi ý (lựa chọn thiết kế, S3-01 Q9) ────────────────────
    public const int MaxMinutesPerActivityPerDay = 60;
    public const int MinutesRoundingStep = 5;
    public const int MaxSuggestions = 3;

    // ── Văn bản trả về ──────────────────────────────────────────────────────────

    /// <summary>R7: luôn hiển thị.</summary>
    public const string Disclaimer =
        "Gợi ý chỉ mang tính tham khảo, dựa trên công thức ước tính cho người khỏe mạnh; không thay thế tư vấn " +
        "của bác sĩ hay chuyên gia dinh dưỡng. Ngừng tập và hỏi ý kiến chuyên môn nếu có bệnh lý, đang mang thai " +
        "hoặc thấy khó chịu khi tập.";

    /// <summary>R4: khuyến nghị hằng tuần của WHO 2020 cho người trưởng thành.</summary>
    public const string WhoWeeklyGuidelineNote =
        "Lượng ăn hôm nay đang trong ngưỡng mục tiêu. Khuyến nghị WHO 2020 cho người trưởng thành: " +
        "150–300 phút/tuần hoạt động aerobic cường độ vừa, hoặc 75–150 phút cường độ mạnh, hoặc kết hợp tương đương; " +
        "tập tăng sức mạnh cơ ở cường độ vừa trở lên, từ 2 ngày/tuần.";

    /// <summary>R6: mục tiêu bulking.</summary>
    public const string BulkingStrengthNote =
        "Mục tiêu tăng cân: không gợi ý tập để đốt phần năng lượng dư. Nên tập tăng sức mạnh cơ ở cường độ vừa " +
        "trở lên, từ 2 ngày/tuần (WHO 2020); ứng dụng không ước tính thời lượng hay kcal cho phần này.";

    /// <summary>Nguồn của các công thức và số liệu, trả kèm mọi kết quả.</summary>
    public static readonly IReadOnlyList<string> Sources =
    [
        "BMR: Mifflin MD, St Jeor ST, và cộng sự. A new predictive equation for resting energy expenditure in healthy individuals. Am J Clin Nutr. 1990;51(2):241-247.",
        "PAL: FAO/WHO/UNU. Human energy requirements. FAO Food and Nutrition Technical Report Series 1, Rome 2004, Bảng 5.3 (5 mức PAL là lựa chọn thiết kế trong các khoảng của bảng).",
        "MET: Herrmann SD và cộng sự. 2024 Adult Compendium of Physical Activities. J Sport Health Sci. 2024;13(1):6-12. doi:10.1016/j.jshs.2023.10.010. https://pacompendium.com/",
        "Ngưỡng an toàn và thâm hụt 500 kcal: Hướng dẫn 2013 AHA/ACC/TOS, Circulation 129(25 Suppl 2):S102-S138, doi:10.1161/01.cir.0000437739.71477.ee, Bảng 4, khuyến nghị 3a.",
        "Cường độ và mức vận động khuyến nghị: WHO 2020 guidelines on physical activity and sedentary behaviour (Br J Sports Med 2020, PMC7719906).",
    ];

    /// <summary>
    /// Chuẩn hóa giá trị hồ sơ trước khi so khớp: bỏ khoảng trắng hai đầu và chuyển chữ thường,
    /// để "Male" hay " moderate " được hiểu như giá trị chuẩn.
    /// </summary>
    public static string? NormalizeProfileValue(string? value) => value?.Trim().ToLowerInvariant();
}
