using FluentAssertions;
using SmartMacro.Api.Engines;

namespace SmartMacro.Tests.Engines;

/// <summary>
/// Test cho EnergyCalculator (S3-02): tuổi tròn năm, BMR Mifflin-St Jeor, PAL và TDEE.
/// Số liệu kỳ vọng lấy từ ví dụ hồ sơ A và B ở docs/walkthroughs/2026-12-07_S3-01-step0.md mục 6.
/// Lớp là hàm thuần nên không cần DB hay mock.
/// </summary>
public class EnergyCalculatorTests
{
    private readonly EnergyCalculator _sut = new();

    [Fact]
    public void Bmr_Male_ProfileA_Is1673_75()
    {
        // Nam, 25 tuổi, 70 kg, 175 cm: 700 + 1093,75 − 125 + 5
        _sut.CalculateBmrMifflinStJeor(BiologicalSex.Male, 70m, 175m, 25).Should().Be(1673.75m);
    }

    [Fact]
    public void Bmr_Female_ProfileB_Is1239()
    {
        // Nữ, 30 tuổi, 55 kg, 160 cm: 550 + 1000 − 150 − 161
        _sut.CalculateBmrMifflinStJeor(BiologicalSex.Female, 55m, 160m, 30).Should().Be(1239m);
    }

    [Theory]
    [InlineData("sedentary", "1.40", "2343.25")]
    [InlineData("light", "1.55", "2594.3125")]
    [InlineData("moderate", "1.85", "3096.4375")]
    [InlineData("heavy", "2.20", "3682.25")]
    [InlineData("athlete", "2.40", "4017.00")]
    public void Pal_FiveActivityLevels_MapToDesignValues_AndTdeeIsBmrTimesPal(
        string activityLevel, string expectedPal, string expectedTdee)
    {
        _sut.TryGetPal(activityLevel, out var pal).Should().BeTrue();
        pal.Should().Be(decimal.Parse(expectedPal, System.Globalization.CultureInfo.InvariantCulture));

        _sut.CalculateTdee(1673.75m, pal)
            .Should().Be(decimal.Parse(expectedTdee, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(" Moderate ")]
    [InlineData("MODERATE")]
    public void Pal_IgnoresCaseAndSurroundingSpaces(string activityLevel)
    {
        _sut.TryGetPal(activityLevel, out var pal).Should().BeTrue();
        pal.Should().Be(1.85m);
    }

    [Theory]
    [InlineData("very_active")]
    [InlineData("active")]
    [InlineData("")]
    [InlineData(null)]
    public void Pal_UnknownActivityLevel_ReturnsFalse(string? activityLevel)
    {
        _sut.TryGetPal(activityLevel, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("male", BiologicalSex.Male)]
    [InlineData("female", BiologicalSex.Female)]
    [InlineData(" Female ", BiologicalSex.Female)]
    public void BiologicalSex_KnownValues_AreParsed(string value, BiologicalSex expected)
    {
        _sut.TryParseBiologicalSex(value, out var sex).Should().BeTrue();
        sex.Should().Be(expected);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("m")]
    [InlineData(null)]
    public void BiologicalSex_UnknownValues_ReturnFalse(string? value)
    {
        _sut.TryParseBiologicalSex(value, out _).Should().BeFalse();
    }

    [Theory]
    // Sinh nhật đúng ngày hôm nay: tuổi tăng ngay trong ngày
    [InlineData("2001-12-07", "2026-12-07", 25)]
    // Ngày mai mới sinh nhật: chưa tăng tuổi
    [InlineData("2001-12-08", "2026-12-07", 24)]
    // Sinh nhật hôm qua
    [InlineData("2001-12-06", "2026-12-07", 25)]
    // Biên dưới của khoảng 19–59: hôm trước sinh nhật 19 và đúng sinh nhật 19
    [InlineData("2007-12-08", "2026-12-07", 18)]
    [InlineData("2007-12-07", "2026-12-07", 19)]
    // Biên trên: hôm trước sinh nhật 60 và đúng sinh nhật 60
    [InlineData("1966-12-08", "2026-12-07", 59)]
    [InlineData("1966-12-07", "2026-12-07", 60)]
    // Ngày sinh ở tương lai cho tuổi âm (engine sẽ coi là ngoài khoảng áp dụng)
    [InlineData("2027-12-07", "2026-12-07", -1)]
    public void AgeYears_IsCompletedYearsAtToday(string dateOfBirth, string today, int expected)
    {
        _sut.CalculateAgeYears(DateOnly.Parse(dateOfBirth), DateOnly.Parse(today)).Should().Be(expected);
    }

    [Theory]
    // Người sinh 29/2: năm không nhuận được tính thêm tuổi từ 1/3
    [InlineData("2027-02-28", 22)]
    [InlineData("2027-03-01", 23)]
    // Năm nhuận: tăng tuổi đúng ngày 29/2
    [InlineData("2028-02-28", 23)]
    [InlineData("2028-02-29", 24)]
    public void AgeYears_BornOnFebruary29(string today, int expected)
    {
        _sut.CalculateAgeYears(new DateOnly(2004, 2, 29), DateOnly.Parse(today)).Should().Be(expected);
    }
}
