using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Tiến trình theo ngày (F1): calories, macros, weight. Chỉ đọc, không đổi schema.
/// Quy ước (ADR docs/decisions/0004-progress-api.md):
///   - Khoảng ngày kết thúc ở IAppClock.Today (giờ Việt Nam), mỗi ngày một điểm.
///   - Ngày không có dữ liệu có Value = null (không phải 0).
///   - Tổng ngày của calories/macros dùng đúng quy tắc của MealLogService.GetDailySummaryAsync:
///     cộng các cột snapshot của meal_logs theo (user, log_date), làm tròn 2 chữ số AwayFromZero.
///   - Mục tiêu hiệu lực của ngày D = DailyTarget có TargetDate lớn nhất mà ≤ D.
///   - Calories/macros không tính hôm nay (ngày chưa kết thúc) vào thống kê; weight có tính.
/// </summary>
public class ProgressService : IProgressService
{
    public const string MetricCalories = "calories";
    public const string MetricMacros = "macros";
    public const string MetricWeight = "weight";

    public static readonly int[] AllowedDays = [7, 30, 90];

    /// <summary>
    /// Sai số cho phép khi so với mục tiêu (% của mục tiêu). Lựa chọn thiết kế của chủ dự án (F1),
    /// không phải ngưỡng dinh dưỡng có nguồn khoa học.
    /// </summary>
    public const decimal TolerancePercent = 10m;

    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;

