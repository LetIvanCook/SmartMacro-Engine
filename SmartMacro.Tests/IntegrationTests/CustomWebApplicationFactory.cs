using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartMacro.Api.Models;

namespace SmartMacro.Tests.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private DbConnection? _connection;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartMacroDbContext>();
        db.Database.EnsureCreated();

        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<SmartMacroDbContext>));

            if (dbContextDescriptor != null)
            {
                services.Remove(dbContextDescriptor);
            }

            // EF Core 9/10 registers IDbContextOptionsConfiguration<TContext> in addition to DbContextOptions<TContext>.
            // Remove it so the SQL Server provider configured in Program.cs does not conflict with SQLite in tests.
            var dbContextConfigDescriptors = services
                .Where(d => d.ServiceType == typeof(IDbContextOptionsConfiguration<SmartMacroDbContext>))
                .ToList();

            foreach (var descriptor in dbContextConfigDescriptors)
            {
                services.Remove(descriptor);
            }

            var dbConnectionDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbConnection));

            if (dbConnectionDescriptor != null)
            {
                services.Remove(dbConnectionDescriptor);
            }

            // Create open SqliteConnection so in-memory database persists across requests
            if (_connection == null)
            {
                _connection = new SqliteConnection("DataSource=:memory:");
                _connection.Open();
            }

            services.AddSingleton<DbConnection>(_connection);

            services.AddDbContext<SmartMacroDbContext>((container, options) =>
            {
                options.UseSqlite(_connection);
            });
        });
        
        builder.ConfigureAppConfiguration((context, configBuilder) => 
        {
            var config = new Dictionary<string, string?>
            {
                {"Jwt:Key", "TestSuperSecretKeyForJwtTokens123!@#"},
                {"Jwt:Issuer", "TestIssuer"},
                {"Jwt:Audience", "TestAudience"},
                {"Jwt:ExpireDays", "1"},
                // Test chạy ở Development nên seeder mặc định bật; tắt để không chạy trước EnsureCreated
                // và không làm lệch các test đếm số món. Seeder có test riêng (ReferenceDataSeederTests).
                {"Database:SeedReferenceData", "false"},
                {"Cors:AllowedOrigins:0", "https://app.smartmacro.example.com"},
                {"Cors:AllowedOrigins:1", "http://localhost:3000"}
            };
            configBuilder.AddInMemoryCollection(config);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection?.Dispose();
    }
}
