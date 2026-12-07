using System.Text.Json;

namespace SmartMacro.Api.Data;

/// <summary>
/// Bộ dữ liệu thực phẩm tham chiếu dùng cho seeder. Số liệu dinh dưỡng tính trên 100 g.
/// </summary>
public sealed record ReferenceFoodDataset(
    string Source,
    string Citation,
    IReadOnlyList<string> Categories,
    IReadOnlyList<ReferenceFoodItem> Foods);

/// <summary>Một thực phẩm trong bộ dữ liệu tham chiếu.</summary>
/// <param name="Code">
/// Mã thực phẩm trong nguồn. VTN-FCT 2007: mã 4–5 chữ số, chữ số đầu là nhóm.
/// USDA: mã nội bộ SmartMacro (= food_id trong DB cũ), không phải mã USDA.
/// </param>
/// <param name="PrintedPage">Trang in trong sách (chỉ VTN; 0 với USDA).</param>
/// <param name="PdfPage">Trang PDF (chỉ VTN; 0 với USDA).</param>
/// <param name="WastePct">Tỷ lệ thải bỏ (chỉ VTN; NULL với USDA).</param>
/// <param name="EnergyCheckExempt">
/// true nếu năng lượng lệch quá ngưỡng của bộ dữ liệu so với 4P+4G+9L và đã được đánh dấu có chủ đích.
/// </param>
/// <param name="FiberG">Xơ tiêu hóa (g/100 g) nếu nguồn có; VTN không có trường này nên luôn NULL.</param>
/// <param name="DuplicateOf">
/// Mã của mục chuẩn khi mục này trùng tên với mục khác trong cùng bộ dữ liệu. Seeder vẫn dùng mục này để nhận lại
/// dòng cũ, nhưng không chèn nó vào DB chưa có.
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
    bool EnergyCheckExempt,
    decimal? FiberG = null,
    int? DuplicateOf = null);

/// <summary>Đọc bộ dữ liệu tham chiếu từ tài nguyên nhúng trong assembly (EmbeddedResource).</summary>
internal static class EmbeddedReferenceData
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Mở luồng đọc tài nguyên nhúng; ném lỗi nếu tài nguyên không có trong assembly.</summary>
    public static Stream Open(string resourceName)
        => typeof(EmbeddedReferenceData).Assembly.GetManifestResourceStream(resourceName)
           ?? throw new InvalidOperationException($"Không tìm thấy tài nguyên nhúng '{resourceName}'.");

    public static ReferenceFoodDataset Load(string resourceName, string expectedSource)
    {
        using var stream = Open(resourceName);
        var dataset = JsonSerializer.Deserialize<ReferenceFoodDataset>(stream, JsonOptions)
                      ?? throw new InvalidOperationException($"Tài nguyên '{resourceName}' rỗng.");

        if (dataset.Source != expectedSource || dataset.Foods is null || dataset.Categories is null)
        {
            throw new InvalidOperationException($"Tài nguyên '{resourceName}' không đúng định dạng.");
        }

        return dataset;
    }
}

/// <summary>
/// Dữ liệu VTN-FCT 2007 (Viện Dinh dưỡng, Bảng thành phần thực phẩm Việt Nam, NXB Y học 2007).
/// File JSON được sinh bởi tools/vtn_fct/extract_vtn_fct.py và nhúng vào assembly (EmbeddedResource),
/// nên luôn có trong gói publish và không phụ thuộc thư mục làm việc. Xem docs/decisions/0001-vtn-fct-2007-reference-foods.md.
/// </summary>
public static class VtnFct2007Data
{
    public const string Source = "vtn_fct_2007";
    public const string ResourceName = "SmartMacro.Api.Data.Seed.vtn_fct_2007_foods.json";

    /// <summary>Mở luồng đọc tài nguyên nhúng; ném lỗi nếu tài nguyên không có trong assembly.</summary>
    public static Stream OpenResource() => EmbeddedReferenceData.Open(ResourceName);

    public static ReferenceFoodDataset Load() => EmbeddedReferenceData.Load(ResourceName, Source);
}

/// <summary>
/// Dữ liệu USDA lấy từ bảng foods (source='usda') của DB cũ SmartMacroEngine. Bộ dữ liệu và phiên bản USDA
/// CHƯA XÁC ĐỊNH; mã là mã nội bộ SmartMacro. File JSON được sinh bởi tools/usda_foods/build_usda_seed.py và nhúng
/// vào assembly. Xem docs/decisions/0003-usda-reference-foods.md.
/// </summary>
public static class UsdaFoodsData
{
    public const string Source = "usda";
    public const string ResourceName = "SmartMacro.Api.Data.Seed.usda_foods.json";

    /// <summary>Mở luồng đọc tài nguyên nhúng; ném lỗi nếu tài nguyên không có trong assembly.</summary>
    public static Stream OpenResource() => EmbeddedReferenceData.Open(ResourceName);

    public static ReferenceFoodDataset Load() => EmbeddedReferenceData.Load(ResourceName, Source);
}
