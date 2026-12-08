using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

/// <summary>
/// Nhật ký uống nước nhập tay (F2, ADR 0005). Mỗi lần uống là một dòng trong water_logs.
/// Không có mục tiêu nước: chỉ lưu và cộng tổng.
/// </summary>
public class WaterLogService : IWaterLogService
{
    // Khoảng hợp lệ mỗi lần uống: lựa chọn thiết kế (ADR 0005), không phải khuyến nghị y khoa.
    public const int MinAmountMl = 1;
    public const int MaxAmountMl = 5000;

    private readonly SmartMacroDbContext _db;
    private readonly IAppClock _clock;

    public WaterLogService(SmartMacroDbContext db, IAppClock clock)
    {
        _db = db;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<WaterLogItemResponseDto> CreateAsync(long userId, CreateWaterLogRequestDto request)
    {
        if (request.AmountMl < MinAmountMl || request.AmountMl > MaxAmountMl)
            throw new ArgumentException($"Lượng nước mỗi lần phải từ {MinAmountMl} đến {MaxAmountMl} ml.");

        var logDate = request.LogDate ?? _clock.Today;
        DailyLogDateRules.Validate(logDate, _clock.Today);

        var entity = new WaterLog
        {
            UserId = userId,
            LogDate = logDate,
            AmountMl = request.AmountMl,
            CreatedAt = _clock.UtcNow
        };

        _db.WaterLogs.Add(entity);
        await _db.SaveChangesAsync();

        return ToDto(entity);
    }

    /// <inheritdoc />
    public async Task<DailyWaterLogsResponseDto> GetDailyAsync(long userId, DateOnly? date)
    {
        var targetDate = date ?? _clock.Today;
        DailyLogDateRules.Validate(targetDate, _clock.Today);

        var entities = await _db.WaterLogs
            .AsNoTracking()
            .Where(w => w.UserId == userId && w.LogDate == targetDate)
            .OrderBy(w => w.CreatedAt)
            .ThenBy(w => w.WaterLogId)
            .ToListAsync();

        return new DailyWaterLogsResponseDto
        {
            Date = targetDate,
            TotalMl = entities.Sum(w => w.AmountMl),
            Items = entities.Select(ToDto).ToList()
        };
    }

    /// <inheritdoc />
    public async Task DeleteAsync(long userId, long waterLogId)
    {
        // Lọc theo cả userId: dòng của người khác được xử lý như không tồn tại (404).
        var entity = await _db.WaterLogs
            .FirstOrDefaultAsync(w => w.WaterLogId == waterLogId && w.UserId == userId);

        if (entity is null)
            throw new NotFoundException($"Lần uống nước với ID {waterLogId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        _db.WaterLogs.Remove(entity);
        await _db.SaveChangesAsync();
    }

    private static WaterLogItemResponseDto ToDto(WaterLog entity) => new()
    {
        WaterLogId = entity.WaterLogId,
        LogDate = entity.LogDate,
        AmountMl = entity.AmountMl,
        // Giá trị đọc từ SQL Server có Kind = Unspecified; đánh dấu UTC để JSON có hậu tố Z.
        CreatedAt = DateTime.SpecifyKind(entity.CreatedAt, DateTimeKind.Utc)
    };
}
