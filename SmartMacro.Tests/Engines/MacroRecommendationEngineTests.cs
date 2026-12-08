using FluentAssertions;
using SmartMacro.Api.Engines;

namespace SmartMacro.Tests.Engines;

/// <summary>
/// Test MacroRecommendationEngine (F5, ADR 0007). Mọi số mong đợi được tính tay trong comment:
/// protein = hệ số × kg (trần 35% E); chất béo = 25% E / 9; tinh bột = (E − P_kcal − F_kcal) / 4;
/// gam làm tròn nửa lên; phần trăm tính trên giá trị chưa làm tròn, làm tròn 1 chữ số.
/// </summary>
public class MacroRecommendationEngineTests
{
    private readonly MacroRecommendationEngine _sut = new();

    private static MacroRecommendationInput Input(
        decimal? energy, decimal? weight, string? activity, string? goal, string source = "tdee_rule") =>
        new(energy, source, weight, activity, goal);

    [Fact]
    public void Sedentary_Maintenance_Uses08GPerKg_NoWarning_AddsRdaNote()
    {
        // 60 kg × 0,8 = 48 g → 192 kcal = 10,67% của 1800
        // Chất béo 450 kcal / 9 = 50 g (25%)
        // Tinh bột (1800 − 192 − 450) = 1158 kcal / 4 = 289,5 → 290 g; 64,33% (trong 45–65)
        var r = _sut.Recommend(Input(1800m, 60m, "sedentary", "maintenance"));

        r.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.ProteinGPerKg.Should().Be(0.8m);
        r.ProteinCapped.Should().BeFalse();
        r.ProteinG.Should().Be(48);
        r.FatG.Should().Be(50);
        r.CarbsG.Should().Be(290);
        r.ProteinPercent.Should().Be(10.7m);
        r.FatPercent.Should().Be(25.0m);
        r.CarbsPercent.Should().Be(64.3m);
        r.Warnings.Should().BeEmpty();
        r.Notes.Should().ContainSingle().Which.Should().Be(MacroRecommendationConstants.RdaProteinNote);
        r.Message.Should().BeNull();
    }

    [Fact]
    public void Light_Bulking_CarbsAbove65_AddsWarning()
    {
        // 55 kg × 0,8 = 44 g → 176 kcal = 6,77% của 2600
        // Chất béo 650 kcal / 9 = 72,2 → 72 g
        // Tinh bột (2600 − 176 − 650) = 1774 kcal / 4 = 443,5 → 444 g; 68,23% > 65 → cảnh báo
        var r = _sut.Recommend(Input(2600m, 55m, "light", "bulking"));

        r.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.ProteinGPerKg.Should().Be(0.8m);
        r.ProteinG.Should().Be(44);
        r.FatG.Should().Be(72);
        r.CarbsG.Should().Be(444);
        r.ProteinPercent.Should().Be(6.8m);
        r.CarbsPercent.Should().Be(68.2m);
        r.Warnings.Should().ContainSingle().Which.Should().Contain("68,2%").And.Contain("45–65%");
        r.Notes.Should().Contain(MacroRecommendationConstants.RdaProteinNote);
    }

    [Fact]
    public void Moderate_Maintenance_Uses16GPerKg()
    {
        // 70 kg × 1,6 = 112 g → 448 kcal = 17,92% của 2500
        // Chất béo 625 / 9 = 69,4 → 69 g
        // Tinh bột (2500 − 448 − 625) = 1427 / 4 = 356,75 → 357 g; 57,08%
        var r = _sut.Recommend(Input(2500m, 70m, "moderate", "maintenance"));

        r.ProteinGPerKg.Should().Be(1.6m);
        r.ProteinG.Should().Be(112);
        r.FatG.Should().Be(69);
        r.CarbsG.Should().Be(357);
        r.ProteinPercent.Should().Be(17.9m);
        r.FatPercent.Should().Be(25.0m);
        r.CarbsPercent.Should().Be(57.1m);
        r.Warnings.Should().BeEmpty();
        r.Notes.Should().BeEmpty();
    }

