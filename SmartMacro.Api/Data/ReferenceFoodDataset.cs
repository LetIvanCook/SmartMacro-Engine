using System.Reflection;
using System.Text.Json;

namespace SmartMacro.Api.Data;

/// <summary>
/// Bộ dữ liệu thực phẩm tham chiếu dùng cho seeder. Số liệu dinh dưỡng tính trên 100 g phần ăn được.
/// </summary>
public sealed record ReferenceFoodDataset(
    string Source,
    string Citation,
    IReadOnlyList<string> Categories,
    IReadOnlyList<ReferenceFoodItem> Foods);

/// <summary>Một thực phẩm trong bộ dữ liệu tham chiếu.</summary>
/// <param name="Code">Mã số thực phẩm trong nguồn (VTN-FCT 2007: mã 4–5 chữ số, chữ số đầu là nhóm).</param>
/// <param name="EnergyCheckExempt">
/// true nếu năng lượng ghi trong sách lệch quá 5% so với 4P+4G+9L và đã được đánh dấu có chủ đích.
/// </param>
public sealed record ReferenceFoodItem(
    int Code,
    string Name,
    string Category,
    int PrintedPage,
    int PdfPage,
    decimal Kcal,
    decimal ProteinG,
    decimal FatG,
    decimal CarbsG,
    decimal? WastePct,
    string SourceRef,
    bool EnergyCheckExempt);

/// <summary>
/// Dữ liệu VTN-FCT 2007 (Viện Dinh dưỡng, Bảng thành phần thực phẩm Việt Nam, NXB Y học 2007).
/// File JSON được sinh bởi tools/vtn_fct/extract_vtn_fct.py và nhúng vào assembly (EmbeddedResource),
/// nên luôn có trong gói publish và không phụ thuộc thư mục làm việc. Xem docs/decisions/0001-vtn-fct-2007-reference-foods.md.
/// </summary>
public static class VtnFct2007Data
{
    public const string Source = "vtn_fct_2007";
    public const string ResourceName = "SmartMacro.Api.Data.Seed.vtn_fct_2007_foods.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Mở luồng đọc tài nguyên nhúng; ném lỗi nếu tài nguyên không có trong assembly.</summary>
    public static Stream OpenResource()
        => typeof(VtnFct2007Data).Assembly.GetManifestResourceStream(ResourceName)
           ?? throw new InvalidOperationException($"Không tìm thấy tài nguyên nhúng '{ResourceName}'.");

    public static ReferenceFoodDataset Load()
    {
        using var stream = OpenResource();
        var dataset = JsonSerializer.Deserialize<ReferenceFoodDataset>(stream, JsonOptions)
                      ?? throw new InvalidOperationException($"Tài nguyên '{ResourceName}' rỗng.");

        if (dataset.Source != Source || dataset.Foods is null || dataset.Categories is null)
        {
            throw new InvalidOperationException($"Tài nguyên '{ResourceName}' không đúng định dạng.");
        }

        return dataset;
    }
}
