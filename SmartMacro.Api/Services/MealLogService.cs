using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Triển khai nghiệp vụ Nhật ký bữa ăn (Meal Log).
/// Quy đổi macro theo khối lượng tuyến tính từ bảng thành phần thực phẩm trên 100g
/// (chuẩn USDA FoodData Central / Viện Dinh dưỡng Quốc gia):
///   macro = Round(macroPer100g * consumedGrams / 100, 2, AwayFromZero).
/// Lưu snapshot tại thời điểm ghi để giữ bất biến lịch sử dinh dưỡng;
/// chỉ tính lại snapshot từ Food khi người dùng sửa ConsumedGrams.
/// </summary>
public class MealLogService : IMealLogService
{
    public const decimal MaxConsumedGrams = 5000m;
    public const int MaxNoteLength = 200;
    public static readonly DateOnly MinLogDate = new(2020, 1, 1);

    public static readonly string[] CanonicalMealSlots =
    [
        "Breakfast",
        "Lunch",
        "Dinner",
        "Snack"
    ];

    private static readonly Dictionary<string, string> NormalizedSlotMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Breakfast"] = "Breakfast",
        ["Lunch"] = "Lunch",
        ["Dinner"] = "Dinner",
        ["Snack"] = "Snack"
    };

    private readonly SmartMacroDbContext _db;

    public MealLogService(SmartMacroDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<DailyMealLogsResponseDto> GetDailyMealLogsAsync(long userId, DateOnly? date)
    {
        // Dùng cùng quy ước DateOnly.FromDateTime(DateTime.Now) như DailyTargetService và DashboardService.
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Now);

        var logs = await _db.MealLogs
            .AsNoTracking()
            .Include(m => m.Food)
            .Where(m => m.UserId == userId && m.LogDate == targetDate)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.LogId)
            .ToListAsync();

        var groups = CanonicalMealSlots.Select(slot =>
        {
            var items = logs
                .Where(m => string.Equals(m.MealSlot, slot, StringComparison.OrdinalIgnoreCase))
                .Select(m => MapToItemDto(m))
                .ToList();

            return new MealSlotGroupDto
            {
                MealSlot = slot,
                TotalKcal = Round2(items.Sum(i => i.Kcal)),
                TotalProteinG = Round2(items.Sum(i => i.ProteinG)),
                TotalCarbsG = Round2(items.Sum(i => i.CarbsG)),
                TotalFatG = Round2(items.Sum(i => i.FatG)),
                Items = items
            };
        }).ToList();

        return new DailyMealLogsResponseDto
        {
            Date = targetDate,
            Meals = groups
        };
    }

    /// <inheritdoc />
    public async Task<DailyMacroSummaryResponseDto> GetDailySummaryAsync(long userId, DateOnly? date)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Now);

        var snapshots = await _db.MealLogs
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.LogDate == targetDate)
            .Select(m => new
            {
                m.KcalSnapshot,
                m.ProteinGSnapshot,
                m.CarbsGSnapshot,
                m.FatGSnapshot
            })
            .ToListAsync();

        var consumed = new MacroSummaryDto
        {
            Kcal = Round2(snapshots.Sum(s => s.KcalSnapshot)),
            ProteinG = Round2(snapshots.Sum(s => s.ProteinGSnapshot)),
            CarbsG = Round2(snapshots.Sum(s => s.CarbsGSnapshot)),
            FatG = Round2(snapshots.Sum(s => s.FatGSnapshot))
        };

        var dailyTarget = await _db.DailyTargets
            .AsNoTracking()
            .Where(dt => dt.UserId == userId && dt.TargetDate == targetDate)
            .Select(dt => new DailyTargetDto
            {
                TargetKcal = dt.TargetKcal,
                TargetProteinG = dt.TargetProteinG,
                TargetCarbsG = dt.TargetCarbsG,
                TargetFatG = dt.TargetFatG
            })
            .FirstOrDefaultAsync();

        MacroSummaryDto? remaining = null;
        MacroProgressPercentDto? progress = null;

        if (dailyTarget is not null)
        {
            remaining = new MacroSummaryDto
            {
                Kcal = Round2(dailyTarget.TargetKcal - consumed.Kcal),
                ProteinG = Round2(dailyTarget.TargetProteinG - consumed.ProteinG),
                CarbsG = Round2(dailyTarget.TargetCarbsG - consumed.CarbsG),
                FatG = Round2(dailyTarget.TargetFatG - consumed.FatG)
            };

            progress = new MacroProgressPercentDto
            {
                Kcal = CalcPercent(consumed.Kcal, dailyTarget.TargetKcal),
                ProteinG = CalcPercent(consumed.ProteinG, dailyTarget.TargetProteinG),
                CarbsG = CalcPercent(consumed.CarbsG, dailyTarget.TargetCarbsG),
                FatG = CalcPercent(consumed.FatG, dailyTarget.TargetFatG)
            };
        }

        return new DailyMacroSummaryResponseDto
        {
            Date = targetDate,
            TotalItems = snapshots.Count,
            Consumed = consumed,
            Target = dailyTarget,
            Remaining = remaining,
            ProgressPercent = progress
        };
    }

    /// <inheritdoc />
    public async Task<MealLogItemResponseDto> CreateMealLogAsync(long userId, CreateMealLogRequestDto request)
    {
        ValidateGrams(request.ConsumedGrams);
        var normalizedSlot = ValidateAndNormalizeMealSlot(request.MealSlot);
        var logDate = request.Date ?? DateOnly.FromDateTime(DateTime.Now);
        ValidateLogDate(logDate);
        var normalizedNote = ValidateAndNormalizeNote(request.Note);

        var food = await _db.Foods
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.FoodId == request.FoodId);

        if (food is null)
            throw new NotFoundException($"Thực phẩm với ID {request.FoodId} không tồn tại.");

        var entity = new MealLog
        {
            UserId = userId,
            FoodId = food.FoodId,
            LogDate = logDate,
            MealSlot = normalizedSlot,
            ConsumedGrams = Round2(request.ConsumedGrams),
            KcalSnapshot = CalculateMacro(food.KcalPer100g, request.ConsumedGrams),
            ProteinGSnapshot = CalculateMacro(food.ProteinGPer100g, request.ConsumedGrams),
            CarbsGSnapshot = CalculateMacro(food.CarbsGPer100g, request.ConsumedGrams),
            FatGSnapshot = CalculateMacro(food.FatGPer100g, request.ConsumedGrams),
            IsAutoGenerated = false,
            Note = normalizedNote,
            CreatedAt = DateTime.Now
        };

        _db.MealLogs.Add(entity);
        await _db.SaveChangesAsync();

        return MapToItemDto(entity, food.FoodName);
    }

    /// <inheritdoc />
    public async Task<MealLogItemResponseDto> UpdateMealLogAsync(long userId, long logId, UpdateMealLogRequestDto request)
    {
        ValidateGrams(request.ConsumedGrams);
        var normalizedNote = ValidateAndNormalizeNote(request.Note);

        var entity = await _db.MealLogs
            .Include(m => m.Food)
            .FirstOrDefaultAsync(m => m.LogId == logId && m.UserId == userId);

        if (entity is null)
            throw new NotFoundException($"Dòng nhật ký bữa ăn với ID {logId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        if (!string.IsNullOrWhiteSpace(request.MealSlot))
        {
            entity.MealSlot = ValidateAndNormalizeMealSlot(request.MealSlot);
        }

        entity.ConsumedGrams = Round2(request.ConsumedGrams);
        entity.KcalSnapshot = CalculateMacro(entity.Food.KcalPer100g, request.ConsumedGrams);
        entity.ProteinGSnapshot = CalculateMacro(entity.Food.ProteinGPer100g, request.ConsumedGrams);
        entity.CarbsGSnapshot = CalculateMacro(entity.Food.CarbsGPer100g, request.ConsumedGrams);
        entity.FatGSnapshot = CalculateMacro(entity.Food.FatGPer100g, request.ConsumedGrams);
        entity.Note = normalizedNote;

        await _db.SaveChangesAsync();

        return MapToItemDto(entity);
    }

    /// <inheritdoc />
    public async Task DeleteMealLogAsync(long userId, long logId)
    {
        var entity = await _db.MealLogs
            .FirstOrDefaultAsync(m => m.LogId == logId && m.UserId == userId);

        if (entity is null)
            throw new NotFoundException($"Dòng nhật ký bữa ăn với ID {logId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        _db.MealLogs.Remove(entity);
        await _db.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task DeleteMealSlotAsync(long userId, DateOnly date, string mealSlot)
    {
        var normalizedSlot = ValidateAndNormalizeMealSlot(mealSlot);
        var normalizedLower = normalizedSlot.ToLowerInvariant();

        var items = await _db.MealLogs
            .Where(m => m.UserId == userId && m.LogDate == date && m.MealSlot.ToLower() == normalizedLower)
            .ToListAsync();

        if (items.Count == 0)
            throw new NotFoundException($"Không tìm thấy món ăn nào trong bữa {normalizedSlot} ngày {date:yyyy-MM-dd}.");

        _db.MealLogs.RemoveRange(items);
        await _db.SaveChangesAsync();
    }

    // ──────────────────────────────────────────────────────────────
    // Private validation & calculation helpers
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Tính macro từ giá trị trên 100g theo tỷ lệ tuyến tính: (per100g * grams) / 100.
    /// Nguồn: quy chuẩn quy đổi bảng thành phần thực phẩm trên 100g (USDA FoodData Central / Viện Dinh dưỡng Quốc gia).
    /// </summary>
    public static decimal CalculateMacro(decimal per100g, decimal consumedGrams) =>
        Math.Round(per100g * consumedGrams / 100m, 2, MidpointRounding.AwayFromZero);

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal CalcPercent(decimal consumed, decimal target) =>
        target > 0 ? Math.Round(consumed / target * 100m, 1, MidpointRounding.AwayFromZero) : 0m;

    private static void ValidateGrams(decimal grams)
    {
        if (grams <= 0)
            throw new ArgumentException("Khối lượng tiêu thụ (ConsumedGrams) phải lớn hơn 0.");

        if (grams > MaxConsumedGrams)
            throw new ArgumentException($"Khối lượng tiêu thụ (ConsumedGrams) không được vượt quá {MaxConsumedGrams:0}g cho một món ăn.");
    }

    private static string ValidateAndNormalizeMealSlot(string? mealSlot)
    {
        if (string.IsNullOrWhiteSpace(mealSlot) || !NormalizedSlotMap.TryGetValue(mealSlot.Trim(), out var normalized))
            throw new ArgumentException("Bữa ăn (MealSlot) không hợp lệ. Chỉ chấp nhận: Breakfast, Lunch, Dinner, Snack.");

        return normalized;
    }

    private static void ValidateLogDate(DateOnly logDate)
    {
        var maxAllowedDate = DateOnly.FromDateTime(DateTime.Now).AddDays(1);

        if (logDate < MinLogDate)
            throw new ArgumentException($"Ngày ghi nhật ký không được nhỏ hơn {MinLogDate:yyyy-MM-dd}.");

        if (logDate > maxAllowedDate)
            throw new ArgumentException($"Ngày ghi nhật ký không được ở tương lai xa (tối đa {maxAllowedDate:yyyy-MM-dd}).");
    }

    private static string? ValidateAndNormalizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
            return null;

        var trimmed = note.Trim();
        if (trimmed.Length > MaxNoteLength)
            throw new ArgumentException($"Ghi chú (Note) không được vượt quá {MaxNoteLength} ký tự.");

        return trimmed;
    }

    private static MealLogItemResponseDto MapToItemDto(MealLog entity, string? foodNameOverride = null) => new()
    {
        LogId = entity.LogId,
        FoodId = entity.FoodId,
        FoodName = foodNameOverride ?? entity.Food?.FoodName ?? string.Empty,
        LogDate = entity.LogDate,
        MealSlot = entity.MealSlot,
        ConsumedGrams = entity.ConsumedGrams,
        Kcal = entity.KcalSnapshot,
        ProteinG = entity.ProteinGSnapshot,
        CarbsG = entity.CarbsGSnapshot,
        FatG = entity.FatGSnapshot,
        Note = entity.Note,
        IsAutoGenerated = entity.IsAutoGenerated,
        CreatedAt = entity.CreatedAt
    };
}