    [Fact]
    public void Heavy_Cutting_Uses20GPerKg()
    {
        // 80 kg × 2,0 = 160 g → 640 kcal = 26,67% của 2400 (dưới trần 35%)
        // Chất béo 600 / 9 = 66,7 → 67 g
        // Tinh bột (2400 − 640 − 600) = 1160 / 4 = 290 g; 48,33%
        var r = _sut.Recommend(Input(2400m, 80m, "heavy", "cutting"));

        r.ProteinGPerKg.Should().Be(2.0m);
        r.ProteinCapped.Should().BeFalse();
        r.ProteinG.Should().Be(160);
        r.FatG.Should().Be(67);
        r.CarbsG.Should().Be(290);
        r.ProteinPercent.Should().Be(26.7m);
        r.CarbsPercent.Should().Be(48.3m);
        r.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Athlete_Bulking_Uses16GPerKg()
    {
        // 75 kg × 1,6 = 120 g → 480 kcal = 13,71% của 3500
        // Chất béo 875 / 9 = 97,2 → 97 g
        // Tinh bột (3500 − 480 − 875) = 2145 / 4 = 536,25 → 536 g; 61,29%
        var r = _sut.Recommend(Input(3500m, 75m, "athlete", "bulking"));

        r.ProteinGPerKg.Should().Be(1.6m);
        r.ProteinG.Should().Be(120);
        r.FatG.Should().Be(97);
        r.CarbsG.Should().Be(536);
        r.ProteinPercent.Should().Be(13.7m);
        r.CarbsPercent.Should().Be(61.3m);
        r.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Athlete_Cutting_ProteinAbove35Percent_IsCappedAt35_AndCarbsBelow45Warns()
    {
        // 100 kg × 2,0 = 200 g → 800 kcal = 40% của 2000 > 35% → hạ xuống 700 kcal / 4 = 175 g
        // Chất béo 500 / 9 = 55,6 → 56 g
        // Tinh bột (2000 − 700 − 500) = 800 / 4 = 200 g; 40% < 45 → cảnh báo
        var r = _sut.Recommend(Input(2000m, 100m, "athlete", "cutting"));

        r.ProteinGPerKg.Should().Be(2.0m);
        r.ProteinCapped.Should().BeTrue();
        r.ProteinG.Should().Be(175);
        r.FatG.Should().Be(56);
        r.CarbsG.Should().Be(200);
        r.ProteinPercent.Should().Be(35.0m);
        r.FatPercent.Should().Be(25.0m);
        r.CarbsPercent.Should().Be(40.0m);
        r.Notes.Should().ContainSingle().Which.Should().Contain("35%");
        r.Warnings.Should().ContainSingle().Which.Should().Contain("40%");
    }

    [Fact]
    public void ProteinExactly35Percent_IsNotCapped()
    {
        // 70 kg × 2,0 = 140 g → 560 kcal = đúng 35% của 1600 → không hạ (chỉ hạ khi > 35%)
        // Chất béo 400 / 9 = 44,4 → 44 g; tinh bột 640 / 4 = 160 g (40% → cảnh báo)
        var r = _sut.Recommend(Input(1600m, 70m, "heavy", "cutting"));

        r.ProteinCapped.Should().BeFalse();
        r.ProteinG.Should().Be(140);
        r.ProteinPercent.Should().Be(35.0m);
        r.FatG.Should().Be(44);
        r.CarbsG.Should().Be(160);
        r.Warnings.Should().ContainSingle();
    }

    [Fact]
    public void Sedentary_Cutting_StillUses08GPerKg()
    {
        // Quy tắc chỉ nâng lên 2,0 g/kg cho moderate trở lên.
        // 60 × 0,8 = 48 g (192 kcal); chất béo 375 / 9 = 41,7 → 42 g; tinh bột 933 / 4 = 233,25 → 233 g (62,2%)
        var r = _sut.Recommend(Input(1500m, 60m, "sedentary", "cutting"));

        r.ProteinGPerKg.Should().Be(0.8m);
        r.ProteinG.Should().Be(48);
        r.FatG.Should().Be(42);
        r.CarbsG.Should().Be(233);
        r.CarbsPercent.Should().Be(62.2m);
    }

    [Fact]
    public void ProfileValues_AreNormalized()
    {
        var r = _sut.Recommend(Input(2400m, 80m, " Heavy ", "CUTTING"));

        r.Status.Should().Be(MacroRecommendationStatuses.Ok);
        r.ProteinGPerKg.Should().Be(2.0m);
    }

    [Fact]
    public void Percentages_SumTo100()
    {
        var r = _sut.Recommend(Input(2500m, 70m, "moderate", "maintenance"));

        (r.ProteinPercent!.Value + r.FatPercent!.Value + r.CarbsPercent!.Value).Should().BeApproximately(100m, 0.15m);
    }

    [Fact]
    public void EnergySource_IsPassedThrough()
    {
        var r = _sut.Recommend(Input(2500m, 70m, "moderate", "maintenance", source: "daily_target"));

        r.EnergyGoalKcal.Should().Be(2500m);
        r.EnergyGoalSource.Should().Be("daily_target");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void MissingWeight_ReturnsInsufficientData_WithoutNumbers(int? weight)
    {
        var r = _sut.Recommend(Input(2000m, weight, "moderate", "maintenance"));

        AssertInsufficient(r);
        r.Message.Should().Be(MacroRecommendationConstants.MissingWeightMessage);
    }

    [Fact]
    public void MissingEnergy_ReturnsInsufficientData_WithReason()
    {
        var r = _sut.Recommend(new MacroRecommendationInput(
            null, null, 70m, "moderate", "maintenance", "Chưa có chiều cao trong số đo cơ thể."));

        AssertInsufficient(r);
        r.Message.Should().StartWith(MacroRecommendationConstants.MissingEnergyMessage)
            .And.Contain("Chưa có chiều cao");
    }

    [Fact]
    public void MissingEnergyAndWeight_ReturnsInsufficientData()
    {
        AssertInsufficient(_sut.Recommend(Input(null, null, "moderate", "maintenance")));
    }

    [Fact]
    public void InvalidActivityLevel_ReturnsInsufficientData()
    {
        var r = _sut.Recommend(Input(2000m, 70m, "string", "maintenance"));

        AssertInsufficient(r);
        r.Message.Should().Be(MacroRecommendationConstants.InvalidActivityMessage);
    }

    [Fact]
    public void Result_AlwaysHasDisclaimerAndSources()
    {
        var ok = _sut.Recommend(Input(2500m, 70m, "moderate", "maintenance"));
        var insufficient = _sut.Recommend(Input(null, null, null, null));

        foreach (var r in new[] { ok, insufficient })
        {
            r.Disclaimer.Should().NotBeNullOrWhiteSpace();
            r.Sources.Should().HaveCount(MacroRecommendationConstants.Sources.Count);
        }
        ok.Sources.Should().Contain(s => s.Contains("10.1186/s12970-017-0177-8"));
    }

    private static void AssertInsufficient(SmartMacro.Api.DTOs.MacroRecommendationResponseDto r)
    {
        r.Status.Should().Be(MacroRecommendationStatuses.InsufficientData);
        r.Message.Should().NotBeNullOrWhiteSpace();
        r.ProteinG.Should().BeNull();
        r.FatG.Should().BeNull();
        r.CarbsG.Should().BeNull();
        r.ProteinPercent.Should().BeNull();
        r.FatPercent.Should().BeNull();
        r.CarbsPercent.Should().BeNull();
        r.EnergyGoalKcal.Should().BeNull();
    }
}
