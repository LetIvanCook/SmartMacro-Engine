namespace SmartMacro.Api.Engines;

/// <summary>
/// Cài đặt <see cref="IEnergyCalculator"/>. Xem docs/decisions/0002-workout-suggestions.md.
/// </summary>
public sealed class EnergyCalculator : IEnergyCalculator
{
    /// <inheritdoc />
    public int CalculateAgeYears(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;

        // Chưa tới ngày sinh nhật trong năm nay thì chưa tăng tuổi.
        // Người sinh 29/2: ở năm không nhuận, today.AddYears(-age) rơi vào 28/2 nên tuổi tăng từ 1/3.
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }

    /// <inheritdoc />
    public bool TryParseBiologicalSex(string? value, out BiologicalSex sex)
    {
        switch (EnergyRuleConstants.NormalizeProfileValue(value))
        {
            case EnergyRuleConstants.SexMale:
                sex = BiologicalSex.Male;
                return true;
            case EnergyRuleConstants.SexFemale:
                sex = BiologicalSex.Female;
                return true;
            default:
                sex = default;
                return false;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Nguồn: Mifflin MD, St Jeor ST, và cộng sự. A new predictive equation for resting energy expenditure
    /// in healthy individuals. Am J Clin Nutr. 1990;51(2):241-247.
    /// REE (kcal/ngày) = 10 × cân nặng (kg) + 6,25 × chiều cao (cm) − 5 × tuổi (năm) + s,
    /// với s = +5 (nam) hoặc −161 (nữ).
    /// </remarks>
    public decimal CalculateBmrMifflinStJeor(BiologicalSex sex, decimal weightKg, decimal heightCm, int ageYears)
    {
        var sexConstant = sex == BiologicalSex.Male ? 5m : -161m;
        return 10m * weightKg + 6.25m * heightCm - 5m * ageYears + sexConstant;
    }

    /// <inheritdoc />
    public bool TryGetPal(string? activityLevel, out decimal pal)
    {
        var key = EnergyRuleConstants.NormalizeProfileValue(activityLevel);
        if (key is not null && EnergyRuleConstants.PalByActivityLevel.TryGetValue(key, out pal))
        {
            return true;
        }

        pal = default;
        return false;
    }

    /// <inheritdoc />
    public decimal CalculateTdee(decimal bmrKcal, decimal pal) => bmrKcal * pal;
}
