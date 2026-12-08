using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.AspNetCore;
using Serilog.Core;
using Serilog.Events;
using SmartMacro.Api.DTOs;

namespace SmartMacro.Tests.IntegrationTests;

/// <summary>
/// SEC-01: UseSerilogRequestLogging phải đứng ngoài UseExceptionHandler.
/// Nếu đứng trong, middleware của Serilog thấy exception trước khi GlobalExceptionHandler đổi nó thành 4xx,
/// nên ghi dòng "HTTP ... responded 500" ở mức Error dù client nhận 404.
/// </summary>
public class RequestLoggingOrderTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string RequestPath = "/api/daily-targets/today";

    private readonly CustomWebApplicationFactory _factory;

    public RequestLoggingOrderTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    /// <summary>Sink tự viết, chỉ giữ sự kiện trong bộ nhớ để test đọc lại (không thêm package).</summary>
    private sealed class CollectingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }

    [Fact]
    public async Task HandledNotFoundException_IsLoggedWithFinalStatus404_NotError500()
    {
        // Arrange: logger riêng cho middleware request logging, ghi vào sink của test
        var sink = new CollectingSink();
        var requestLogger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .WriteTo.Sink(sink)
            .CreateLogger();

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
                services.Configure<RequestLoggingOptions>(options => options.Logger = requestLogger));
        }).CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Email = $"reqlog_{Guid.NewGuid():N}@example.com",
            Password = "Password123!",
            FullName = "Request Logging User",
            DateOfBirth = new DateOnly(1995, 6, 15),
            BiologicalSex = "male",
            ActivityLevel = "moderate",
            GoalType = "maintenance"
        });
        register.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await register.Content.ReadFromJsonAsync<AuthResponseDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        // Act: người dùng mới chưa có mục tiêu hôm nay -> service ném NotFoundException -> 404
        var response = await client.GetAsync(RequestPath);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var completion = sink.Events.Should().ContainSingle(e =>
            e.Properties.ContainsKey("RequestPath") &&
            e.Properties["RequestPath"].ToString() == $"\"{RequestPath}\"").Subject;

        completion.Properties["StatusCode"].ToString().Should().Be("404");
        completion.Level.Should().Be(LogEventLevel.Information);
        completion.Exception.Should().BeNull();
    }
}
