using System.Globalization;
using SmartMacro.Api.Data;
using SmartMacro.Api.DTOs;
using static SmartMacro.Api.Engines.EnergyRuleConstants;

namespace SmartMacro.Api.Engines;

/// <summary>
/// Cài đặt luật R0–R7. Tính trung gian bằng decimal, không làm tròn; chỉ làm tròn 2 chữ số
/// (AwayFromZero, giống MealLogService) khi đưa vào kết quả.
/// </summary>
public sealed class WorkoutSuggestionEngine : IWorkoutSuggestionEngine
{
    private readonly IEnergyCalculator _energy;

    public WorkoutSuggestionEngine(IEnergyCalculator energy)
    {
        _energy = energy;
    }

    public WorkoutSuggestionResponseDto Evaluate(WorkoutSuggestionInput input)
    {
        var age = _energy.CalculateAgeYears(input.DateOfBirth, input.Today);
        var sexOk = _energy.TryParseBiologicalSex(input.BiologicalSex, out var sex);
        var palOk = _energy.TryGetPal(input.ActivityLevel, out var pal);
        var goal = NormalizeProfileValue(input.GoalType);
        var goalOk = goal is not null && GoalTypes.Contains(goal);

        // ── R0: kiểm tra điều kiện áp dụng ──
        var reasons = new List<string>();
        if (!sexOk)
            reasons.Add($"Giới tính sinh học '{input.BiologicalSex}' không thuộc tập male/female.");
        if (input.HeightCm is null)
            reasons.Add("Chưa có chiều cao trong số đo cơ thể; hãy nhập chiều cao để tính BMR.");
        if (!palOk)
            reasons.Add($"Mức vận động '{input.ActivityLevel}' không thuộc tập sedentary/light/moderate/heavy/athlete.");
        if (!goalOk)
            reasons.Add($"Mục tiêu '{input.GoalType}' không thuộc tập cutting/maintenance/bulking.");
        if (age < MinAgeYears || age > MaxAgeYears)
            reasons.Add($"Tuổi {age} nằm ngoài khoảng {MinAgeYears}–{MaxAgeYears} mà 2024 Adult Compendium áp dụng; BMR/TDEE (nếu có) chỉ để tham khảo.");

        decimal? bmr = null;
        if (sexOk && input.HeightCm is not null)
        {
            var computed = _energy.CalculateBmrMifflinStJeor(sex, input.WeightKg, input.HeightCm.Value, age);
            if (computed > 0m)
                bmr = computed;
            else
                reasons.Add("BMR tính ra không dương; hãy kiểm tra lại ngày sinh và số đo.");
        }

        decimal? tdee = bmr is not null && palOk ? _energy.CalculateTdee(bmr.Value, pal) : null;

        var result = new WorkoutSuggestionResponseDto
        {
            Date = input.Today,
            Profile = new WorkoutProfileDto
            {
                AgeYears = age,
                BiologicalSex = input.BiologicalSex,
                WeightKg = input.WeightKg,
                HeightCm = input.HeightCm,
                ActivityLevel = input.ActivityLevel,
                GoalType = input.GoalType
            },
            BmrKcal = Round2(bmr),
            Pal = palOk ? pal : null,
            TdeeKcal = Round2(tdee),
            ConsumedKcal = Round2(input.ConsumedKcal),
            Disclaimer = Disclaimer,
            Sources = Sources.ToList()
        };

        if (reasons.Count > 0)
        {
            result.Status = WorkoutSuggestionStatuses.NotApplicable;
            result.NotApplicableReason = string.Join(" ", reasons);
            return result;
        }

        // Từ đây: hồ sơ hợp lệ, bmr và tdee có giá trị.
        var bmrValue = bmr!.Value;
        var tdeeValue = tdee!.Value;

        // ── Mục tiêu E, chênh lệch G, ngưỡng đạt T, ngưỡng an toàn F ──
        decimal energyGoal;
        if (input.DailyTargetKcal is { } targetKcal)
        {
            energyGoal = targetKcal;
            result.EnergyGoalSource = EnergyGoalSources.DailyTarget;
        }
        else
        {
            energyGoal = goal == GoalCutting ? tdeeValue - CuttingDeficitKcal : tdeeValue;
            result.EnergyGoalSource = EnergyGoalSources.TdeeRule;
        }

        var gap = input.ConsumedKcal - energyGoal;
        var tolerance = ToleranceFraction * energyGoal;
        var sexFloor = sex == BiologicalSex.Female ? SafeFloorFemaleKcal : SafeFloorMaleKcal;
        var safeFloor = Math.Max(bmrValue, sexFloor);

        result.EnergyGoalKcal = Round2(energyGoal);
        result.GapKcal = Round2(gap);
        result.ToleranceKcal = Round2(tolerance);
        result.SafeFloorKcal = Round2(safeFloor);

        // ── Trạng thái theo G (R2/R3/R4); biên ±T tính là đạt ──
        if (gap > tolerance)
        {
            result.Status = WorkoutSuggestionStatuses.Surplus;
            result.Notes.Add($"Đã ăn vượt mục tiêu {Format(gap)} kcal.");
        }
        else if (gap < -tolerance)
        {
            result.Status = WorkoutSuggestionStatuses.BelowTarget;
            result.Notes.Add($"Còn thiếu {Format(-gap)} kcal so với mục tiêu hôm nay. Ứng dụng không gợi ý tập bù khi chưa ăn đủ.");
        }
        else
        {
            result.Status = WorkoutSuggestionStatuses.OnTarget;
            result.Notes.Add(WhoWeeklyGuidelineNote);
        }

        // ── R1: mục tiêu dưới ngưỡng an toàn thì cảnh báo và không gợi ý tập ──
        if (energyGoal < safeFloor)
        {
            var sexLabel = sex == BiologicalSex.Female ? "nữ" : "nam";
            result.Warnings.Add(
                $"Mục tiêu năng lượng {Format(energyGoal)} kcal thấp hơn ngưỡng an toàn {Format(safeFloor)} kcal " +
                $"(giá trị lớn hơn giữa BMR và {Format(sexFloor)} kcal cho {sexLabel}). " +
                "Ứng dụng không gợi ý tập trong trường hợp này; nên xem lại mục tiêu năng lượng.");
            return result;
        }

        var eligible = EligibleActivities(input.Activities, NormalizeProfileValue(input.ActivityLevel));

        // ── R6: bulking chỉ gợi ý tập sức mạnh, không tính bù ──
        if (goal == GoalBulking)
        {
            result.Suggestions = eligible
                .Where(a => a.Category == ExerciseCategories.Strength)
                .OrderBy(a => a.CompendiumCode, StringComparer.Ordinal)
                .Take(MaxSuggestions)
                .Select(a => new WorkoutActivitySuggestionDto
                {
                    ActivityCode = a.CompendiumCode,
                    ActivityName = a.NameVi,
                    Met = a.Met,
                    Minutes = null,
                    EstimatedKcal = null,
                    CappedAtLimit = false
                })
                .ToList();
            result.Notes.Add(BulkingStrengthNote);
            return result;
        }

        // ── R2 + R5: cutting/maintenance và ăn vượt thì gợi ý bù ──
        if (result.Status == WorkoutSuggestionStatuses.Surplus)
        {
            AddCompensationSuggestions(result, eligible, gap, input.WeightKg, safeFloor);
        }

        return result;
    }

