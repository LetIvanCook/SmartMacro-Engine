using FluentAssertions;
using SmartMacro.Api.Data;
using SmartMacro.Api.Engines;

namespace SmartMacro.Tests.Engines;

/// <summary>
/// Test luật gợi ý R0–R7 (S3-02). Engine là hàm thuần nên chỉ cần dữ liệu đầu vào.
/// Hồ sơ A, B, C lấy từ ví dụ số ở docs/walkthroughs/2026-12-07_S3-01-step0.md mục 6; "hôm nay" cố định 2026-12-07.
/// Các hoạt động "TEST-..." là dữ liệu giả CHỈ dùng trong test để kiểm tra phép tính (giống M minh họa
/// trong walkthrough), không phải MET của hoạt động thật.
/// </summary>
public class WorkoutSuggestionEngineTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly IReadOnlyList<ExerciseActivity> RealActivities = Compendium2024Data.Load().Activities;

    private readonly WorkoutSuggestionEngine _sut = new(new EnergyCalculator());

    // Hồ sơ A: nam, 25 tuổi, 70 kg, 175 cm, moderate, cutting, không có DailyTarget, đã ăn 2900 kcal
    private static WorkoutSuggestionInput ProfileA(
        decimal consumedKcal = 2900m,
        decimal? dailyTargetKcal = null,
        decimal? heightCm = 175m,
        string? sex = "male",
        string? activityLevel = "moderate",
        string? goalType = "cutting",
        DateOnly? dateOfBirth = null,
        decimal weightKg = 70m,
        IReadOnlyList<ExerciseActivity>? activities = null)
        => new(Today, dateOfBirth ?? new DateOnly(2001, 6, 15), sex, activityLevel, goalType,
               weightKg, heightCm, dailyTargetKcal, consumedKcal, activities ?? RealActivities);

    // Hồ sơ B: nữ, 30 tuổi, 55 kg, 160 cm, sedentary, maintenance, không có DailyTarget
    private static WorkoutSuggestionInput ProfileB(decimal consumedKcal)
        => new(Today, new DateOnly(1996, 6, 15), "female", "sedentary", "maintenance",
               55m, 160m, null, consumedKcal, RealActivities);

    // Hồ sơ C: nam, 22 tuổi, 60 kg, 170 cm, light, bulking, DailyTarget 2800 kcal
    private static WorkoutSuggestionInput ProfileC(decimal consumedKcal)
        => new(Today, new DateOnly(2004, 3, 10), "male", "light", "bulking",
               60m, 170m, 2800m, consumedKcal, RealActivities);

    private static ExerciseActivity TestActivity(string code, decimal met, string category = ExerciseCategories.Aerobic)
        => new(code, "TEST ONLY", $"Hoạt động thử MET {met}", met, category, "test");

    // ── Ví dụ số hồ sơ A ────────────────────────────────────────────────────────

    [Fact]
    public void ProfileA_MatchesTheWorkedExample()
    {
        var result = _sut.Evaluate(ProfileA());

        result.Date.Should().Be(Today);
        result.Profile.AgeYears.Should().Be(25);
        result.BmrKcal.Should().Be(1673.75m);
        result.Pal.Should().Be(1.85m);
        result.TdeeKcal.Should().Be(3096.44m);
        result.EnergyGoalKcal.Should().Be(2596.44m);
        result.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
        result.ConsumedKcal.Should().Be(2900m);
        result.GapKcal.Should().Be(303.56m);
        result.ToleranceKcal.Should().Be(129.82m);
        result.SafeFloorKcal.Should().Be(1673.75m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Surplus_SuggestsGentlestActivitiesThatFullyCoverTheGap()
    {
        // G = 303,56. Hoạt động MET thấp nhất mà vẫn bù đủ trong 60 phút được ưu tiên (Q1a).
        var result = _sut.Evaluate(ProfileA());

        result.Suggestions.Select(s => s.ActivityCode).Should().Equal("15030", "17220", "18240");
        result.Suggestions.Select(s => s.Minutes).Should().Equal(60, 60, 55);
        result.Suggestions.Select(s => s.EstimatedKcal).Should().Equal(315m, 315m, 308m);
        result.Suggestions.Should().OnlyContain(s => !s.CappedAtLimit);
        result.UncoveredKcal.Should().Be(0m);
    }

    [Fact]
    public void Surplus_FewerThanThreeFullCover_FillsWithHighestMetCappedAt60()
    {
        // DailyTarget 2500, đã ăn 3100: G = 600. Chỉ nhảy dây (11 MET) bù đủ trong 60 phút.
        var result = _sut.Evaluate(ProfileA(consumedKcal: 3100m, dailyTargetKcal: 2500m));

        result.Suggestions.Select(s => s.ActivityCode).Should().Equal("02068", "12030", "01030");
        result.Suggestions.Select(s => s.Minutes).Should().Equal(55, 60, 60);
        result.Suggestions.Select(s => s.EstimatedKcal).Should().Equal(641.67m, 525m, 490m);
        result.Suggestions.Select(s => s.CappedAtLimit).Should().Equal(false, true, true);
        result.UncoveredKcal.Should().Be(0m, "phương án tốt nhất (nhảy dây) đã bù đủ");
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Surplus_NoActivityCoversWithin60Minutes_CapsAndReportsUncovered()
    {
        // M = 4 (minh họa): (4 − 1) × 70 = 210 kcal/giờ, cần 86,7 phút > 60.
        var result = _sut.Evaluate(ProfileA(activities: [TestActivity("TEST-4", 4m)]));

        var suggestion = result.Suggestions.Should().ContainSingle().Subject;
        suggestion.Minutes.Should().Be(60);
        suggestion.EstimatedKcal.Should().Be(210m);
        suggestion.CappedAtLimit.Should().BeTrue();
        result.UncoveredKcal.Should().Be(93.56m);
        result.Warnings.Should().ContainSingle(w => w.Contains("93.56") && w.Contains("60 phút"));
    }

    [Theory]
    // M = 6: 350 kcal/giờ, 52,04 phút làm tròn lên 55 phút
    [InlineData("6", 55, "320.83")]
    // M = 8: 490 kcal/giờ, 37,17 phút làm tròn lên 40 phút
    [InlineData("8", 40, "326.67")]
    public void Minutes_AreRoundedUpToMultipleOf5(string met, int expectedMinutes, string expectedKcal)
    {
        var result = _sut.Evaluate(ProfileA(activities: [TestActivity("TEST", Dec(met))]));

        var suggestion = result.Suggestions.Should().ContainSingle().Subject;
        suggestion.Minutes.Should().Be(expectedMinutes);
        suggestion.EstimatedKcal.Should().Be(Dec(expectedKcal));
        suggestion.CappedAtLimit.Should().BeFalse();
    }

    [Fact]
    public void Minutes_ExactMultipleOf5_IsNotRoundedFurther()
    {
        // DailyTarget 2000, đã ăn 2245: G = 245 = 490 kcal/giờ × 30 phút đúng
        var result = _sut.Evaluate(ProfileA(consumedKcal: 2245m, dailyTargetKcal: 2000m,
            activities: [TestActivity("TEST-8", 8m)]));

        var suggestion = result.Suggestions.Should().ContainSingle().Subject;
        suggestion.Minutes.Should().Be(30);
        suggestion.EstimatedKcal.Should().Be(245m);
    }

    // ── R5: sedentary/light chỉ gợi ý MET < 6 ──────────────────────────────────

    [Theory]
    [InlineData("sedentary")]
    [InlineData("light")]
    public void SedentaryOrLight_ExcludesActivitiesAt6MetOrAbove(string activityLevel)
    {
        var result = _sut.Evaluate(ProfileA(activityLevel: activityLevel,
            activities: [TestActivity("TEST-6", 6.0m), TestActivity("TEST-599", 5.99m)]));

        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
        result.Suggestions.Should().ContainSingle().Which.ActivityCode.Should().Be("TEST-599");
    }

    [Fact]
    public void ProfileB2_Sedentary_RealData_OnlyMetBelow6_AllCapped()
    {
        // Hồ sơ B ngày B2: đã ăn 2000, G = 265,4. Không hoạt động MET < 6 nào bù đủ trong 60 phút.
        var result = _sut.Evaluate(ProfileB(2000m));

        result.BmrKcal.Should().Be(1239m);
        result.TdeeKcal.Should().Be(1734.6m);
        result.GapKcal.Should().Be(265.4m);
        result.Suggestions.Should().OnlyContain(s => s.Met < 6m && s.CappedAtLimit && s.Minutes == 60);
        result.Suggestions.Select(s => s.ActivityCode).Should().Equal("18240", "15030", "17220");
        result.UncoveredKcal.Should().Be(1.4m);
    }

    // ── R3, R4: dưới mục tiêu và đạt mục tiêu ──────────────────────────────────

    [Fact]
    public void ProfileB1_BelowTarget_NoSuggestions_NoteShowsRemaining()
    {
        var result = _sut.Evaluate(ProfileB(1100m));

        result.Status.Should().Be(WorkoutSuggestionStatuses.BelowTarget);
        result.GapKcal.Should().Be(-634.6m);
        result.Suggestions.Should().BeEmpty();
        result.UncoveredKcal.Should().BeNull();
        result.Notes.Should().Contain(n => n.Contains("634.6"));
    }

    [Theory]
    // DailyTarget 2000 nên T = 100
    [InlineData("2100", WorkoutSuggestionStatuses.OnTarget)]
    [InlineData("2100.01", WorkoutSuggestionStatuses.Surplus)]
    [InlineData("1900", WorkoutSuggestionStatuses.OnTarget)]
    [InlineData("1899.99", WorkoutSuggestionStatuses.BelowTarget)]
    public void Status_UsesFivePercentToleranceInclusive(string consumedKcal, string expectedStatus)
    {
        var result = _sut.Evaluate(ProfileA(consumedKcal: Dec(consumedKcal), dailyTargetKcal: 2000m));

        result.ToleranceKcal.Should().Be(100m);
        result.Status.Should().Be(expectedStatus);
    }

    [Fact]
    public void OnTarget_NoSuggestions_RemindsWhoWeeklyGuideline()
    {
        var result = _sut.Evaluate(ProfileA(consumedKcal: 2000m, dailyTargetKcal: 2000m));

        result.Status.Should().Be(WorkoutSuggestionStatuses.OnTarget);
        result.Suggestions.Should().BeEmpty();
        result.UncoveredKcal.Should().BeNull();
        result.Notes.Should().Contain(n => n.Contains("150–300") && n.Contains("WHO"));
    }

    // ── R6: bulking ────────────────────────────────────────────────────────────

    [Fact]
    public void ProfileC_Bulking_BelowTarget_SuggestsStrengthOnly_WithoutMinutesOrKcal()
    {
        var result = _sut.Evaluate(ProfileC(2300m));

        result.BmrKcal.Should().Be(1557.5m);
        result.TdeeKcal.Should().Be(2414.13m);
        result.EnergyGoalKcal.Should().Be(2800m);
        result.EnergyGoalSource.Should().Be(EnergyGoalSources.DailyTarget);
        result.ToleranceKcal.Should().Be(140m);
        result.GapKcal.Should().Be(-500m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.BelowTarget);

        result.Suggestions.Select(s => s.ActivityCode).Should().Equal("02022", "02054");
        result.Suggestions.Should().OnlyContain(s => s.Minutes == null && s.EstimatedKcal == null && !s.CappedAtLimit);
        result.UncoveredKcal.Should().BeNull();
    }

    [Fact]
    public void Bulking_Surplus_NeverSuggestsBurningTheSurplus()
    {
        var result = _sut.Evaluate(ProfileC(3500m));

        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
        result.Suggestions.Should().OnlyContain(s => s.Minutes == null && s.EstimatedKcal == null);
        result.Suggestions.Select(s => s.ActivityCode).Should().Equal("02022", "02054");
        result.UncoveredKcal.Should().BeNull();
    }

    // ── R1: mục tiêu dưới ngưỡng an toàn ────────────────────────────────────────

    [Fact]
    public void EnergyGoalBelowSafeFloor_WarnsAndSuggestsNothing()
    {
        // DailyTarget 1600 < F = max(1673,75; 1500)
        var result = _sut.Evaluate(ProfileA(dailyTargetKcal: 1600m));

        result.SafeFloorKcal.Should().Be(1673.75m);
        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
        result.Suggestions.Should().BeEmpty();
        result.UncoveredKcal.Should().BeNull();
        result.Warnings.Should().ContainSingle(w => w.Contains("1600") && w.Contains("1673.75"));
    }

    [Fact]
    public void EnergyGoalBelowSafeFloor_AlsoBlocksStrengthSuggestionsForBulking()
    {
        var input = ProfileC(2300m) with { DailyTargetKcal = 1400m };

        var result = _sut.Evaluate(input);

        result.Suggestions.Should().BeEmpty();
        result.Warnings.Should().NotBeEmpty();
    }

    [Theory]
    // Nữ, 40 tuổi, 45 kg, 150 cm: BMR 1026,5 < 1200 nên F = 1200
    [InlineData("female", "1986-06-15", "45", "150", "1200")]
    // Nam, 50 tuổi, 50 kg, 160 cm: BMR 1255 < 1500 nên F = 1500
    [InlineData("male", "1976-06-15", "50", "160", "1500")]
    // Hồ sơ A: BMR 1673,75 > 1500 nên F = BMR
    [InlineData("male", "2001-06-15", "70", "175", "1673.75")]
    public void SafeFloor_IsMaxOfBmrAndSexFloor(string sex, string dateOfBirth, string weightKg, string heightCm, string expected)
    {
        var result = _sut.Evaluate(ProfileA(sex: sex, dateOfBirth: DateOnly.Parse(dateOfBirth),
            weightKg: Dec(weightKg), heightCm: Dec(heightCm), goalType: "maintenance"));

        result.SafeFloorKcal.Should().Be(Dec(expected));
    }

    // ── Mục tiêu E khi không có DailyTarget ─────────────────────────────────────

    [Theory]
    [InlineData("cutting", "2596.44")]
    [InlineData("maintenance", "3096.44")]
    [InlineData("bulking", "3096.44")]
    public void EnergyGoal_WithoutDailyTarget_FollowsTdeeRule(string goalType, string expectedGoal)
    {
        var result = _sut.Evaluate(ProfileA(goalType: goalType));

        result.EnergyGoalKcal.Should().Be(Dec(expectedGoal));
        result.EnergyGoalSource.Should().Be(EnergyGoalSources.TdeeRule);
    }

    // ── R0: không áp dụng ───────────────────────────────────────────────────────

    [Fact]
    public void NoHeight_IsNotApplicable_WithoutBmr()
    {
        var result = _sut.Evaluate(ProfileA(heightCm: null));

        result.Status.Should().Be(WorkoutSuggestionStatuses.NotApplicable);
        result.NotApplicableReason.Should().Contain("chiều cao");
        result.BmrKcal.Should().BeNull();
        result.TdeeKcal.Should().BeNull();
        result.Pal.Should().Be(1.85m);
        result.ConsumedKcal.Should().Be(2900m);
        result.EnergyGoalKcal.Should().BeNull();
        result.GapKcal.Should().BeNull();
        result.ToleranceKcal.Should().BeNull();
        result.SafeFloorKcal.Should().BeNull();
        result.Suggestions.Should().BeEmpty();
        result.UncoveredKcal.Should().BeNull();
    }

    [Theory]
    [InlineData("2008-06-15", 18)]
    [InlineData("1966-06-15", 60)]
    public void AgeOutside19To59_IsNotApplicable_ButStillReturnsBmrAndTdee(string dateOfBirth, int expectedAge)
    {
        var result = _sut.Evaluate(ProfileA(dateOfBirth: DateOnly.Parse(dateOfBirth)));

        result.Profile.AgeYears.Should().Be(expectedAge);
        result.Status.Should().Be(WorkoutSuggestionStatuses.NotApplicable);
        result.NotApplicableReason.Should().Contain("19–59");
        result.BmrKcal.Should().NotBeNull();
        result.TdeeKcal.Should().NotBeNull();
        result.Suggestions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("2007-06-15")] // 19 tuổi
    [InlineData("1967-06-15")] // 59 tuổi
    public void AgeAtBoundaries19And59_IsApplicable(string dateOfBirth)
    {
        var result = _sut.Evaluate(ProfileA(dateOfBirth: DateOnly.Parse(dateOfBirth)));

        result.Status.Should().NotBe(WorkoutSuggestionStatuses.NotApplicable);
        result.NotApplicableReason.Should().BeNull();
    }

    [Theory]
    [InlineData("other", "moderate", "cutting", false, false)]
    [InlineData("male", "very_active", "cutting", true, false)]
    [InlineData("male", "moderate", "recomp", true, true)]
    public void UnknownProfileValue_IsNotApplicable(
        string sex, string activityLevel, string goalType, bool expectBmr, bool expectTdee)
    {
        var result = _sut.Evaluate(ProfileA(sex: sex, activityLevel: activityLevel, goalType: goalType));

        result.Status.Should().Be(WorkoutSuggestionStatuses.NotApplicable);
        result.NotApplicableReason.Should().NotBeNullOrWhiteSpace();
        (result.BmrKcal is not null).Should().Be(expectBmr);
        (result.TdeeKcal is not null).Should().Be(expectTdee);
        result.Suggestions.Should().BeEmpty();
    }

    [Fact]
    public void ImplausibleDateOfBirth_DoesNotReturnNonPositiveBmr()
    {
        // 426 tuổi: công thức cho BMR âm; không trả số vô nghĩa
        var result = _sut.Evaluate(ProfileA(dateOfBirth: new DateOnly(1600, 1, 1)));

        result.Status.Should().Be(WorkoutSuggestionStatuses.NotApplicable);
        result.BmrKcal.Should().BeNull();
        result.TdeeKcal.Should().BeNull();
    }

    [Fact]
    public void ProfileValues_AreMatchedIgnoringCaseAndSpaces()
    {
        var result = _sut.Evaluate(ProfileA(sex: "Male", activityLevel: " Moderate ", goalType: "CUTTING"));

        result.Status.Should().Be(WorkoutSuggestionStatuses.Surplus);
        result.EnergyGoalKcal.Should().Be(2596.44m);
        result.Profile.BiologicalSex.Should().Be("Male", "hồ sơ trả nguyên giá trị đã lưu");
    }

    // ── R7: luôn có disclaimer ──────────────────────────────────────────────────

    [Fact]
    public void Disclaimer_AndSources_AreAlwaysPresent()
    {
        var applicable = _sut.Evaluate(ProfileA());
        var notApplicable = _sut.Evaluate(ProfileA(heightCm: null));

        foreach (var result in new[] { applicable, notApplicable })
        {
            result.Disclaimer.Should().Be(EnergyRuleConstants.Disclaimer);
            result.Disclaimer.Should().Contain("không thay thế tư vấn");
            result.Sources.Should().NotBeEmpty();
        }
    }

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
