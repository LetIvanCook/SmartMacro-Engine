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

    /// <summary>
    /// Chuẩn hóa giá trị hồ sơ trước khi so khớp: bỏ khoảng trắng hai đầu và chuyển chữ thường,
    /// để "Male" hay " moderate " được hiểu như giá trị chuẩn.
    /// </summary>
    public static string? NormalizeProfileValue(string? value) => value?.Trim().ToLowerInvariant();
}