    /// <summary>
    /// R5: chỉ giữ hoạt động có MET &gt; 1 (để MET thuần dương); với sedentary/light chỉ giữ MET &lt; 6
    /// (không gợi ý cường độ mạnh theo WHO 2020). Lọc này áp dụng TRƯỚC khi xếp hạng.
    /// </summary>
    private static List<ExerciseActivity> EligibleActivities(IReadOnlyList<ExerciseActivity> activities, string? activityLevel)
    {
        var lowActivity = activityLevel is "sedentary" or "light";
        return activities
            .Where(a => a.Met > RestingMet)
            .Where(a => !lowActivity || a.Met < VigorousIntensityMinMet)
            .ToList();
    }

    /// <summary>
    /// R2 (quyết định Q1a): xét nhóm aerobic. Ưu tiên các hoạt động MET thấp nhất mà vẫn bù đủ G trong
    /// tối đa 60 phút (MET tăng dần, bằng MET thì theo mã); nếu chưa đủ 3 thì thêm hoạt động MET cao nhất
    /// (chạm trần 60 phút, MET giảm dần). Mỗi gợi ý là một phương án thay thế.
    /// </summary>
    private static void AddCompensationSuggestions(
        WorkoutSuggestionResponseDto result, List<ExerciseActivity> eligible, decimal gap, decimal weightKg, decimal safeFloor)
    {
        var plans = eligible
            .Where(a => a.Category == ExerciseCategories.Aerobic)
            .Select(a => PlanFor(a, gap, weightKg))
            .ToList();

        var selected = plans
            .Where(p => !p.CappedAtLimit)
            .OrderBy(p => p.Activity.Met)
            .ThenBy(p => p.Activity.CompendiumCode, StringComparer.Ordinal)
            .Concat(plans
                .Where(p => p.CappedAtLimit)
                .OrderByDescending(p => p.Activity.Met)
                .ThenBy(p => p.Activity.CompendiumCode, StringComparer.Ordinal))
            .Take(MaxSuggestions)
            .ToList();

        if (selected.Count == 0)
        {
            result.UncoveredKcal = Round2(gap);
            result.Warnings.Add("Không có hoạt động phù hợp trong danh sách để gợi ý bù năng lượng.");
            return;
        }

        result.Suggestions = selected
            .Select(p => new WorkoutActivitySuggestionDto
            {
                ActivityCode = p.Activity.CompendiumCode,
                ActivityName = p.Activity.NameVi,
                Met = p.Activity.Met,
                Minutes = p.Minutes,
                EstimatedKcal = Round2(p.EstimatedKcal),
                CappedAtLimit = p.CappedAtLimit
            })
            .ToList();

        result.Notes.Add("Mỗi gợi ý là một phương án thay thế: chọn một hoạt động để bù phần ăn vượt.");

        var uncovered = selected.Min(p => p.UncoveredKcal);
        result.UncoveredKcal = Round2(uncovered);

        if (uncovered > 0m)
        {
            result.Warnings.Add(
                $"Kể cả với phương án bù được nhiều nhất, tập tối đa {MaxMinutesPerActivityPerDay} phút mỗi hoạt động " +
                $"vẫn còn {Format(uncovered)} kcal chưa bù. Không bù phần này bằng tập thêm, và không ăn bớt các bữa sau " +
                $"xuống dưới ngưỡng an toàn {Format(safeFloor)} kcal.");
        }
    }

