using System;
using System.Collections.Generic;

namespace SmartMacro.Api.Models;

public partial class Food
{
    public long FoodId { get; set; }

    public short? CategoryId { get; set; }

    public string FoodName { get; set; } = null!;

    public string? Barcode { get; set; }

    public decimal KcalPer100g { get; set; }

    public decimal ProteinGPer100g { get; set; }

    public decimal CarbsGPer100g { get; set; }

    public decimal FatGPer100g { get; set; }

    public decimal? FiberGPer100g { get; set; }

    public bool IsVerified { get; set; }

    public string Source { get; set; } = null!;

    /// <summary>
    /// Mã thực phẩm trong nguồn dữ liệu tham chiếu (ví dụ mã số trong VTN-FCT 2007).
    /// Cùng với <see cref="Source"/> tạo thành khóa tự nhiên cho seeder; NULL với món người dùng tạo.
    /// </summary>
    public int? SourceFoodCode { get; set; }

    /// <summary>Trích dẫn ngắn tới nguồn, ví dụ "VTN-FCT 2007, tr.4; thải bỏ 0%".</summary>
    public string? SourceRef { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual FoodCategory? Category { get; set; }

    public virtual User? CreatedByNavigation { get; set; }

    public virtual ICollection<MealLog> MealLogs { get; set; } = new List<MealLog>();

    public virtual ICollection<UserFoodInventory> UserFoodInventories { get; set; } = new List<UserFoodInventory>();
}
