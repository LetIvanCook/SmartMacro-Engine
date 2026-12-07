using FluentAssertions;
using SmartMacro.Api.Data;

namespace SmartMacro.Tests;

/// <summary>
/// Kiểm tra file dữ liệu MET nhúng trong assembly (S3-02). Danh sách kỳ vọng là đúng 13 dòng chủ dự án
/// đã đối chiếu với pacompendium.com; test chặn mọi thay đổi số MET, mã hay nhóm ngoài ý muốn.
/// </summary>
public class CompendiumActivityDataTests
{
    private static readonly ExerciseActivityDataset Dataset = Compendium2024Data.Load();

    // (mã Compendium, MET, nhóm) do chủ dự án cung cấp ngày 2026-12-07
    public static TheoryData<string, decimal, string> ExpectedActivities => new()
    {
        { "17190", 3.8m, "aerobic" },
        { "17220", 5.5m, "aerobic" },
        { "12020", 7.5m, "aerobic" },
        { "12030", 8.5m, "aerobic" },
        { "01010", 4.0m, "aerobic" },
        { "01030", 8.0m, "aerobic" },
        { "18240", 5.8m, "aerobic" },
        { "02068", 11.0m, "aerobic" },
        { "02054", 3.5m, "strength" },
        { "02022", 3.8m, "strength" },
        { "15030", 5.5m, "aerobic" },
        { "15610", 7.0m, "aerobic" },
        { "17131", 6.8m, "aerobic" },
    };

    [Fact]
    public void Resource_IsEmbeddedAndReadable()
    {
        typeof(Compendium2024Data).Assembly.GetManifestResourceNames()
            .Should().Contain(Compendium2024Data.ResourceName);

        using var stream = Compendium2024Data.OpenResource();
        stream.Length.Should().BeGreaterThan(0);

        Dataset.Source.Should().Be(Compendium2024Data.Source);
        Dataset.Citation.Should().Contain("2024 Adult Compendium of Physical Activities")
            .And.Contain("10.1016/j.jshs.2023.10.010");
    }

    [Fact]
    public void Dataset_HasExactlyThe13VerifiedActivities()
    {
        Dataset.Activities.Should().HaveCount(13);
        Dataset.Activities.Select(a => a.CompendiumCode)
            .Should().BeEquivalentTo(ExpectedActivities.Select(row => (string)row[0]));
    }

    [Theory]
    [MemberData(nameof(ExpectedActivities))]
    public void EveryVerifiedActivity_HasTheExactMetAndCategory(string code, decimal met, string category)
    {
        var activity = Dataset.Activities.Single(a => a.CompendiumCode == code);

        activity.Met.Should().Be(met);
        activity.Category.Should().Be(category);
    }

    [Fact]
    public void EveryActivity_HasAllFields_UniqueFiveDigitCode_AndMetAboveRest()
    {
        Dataset.Activities.Select(a => a.CompendiumCode).Should().OnlyHaveUniqueItems();

        foreach (var activity in Dataset.Activities)
        {
            activity.CompendiumCode.Should().MatchRegex("^[0-9]{5}$");
            activity.DescriptionEn.Should().NotBeNullOrWhiteSpace();
            activity.NameVi.Should().NotBeNullOrWhiteSpace();
            activity.Category.Should().BeOneOf(ExerciseCategories.Aerobic, ExerciseCategories.Strength);
            activity.SourceRef.Should().Be($"2024 Adult Compendium, mã {activity.CompendiumCode}");

            // MET thuần (MET − 1) phải dương thì mới tính được thời lượng
            activity.Met.Should().BeGreaterThan(1m);
        }
    }
}