    private sealed record CompensationPlan(
        ExerciseActivity Activity, int Minutes, decimal EstimatedKcal, bool CappedAtLimit, decimal UncoveredKcal);

    /// <summary>
    /// Thời lượng = G / ((MET − 1) × kg) × 60, làm tròn LÊN bội số 5 phút, tối đa 60 phút.
    /// kcal ước tính = (MET − 1) × kg × giờ (MET thuần).
    /// </summary>
    private static CompensationPlan PlanFor(ExerciseActivity activity, decimal gap, decimal weightKg)
    {
        var kcalPerHour = (activity.Met - RestingMet) * weightKg;
        var rawMinutes = gap * 60m / kcalPerHour;

        // 60 là bội số của 5, nên "làm tròn lên rồi vượt 60" tương đương "rawMinutes > 60".
        var capped = rawMinutes > MaxMinutesPerActivityPerDay;
        var minutes = capped
            ? MaxMinutesPerActivityPerDay
            : (int)(Math.Ceiling(rawMinutes / MinutesRoundingStep) * MinutesRoundingStep);

        var estimatedKcal = kcalPerHour * minutes / 60m;
        var uncovered = capped ? gap - estimatedKcal : 0m;

        return new CompensationPlan(activity, minutes, estimatedKcal, capped, uncovered);
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal? Round2(decimal? value) => value is null ? null : Round2(value.Value);

    private static string Format(decimal value) => Round2(value).ToString("0.##", CultureInfo.InvariantCulture);
}
