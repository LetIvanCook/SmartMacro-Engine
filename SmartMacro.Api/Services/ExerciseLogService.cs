using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.Data;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Nhật ký bài tập Cardio và Strength nhập tay (F3, ADR 0006).
/// Chỉ ghi lại và hiển thị. kcal ước tính là snapshot lúc ghi, không tính lại,
/// và không được dùng trong EnergyCalculator, WorkoutSuggestionEngine hay Progress.
/// </summary>
public class ExerciseLogService : IExerciseLogService
{
    // Các giới hạn dưới đây là lựa chọn thiết kế (ADR 0006), không phải khuyến nghị y khoa.
    public const int MinDurationMinutes = 1;
    public const int MaxDurationMinutes = 600;
    public const int MaxExerciseNameLength = 150;
    public const int MinSets = 1;
    public const int MaxSets = 20;
    public const int MinReps = 1;
    public const int MaxReps = 100;
    public const decimal MinSetWeightKg = 0m;
    public const decimal MaxSetWeightKg = 500m;

    public const string Disclaimer = "kcal ước tính, chỉ để tham khảo, không ảnh hưởng gợi ý tập luyện.";

    public const string NoBodyWeightNote =
        "Chưa có cân nặng vào hoặc trước ngày này nên chưa ước tính kcal. Hãy nhập cân nặng ở phần gợi ý tập luyện.";

    public const string StrengthWithoutActivityNote =
        "Bài sức mạnh chỉ được ước tính kcal khi chọn hoạt động Compendium nhóm sức mạnh và nhập số phút.";

    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;
    private readonly IReadOnlyDictionary<string, ExerciseActivity> _activitiesByCode;
    private readonly IReadOnlyList<ExerciseActivityResponseDto> _activityDtos;

    public ExerciseLogService(SmartMacroDbContext db, IAppClock clock, ExerciseActivityDataset activities)
    {
        _db = db;
        _clock = clock;
        _activitiesByCode = activities.Activities.ToDictionary(a => a.CompendiumCode, StringComparer.Ordinal);
        _activityDtos = activities.Activities
            .Select(a => new ExerciseActivityResponseDto
            {
                CompendiumCode = a.CompendiumCode,
                NameVi = a.NameVi,
                DescriptionEn = a.DescriptionEn,
                Met = a.Met,
                Category = a.Category
            })
            .ToList();
    }

    /// <inheritdoc />
    public IReadOnlyList<ExerciseActivityResponseDto> GetActivities() => _activityDtos;

    /// <inheritdoc />
    public async Task<ExerciseKcalEstimateResponseDto> EstimateAsync(
        long userId, string? compendiumCode, int? durationMinutes, DateOnly? date)
    {
        var targetDate = date ?? _clock.Today;
        DailyLogDateRules.Validate(targetDate, _clock.Today);

        var activity = FindActivity(compendiumCode, requiredCategory: null);

        if (durationMinutes is null)
            throw new ArgumentException("Thiếu số phút tập.");
        ValidateDuration(durationMinutes.Value);

        var bodyWeightKg = await GetBodyWeightKgAsync(userId, targetDate);

        return new ExerciseKcalEstimateResponseDto
        {
            Date = targetDate,
            CompendiumCode = activity.CompendiumCode,
            NameVi = activity.NameVi,
            Met = activity.Met,
            DurationMinutes = durationMinutes.Value,
            BodyWeightKg = bodyWeightKg,
            EstimatedKcal = bodyWeightKg is { } kg
                ? ExerciseKcalEstimator.Estimate(activity.Met, kg, durationMinutes.Value)
                : null,
            KcalNote = bodyWeightKg is null ? NoBodyWeightNote : null,
            Disclaimer = Disclaimer
        };
    }

