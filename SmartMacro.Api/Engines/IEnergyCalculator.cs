namespace SmartMacro.Api.Engines;

/// <summary>Giới tính sinh học dùng trong phương trình BMR.</summary>
public enum BiologicalSex
{
    Male,
    Female
}

/// <summary>
/// Tính tuổi, BMR và TDEE. Hàm thuần: không đọc đồng hồ hệ thống, không phụ thuộc EF Core.
/// Ngày "hôm nay" do nơi gọi truyền vào (lấy từ IAppClock.Today).
/// Không làm tròn bên trong; nơi xuất kết quả tự làm tròn.
/// </summary>
public interface IEnergyCalculator
{
    /// <summary>Số năm tròn tính đến <paramref name="today"/>. Ngày sinh ở tương lai cho giá trị âm.</summary>
    int CalculateAgeYears(DateOnly dateOfBirth, DateOnly today);

    /// <summary>Đọc giới tính từ chuỗi hồ sơ (male/female, không phân biệt hoa thường).</summary>
    bool TryParseBiologicalSex(string? value, out BiologicalSex sex);

    /// <summary>BMR (kcal/ngày) theo Mifflin-St Jeor.</summary>
    decimal CalculateBmrMifflinStJeor(BiologicalSex sex, decimal weightKg, decimal heightCm, int ageYears);

    /// <summary>PAL theo activity_level (5 mức đã chốt, không phân biệt hoa thường).</summary>
    bool TryGetPal(string? activityLevel, out decimal pal);

    /// <summary>TDEE = BMR × PAL (kcal/ngày).</summary>
    decimal CalculateTdee(decimal bmrKcal, decimal pal);
}
