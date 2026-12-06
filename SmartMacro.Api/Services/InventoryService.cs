using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using SmartMacro.Api.DTOs;
using SmartMacro.Api.Exceptions;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;

namespace SmartMacro.Api.Services;

public class InventoryService : IInventoryService
{
    private readonly SmartMacroDbContext _db;
    private readonly IMapper _mapper;
    private readonly IAppClock _clock;

    public InventoryService(SmartMacroDbContext db, IMapper mapper, IAppClock clock)
    {
        _db = db;
        _clock = clock;
        _mapper = mapper;
    }

    public async Task<List<InventoryItemResponseDto>> GetMyInventoryAsync(long userId)
    {
        return await _db.UserFoodInventories
            .Where(i => i.UserId == userId)
            .ProjectTo<InventoryItemResponseDto>(_mapper.ConfigurationProvider)
            .ToListAsync();
    }

    public async Task<InventoryItemResponseDto> AddItemAsync(long userId, CreateInventoryItemRequestDto request)
    {
        if (request.QuantityGrams <= 0)
            throw new ArgumentException("Số lượng phải lớn hơn 0.");

        var foodExists = await _db.Foods.AnyAsync(f => f.FoodId == request.FoodId);
        if (!foodExists)
            throw new NotFoundException($"Thực phẩm với ID {request.FoodId} không tồn tại.");

        if (request.ExpiryDate.HasValue && request.ExpiryDate.Value < _clock.Today)
            throw new ArgumentException("Hạn sử dụng không được nằm trong quá khứ.");

        // Check for existing item with matching ExpiryDate to merge, respecting unique constraint on (UserId, FoodId, ExpiryDate)
        var existingItem = await _db.UserFoodInventories
            .FirstOrDefaultAsync(i => i.UserId == userId && i.FoodId == request.FoodId && i.ExpiryDate == request.ExpiryDate);

        long inventoryIdToReturn;

        if (existingItem != null)
        {
            existingItem.QuantityGrams += request.QuantityGrams;
            existingItem.UpdatedAt = _clock.UtcNow;
            inventoryIdToReturn = existingItem.InventoryId;
        }
        else
        {
            var newItem = new UserFoodInventory
            {
                UserId = userId,
                FoodId = request.FoodId,
                QuantityGrams = request.QuantityGrams,
                ExpiryDate = request.ExpiryDate,
                UpdatedAt = _clock.UtcNow
            };
            _db.UserFoodInventories.Add(newItem);
            await _db.SaveChangesAsync(); // Cần save để lấy ID trước khi return
            inventoryIdToReturn = newItem.InventoryId;
        }

        await _db.SaveChangesAsync();

        // Tải lại bằng ProjectTo để trả về đủ FoodName và Macro
        return await GetInventoryItemDtoAsync(userId, inventoryIdToReturn);
    }

    public async Task<InventoryItemResponseDto> UpdateItemAsync(long userId, long itemId, UpdateInventoryItemRequestDto request)
    {
        if (request.QuantityGrams <= 0)
            throw new ArgumentException("Số lượng phải lớn hơn 0.");

        var item = await _db.UserFoodInventories
            .FirstOrDefaultAsync(i => i.InventoryId == itemId && i.UserId == userId);

        if (item == null)
            throw new NotFoundException($"Mục kho với ID {itemId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        if (request.ExpiryDate.HasValue && request.ExpiryDate.Value < _clock.Today)
            throw new ArgumentException("Hạn sử dụng không được nằm trong quá khứ.");

        // Check for conflicts if ExpiryDate is updated
        if (item.ExpiryDate != request.ExpiryDate)
        {
            var conflictExists = await _db.UserFoodInventories
                .AnyAsync(i => i.UserId == userId && i.FoodId == item.FoodId && i.ExpiryDate == request.ExpiryDate && i.InventoryId != itemId);

            if (conflictExists)
                throw new ConflictException("Đã tồn tại một lô thực phẩm khác với cùng hạn sử dụng này trong kho của bạn.");
        }

        item.QuantityGrams = request.QuantityGrams;
        item.ExpiryDate = request.ExpiryDate;
        item.UpdatedAt = _clock.UtcNow;

        await _db.SaveChangesAsync();

        return await GetInventoryItemDtoAsync(userId, itemId);
    }

    public async Task DeleteItemAsync(long userId, long itemId)
    {
        var item = await _db.UserFoodInventories
            .FirstOrDefaultAsync(i => i.InventoryId == itemId && i.UserId == userId);

        if (item == null)
            throw new NotFoundException($"Mục kho với ID {itemId} không tồn tại hoặc không thuộc về người dùng hiện tại.");

        _db.UserFoodInventories.Remove(item);
        await _db.SaveChangesAsync();
    }

    private async Task<InventoryItemResponseDto> GetInventoryItemDtoAsync(long userId, long inventoryId)
    {
        return await _db.UserFoodInventories
            .Where(i => i.InventoryId == inventoryId && i.UserId == userId)
            .ProjectTo<InventoryItemResponseDto>(_mapper.ConfigurationProvider)
            .FirstAsync();
    }
}