    /// <inheritdoc />
    public async Task<ExerciseLogItemResponseDto> CreateCardioAsync(long userId, CreateCardioExerciseRequestDto request)
    {
        var logDate = request.LogDate ?? _clock.Today;
        DailyLogDateRules.Validate(logDate, _clock.Today);

        var activity = FindActivity(request.CompendiumCode, ExerciseCategories.Aerobic);
        ValidateDuration(request.DurationMinutes);

        var bodyWeightKg = await GetBodyWeightKgAsync(userId, logDate);

        var entity = new ExerciseLog
        {
            UserId = userId,
            LogDate = logDate,
            ExerciseType = ExerciseTypes.Cardio,
            CompendiumCode = activity.CompendiumCode,
            ExerciseName = activity.NameVi,
            DurationMinutes = request.DurationMinutes,
            Met = activity.Met,
            BodyWeightKg = bodyWeightKg,
            EstimatedKcal = bodyWeightKg is { } kg
                ? ExerciseKcalEstimator.Estimate(activity.Met, kg, request.DurationMinutes)
                : null,
            CreatedAt = _clock.UtcNow
        };

        _db.ExerciseLogs.Add(entity);
        await _db.SaveChangesAsync();

        return ToDto(entity);
    }

    /// <inheritdoc />
    public async Task<ExerciseLogItemResponseDto> CreateStrengthAsync(long userId, CreateStrengthExerciseRequestDto request)
    {
        var logDate = request.LogDate ?? _clock.Today;
        DailyLogDateRules.Validate(logDate, _clock.Today);

        var name = request.ExerciseName?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new ArgumentException("Tên bài tập không được để trống.");
        if (name.Length > MaxExerciseNameLength)
            throw new ArgumentException($"Tên bài tập tối đa {MaxExerciseNameLength} ký tự.");

        var sets = request.Sets ?? new List<ExerciseSetRequestDto>();
        if (sets.Count < MinSets || sets.Count > MaxSets)
            throw new ArgumentException($"Mỗi bài phải có từ {MinSets} đến {MaxSets} set.");

        var setEntities = new List<ExerciseSet>(sets.Count);
        for (var i = 0; i < sets.Count; i++)
        {
            var set = sets[i] ?? throw new ArgumentException($"Set {i + 1} không hợp lệ.");
            if (set.Reps < MinReps || set.Reps > MaxReps)
                throw new ArgumentException($"Set {i + 1}: số lần lặp phải từ {MinReps} đến {MaxReps}.");

            var weightKg = Math.Round(set.WeightKg, 2, MidpointRounding.AwayFromZero);
            if (weightKg < MinSetWeightKg || weightKg > MaxSetWeightKg)
                throw new ArgumentException($"Set {i + 1}: mức tạ phải từ {MinSetWeightKg} đến {MaxSetWeightKg} kg.");

            setEntities.Add(new ExerciseSet
            {
                SetNumber = (short)(i + 1),
                Reps = (short)set.Reps,
                WeightKg = weightKg
            });
        }

        var hasCode = !string.IsNullOrWhiteSpace(request.CompendiumCode);
        var hasDuration = request.DurationMinutes is not null;
        if (hasCode != hasDuration)
            throw new ArgumentException("Muốn ước tính kcal cho bài sức mạnh thì phải chọn hoạt động Compendium và nhập số phút cùng lúc.");

        var entity = new ExerciseLog
        {
            UserId = userId,
            LogDate = logDate,
            ExerciseType = ExerciseTypes.Strength,
            ExerciseName = name,
            CreatedAt = _clock.UtcNow,
            Sets = setEntities
        };

        if (hasCode)
        {
            var activity = FindActivity(request.CompendiumCode, ExerciseCategories.Strength);
            var minutes = request.DurationMinutes!.Value;
            ValidateDuration(minutes);

            var bodyWeightKg = await GetBodyWeightKgAsync(userId, logDate);

            entity.CompendiumCode = activity.CompendiumCode;
            entity.DurationMinutes = minutes;
            entity.Met = activity.Met;
            entity.BodyWeightKg = bodyWeightKg;
            entity.EstimatedKcal = bodyWeightKg is { } kg
                ? ExerciseKcalEstimator.Estimate(activity.Met, kg, minutes)
                : null;
        }

        _db.ExerciseLogs.Add(entity);
        await _db.SaveChangesAsync();

        return ToDto(entity);
    }

