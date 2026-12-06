namespace SmartMacro.Tests.Helpers;

/// <summary>Đồng hồ giả tự viết (không dùng package Microsoft.Extensions.TimeProvider.Testing).</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
}