    public ProgressService(SmartMacroDbContext db, IAppClock clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<ProgressResponseDto> GetProgressAsync(long userId, string? metric, int? days)
    {
        var normalizedMetric = ValidateMetric(metric);
        var dayCount = ValidateDays(days);

        var to = _clock.Today;
        var from = to.AddDays(-(dayCount - 1));
        var dates = Enumerable.Range(0, dayCount).Select(i => from.AddDays(i)).ToList();

        var series = normalizedMetric switch
        {
            MetricCalories => await BuildIntakeSeriesAsync(userId, dates, [IntakeSeries.Kcal]),
            MetricMacros => await BuildIntakeSeriesAsync(userId, dates, [IntakeSeries.Protein, IntakeSeries.Carbs, IntakeSeries.Fat]),
            _ => [await BuildWeightSeriesAsync(userId, dates)]
        };

        return new ProgressResponseDto
        {
            Metric = normalizedMetric,
            Days = dayCount,
            From = from,
            To = to,
            Series = series
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Calories / macros (meal_logs + daily_targets)
    // ──────────────────────────────────────────────────────────────

    private async Task<List<ProgressSeriesDto>> BuildIntakeSeriesAsync(
        long userId, List<DateOnly> dates, IReadOnlyList<IntakeSeries> seriesDefs)
    {
        var from = dates[0];
        var to = dates[^1];

        var rows = await _db.MealLogs
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.LogDate >= from && m.LogDate <= to)
            .Select(m => new
            {
                m.LogDate,
                m.KcalSnapshot,
                m.ProteinGSnapshot,
                m.CarbsGSnapshot,
                m.FatGSnapshot
            })
            .ToListAsync();

        // Cùng quy tắc với MealLogService.GetDailySummaryAsync: Round2(Sum(snapshot)) theo ngày.
        var totalsByDate = rows
            .GroupBy(r => r.LogDate)
            .ToDictionary(g => g.Key, g => new MacroValues(
                Round2(g.Sum(r => r.KcalSnapshot)),
                Round2(g.Sum(r => r.ProteinGSnapshot)),
                Round2(g.Sum(r => r.CarbsGSnapshot)),
                Round2(g.Sum(r => r.FatGSnapshot))));

        // Một truy vấn lấy mọi mục tiêu có TargetDate ≤ To; chọn mục tiêu hiệu lực trong bộ nhớ.
        var targets = await _db.DailyTargets
            .AsNoTracking()
            .Where(dt => dt.UserId == userId && dt.TargetDate <= to)
            .OrderBy(dt => dt.TargetDate)
            .Select(dt => new
            {
                dt.TargetDate,
                dt.TargetKcal,
                dt.TargetProteinG,
                dt.TargetCarbsG,
                dt.TargetFatG
            })
            .ToListAsync();

        var effectiveTargets = ResolveEffectiveTargets(
            dates,
            targets.Select(t => (t.TargetDate, new MacroValues(t.TargetKcal, t.TargetProteinG, t.TargetCarbsG, t.TargetFatG))).ToList());

        return seriesDefs
            .Select(def => BuildSeries(
                def.Key,
                def.Unit,
                dates,
                valueOf: d => totalsByDate.TryGetValue(d, out var total) ? def.Select(total) : null,
                targetOf: d => effectiveTargets[d] is { } target ? def.Select(target) : null,
                excludeLastDay: true))
            .ToList();
    }

    // ──────────────────────────────────────────────────────────────
    // Weight (user_body_metrics, tối đa một dòng mỗi (user, ngày))
    // ──────────────────────────────────────────────────────────────

    private async Task<ProgressSeriesDto> BuildWeightSeriesAsync(long userId, List<DateOnly> dates)
    {
        var from = dates[0];
        var to = dates[^1];

        var weightsByDate = await _db.UserBodyMetrics
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.RecordedDate >= from && m.RecordedDate <= to)
            .ToDictionaryAsync(m => m.RecordedDate, m => m.WeightKg);

        return BuildSeries(
            "weight_kg",
            "kg",
            dates,
            valueOf: d => weightsByDate.TryGetValue(d, out var w) ? w : null,
            targetOf: _ => null,
            excludeLastDay: false);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers thuần (không truy cập DB)
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Với mỗi ngày D (tăng dần), trả mục tiêu có ngày lớn nhất mà ≤ D; null nếu D trước mục tiêu đầu tiên.
    /// <paramref name="targetsAscending"/> phải sắp tăng dần theo ngày.
    /// </summary>
    public static Dictionary<DateOnly, T?> ResolveEffectiveTargets<T>(
        IReadOnlyList<DateOnly> datesAscending, IReadOnlyList<(DateOnly Date, T Value)> targetsAscending)
        where T : class
    {
        var result = new Dictionary<DateOnly, T?>(datesAscending.Count);
        var index = -1;

        foreach (var date in datesAscending)
        {
            while (index + 1 < targetsAscending.Count && targetsAscending[index + 1].Date <= date)
                index++;

            result[date] = index >= 0 ? targetsAscending[index].Value : null;
        }

        return result;
    }

    /// <summary>|value − target| ≤ TolerancePercent% × target.</summary>
    public static bool IsWithinTolerance(decimal value, decimal target) =>
        Math.Abs(value - target) <= target * TolerancePercent / 100m;

    private static ProgressSeriesDto BuildSeries(
        string key,
        string unit,
        List<DateOnly> dates,
        Func<DateOnly, decimal?> valueOf,
        Func<DateOnly, decimal?> targetOf,
        bool excludeLastDay)
    {
        var points = dates
            .Select(d => new ProgressPointDto { Date = d, Value = valueOf(d), Target = targetOf(d) })
            .ToList();

        // Ngày cuối khoảng là hôm nay. Với calories/macros, hôm nay chưa kết thúc nên không tính.
        var counted = (excludeLastDay ? points.Take(points.Count - 1) : points)
            .Where(p => p.Value is not null)
            .ToList();

        var withTarget = counted.Where(p => p.Target is not null).ToList();

        return new ProgressSeriesDto
        {
            Key = key,
            Unit = unit,
            Target = points[^1].Target,
            Points = points,
            Summary = new ProgressSummaryDto
            {
                Average = counted.Count > 0 ? Round2(counted.Average(p => p.Value!.Value)) : null,
                DaysWithData = counted.Count,
                DaysWithTarget = withTarget.Count,
                DaysWithinTarget = withTarget.Count > 0
                    ? withTarget.Count(p => IsWithinTolerance(p.Value!.Value, p.Target!.Value))
                    : null,
                TolerancePercent = TolerancePercent,
                ExcludesToday = excludeLastDay
            }
        };
    }

    private static string ValidateMetric(string? metric)
    {
        var normalized = metric?.Trim().ToLowerInvariant();

        if (normalized is not (MetricCalories or MetricMacros or MetricWeight))
            throw new ArgumentException("Chỉ số (metric) không hợp lệ. Chỉ chấp nhận: calories, macros, weight.");

        return normalized;
    }

    private static int ValidateDays(int? days)
    {
        if (days is null || !AllowedDays.Contains(days.Value))
            throw new ArgumentException("Số ngày (days) không hợp lệ. Chỉ chấp nhận: 7, 30, 90.");

        return days.Value;
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record MacroValues(decimal Kcal, decimal ProteinG, decimal CarbsG, decimal FatG);

    private sealed record IntakeSeries(string Key, string Unit, Func<MacroValues, decimal> Select)
    {
        public static readonly IntakeSeries Kcal = new("kcal", "kcal", v => v.Kcal);
        public static readonly IntakeSeries Protein = new("protein_g", "g", v => v.ProteinG);
        public static readonly IntakeSeries Carbs = new("carbs_g", "g", v => v.CarbsG);
        public static readonly IntakeSeries Fat = new("fat_g", "g", v => v.FatG);
    }
}