    /// <inheritdoc />
    public async Task<DailyExerciseLogsResponseDto> GetDailyAsync(long userId, DateOnly? date)
    {
        var targetDate = date ?? _clock.Today;
        DailyLogDateRules.Validate(targetDate, _clock.Today);

        var entities = await _db.ExerciseLogs
            .AsNoTracking()
            .Include(e => e.Sets)
            .Where(e => e.UserId == userId && e.LogDate == targetDate)
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.ExerciseLogId)
            .ToListAsync();

        return new DailyExerciseLogsResponseDto
        {
            Date = targetDate,
            TotalEstimatedKcal = entities.Sum(e => e.EstimatedKcal ?? 0m),
            Disclaimer = Disclaimer,
            Items = entities.Select(ToDto).ToList()
        };
    }

    /// <inheritdoc />
    public async Task DeleteAsync(long userId, long exerciseLogId)
    {
        // Lọc theo cả userId: bài của người khác được xử lý như không tồn tại (404).
        // Nạp kèm các set để EF xóa chúng cùng bài (DB cũng có ON DELETE CASCADE).
        var entity = await _db.ExerciseLogs
            .Include(e => e.Sets)
            .FirstOrDefaultAsync(e => e.ExerciseLogId == exerciseLogId && e.UserId == userId);

        if (entity is null)
            throw new NotFoundException($"Bài tập với ID {exerciseLogId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        _db.ExerciseLogs.Remove(entity);
        await _db.SaveChangesAsync();
    }

    /// <summary>Tìm hoạt động trong danh mục; requiredCategory null là nhận mọi nhóm.</summary>
    private ExerciseActivity FindActivity(string? compendiumCode, string? requiredCategory)
    {
        var code = compendiumCode?.Trim();
        if (string.IsNullOrEmpty(code))
            throw new ArgumentException("Thiếu mã hoạt động Compendium.");

        if (!_activitiesByCode.TryGetValue(code, out var activity))
            throw new ArgumentException($"Mã hoạt động '{code}' không có trong danh mục.");

        if (requiredCategory is not null && activity.Category != requiredCategory)
        {
            var expected = requiredCategory == ExerciseCategories.Aerobic ? "Cardio (aerobic)" : "sức mạnh (strength)";
            throw new ArgumentException($"Hoạt động '{code}' không thuộc nhóm {expected}.");
        }

        return activity;
    }

    private static void ValidateDuration(int minutes)
    {
        if (minutes < MinDurationMinutes || minutes > MaxDurationMinutes)
            throw new ArgumentException($"Số phút tập phải từ {MinDurationMinutes} đến {MaxDurationMinutes}.");
    }

    /// <summary>Cân nặng của bản ghi số đo mới nhất có ngày ≤ <paramref name="date"/>, hoặc null.</summary>
    private Task<decimal?> GetBodyWeightKgAsync(long userId, DateOnly date)
        => _db.UserBodyMetrics
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.RecordedDate <= date)
            .OrderByDescending(m => m.RecordedDate)
            .Select(m => (decimal?)m.WeightKg)
            .FirstOrDefaultAsync();

    private static ExerciseLogItemResponseDto ToDto(ExerciseLog entity) => new()
    {
        ExerciseLogId = entity.ExerciseLogId,
        LogDate = entity.LogDate,
        ExerciseType = entity.ExerciseType,
        CompendiumCode = entity.CompendiumCode,
        ExerciseName = entity.ExerciseName,
        DurationMinutes = entity.DurationMinutes,
        Met = entity.Met,
        BodyWeightKg = entity.BodyWeightKg,
        EstimatedKcal = entity.EstimatedKcal,
        KcalNote = entity.EstimatedKcal is not null
            ? null
            : entity.CompendiumCode is null ? StrengthWithoutActivityNote : NoBodyWeightNote,
        Sets = entity.Sets
            .OrderBy(s => s.SetNumber)
            .Select(s => new ExerciseSetResponseDto { SetNumber = s.SetNumber, Reps = s.Reps, WeightKg = s.WeightKg })
            .ToList(),
        // Giá trị đọc từ SQL Server có Kind = Unspecified; đánh dấu UTC để JSON có hậu tố Z.
        CreatedAt = DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)
    };
}
