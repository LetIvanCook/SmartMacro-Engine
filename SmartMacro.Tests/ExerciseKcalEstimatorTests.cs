using FluentAssertions;
using SmartMacro.Api.Engines;

namespace SmartMacro.Tests;

/// <summary>
/// Test cho ExerciseKcalEstimator (F3, ADR 0006): kcal = (MET − 1) × kg × phút / 60, làm tròn 2 chữ số.
/// Các số dưới đây là ví dụ tính tay để kiểm công thức, không phải số liệu đo.
/// </summary>
public class ExerciseKcalEstimatorTests
{
    [Theory]
    // (7,5 − 1) × 60 × 30/60 = 195
    [InlineData(7.5, 60, 30, 195.00)]
    // (3,8 − 1) × 70 × 45/60 = 147
    [InlineData(3.8, 70, 45, 147.00)]
    // (5,8 − 1) × 63,25 × 17/60 = 86,02
    [InlineData(5.8, 63.25, 17, 86.02)]
    // (11 − 1) × 55,55 × 7/60 = 64,8083… → 64,81
    [InlineData(11.0, 55.55, 7, 64.81)]
    // Trường hợp lớn nhất: (11 − 1) × 300 × 600/60 = 30000
    [InlineData(11.0, 300, 600, 30000.00)]
    public void Estimate_UsesNetMetFormula(double met, double kg, int minutes, double expected)
    {
        var result = ExerciseKcalEstimator.Estimate((decimal)met, (decimal)kg, minutes);

        result.Should().Be((decimal)expected);
    }

    [Fact]
    public void Estimate_RoundsMidpointAwayFromZero()
    {
        // (2 − 1) × 1,5 × 1/60 = 0,025 → 0,03
        ExerciseKcalEstimator.Estimate(2m, 1.5m, 1).Should().Be(0.03m);
    }

    [Fact]
    public void Estimate_MetOfOne_GivesZero()
    {
        ExerciseKcalEstimator.Estimate(1m, 70m, 60).Should().Be(0m);
    }
}
