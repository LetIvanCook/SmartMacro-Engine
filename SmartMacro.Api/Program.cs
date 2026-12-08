using System.Net;
using System.Text;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SmartMacro.Api.Configuration;
using SmartMacro.Api.Data;
using SmartMacro.Api.Engines;
using SmartMacro.Api.Interfaces;
using SmartMacro.Api.Models;
using SmartMacro.Api.Options;
using SmartMacro.Api.Services;
using Microsoft.AspNetCore.RateLimiting;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithEnvironmentName()
        .Enrich.WithProperty("Application", "SmartMacroEngine")
        .WriteTo.Console(new Serilog.Formatting.Json.JsonFormatter());

    // File log tương đối chỉ bật qua cấu hình FileLogging:Enabled (tắt ở Production/Azure).
    if (StartupSettings.IsFileLoggingEnabled(context.Configuration))
    {
        configuration.WriteTo.File(
            path: "logs/smartmacro-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14);
    }
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

// ── DbContext & AutoMapper ──────────────────────────────────────
builder.Services.AddDbContext<SmartMacroDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        StartupSettings.ConfigureSqlServer));
builder.Services.AddAutoMapper(cfg => { }, typeof(Program));

// ── Options Configuration ──────────────────────────────────────
builder.Services.AddOptions<AnthropicOptions>()
    .Bind(builder.Configuration.GetSection(AnthropicOptions.SectionName))
    .ValidateDataAnnotations();
builder.Services.AddOptions<ResearchOptions>()
    .Bind(builder.Configuration.GetSection(ResearchOptions.SectionName))
    .ValidateDataAnnotations();

// ── Health Checks Configuration ────────────────────────────────
builder.Services.AddHealthChecks()
    .AddDbContextCheck<SmartMacroDbContext>(tags: new[] { "ready" });

// ── Data Protection Configuration ──────────────────────────────
var dpKeysFolder = builder.Configuration["DataProtection:KeysFolder"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "dp-keys");
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dpKeysFolder))
    .SetApplicationName("SmartMacroEngine");

// ── Authentication & JWT ────────────────────────────────────────
var jwtSettings = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!))
    };
});

// ── Swagger Configuration ───────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "SmartMacro API", Version = "v1" });

    // Cấu hình truyền JWT Token vào Header (Nút Authorize)
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Nhập 'Bearer' [khoảng trắng] và chuỗi token của bạn vào ô bên dưới.\r\n\r\nVí dụ: \"Bearer eyJhbGci...\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

// ── Service Layer Registration ──────────────────────────────────
builder.Services.AddAppClock(builder.Configuration);
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IMacroOptimizationEngine, MacroOptimizationEngine>();
builder.Services.AddSingleton<IEnergyCalculator, EnergyCalculator>();
builder.Services.AddScoped<IOptimizationService, OptimizationService>();
builder.Services.AddScoped<IFoodService, FoodService>();
builder.Services.AddScoped<IFoodCategoryService, FoodCategoryService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IDailyTargetService, DailyTargetService>();
builder.Services.AddScoped<IMealLogService, MealLogService>();
builder.Services.AddScoped<IBodyMetricService, BodyMetricService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddSingleton(_ => Compendium2024Data.Load());
builder.Services.AddSingleton<IWorkoutSuggestionEngine, WorkoutSuggestionEngine>();
builder.Services.AddScoped<IWorkoutSuggestionService, WorkoutSuggestionService>();
builder.Services.AddSingleton<IMacroRecommendationEngine, MacroRecommendationEngine>();
builder.Services.AddScoped<INutritionTargetService, NutritionTargetService>();
builder.Services.AddScoped<IWaterLogService, WaterLogService>();
builder.Services.AddScoped<IDailyCheckinService, DailyCheckinService>();
builder.Services.AddScoped<IExerciseLogService, ExerciseLogService>();
builder.Services.AddScoped<ReferenceDataSeeder>();
builder.Services.AddHttpClient<IClaudeService, ClaudeService>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<AnthropicOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
})
.AddResilienceHandler("claude-resilience", pipeline =>
{
    pipeline.AddRetry(new HttpRetryStrategyOptions
    {
        MaxRetryAttempts = 3,
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
            .Handle<HttpRequestException>()
            .Handle<TimeoutRejectedException>()
            .HandleResult(response => response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
    });
});

// ── Competitor Research & Caching ──────────────────────────────
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITargetUrlValidator, TargetUrlValidator>();
builder.Services.AddSingleton<IPageContentFetcher, PlaywrightPageContentFetcher>();
builder.Services.AddScoped<ICompetitorResearchService, CompetitorResearchService>();
builder.Services.AddSingleton<ICompetitorResearchHistoryStore, CompetitorResearchHistoryStore>();
builder.Services.AddSingleton<CompetitorResearchBackgroundService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<CompetitorResearchBackgroundService>());
builder.Services.AddSingleton<ICompetitorResearchScheduler>(sp => sp.GetRequiredService<CompetitorResearchBackgroundService>());

// ── Exception Handling ──────────────────────────────────────────
builder.Services.AddExceptionHandler<SmartMacro.Api.Middleware.GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ── Rate Limiting ───────────────────────────────────────────────
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("AuthPolicy", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("research", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// ── CORS Configuration ──────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("ProductionCors", policy =>
    {
        var allowedOrigins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];

        // Explicitly ensure Vite dev origin is permitted in development
        if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment())
        {
            allowedOrigins = new[] { "http://localhost:5173", "http://localhost:3000" };
        }

        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// ── Forwarded Headers (Reverse Proxy Support) ───────────────────
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
// Request logging đứng ngoài UseExceptionHandler để ghi status cuối cùng (404/400...), không phải 500 + Error.
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("CorrelationId", httpContext.TraceIdentifier);
    };
});
app.UseExceptionHandler(); // Trước mọi middleware còn lại, ngay sau request logging

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("ProductionCors");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

try
{
    // ── Fail-fast: cấu hình bắt buộc (chỉ ở môi trường khác Development) ──
    StartupConfigurationValidator.EnsureValid(app.Configuration, app.Environment);

    // ── Fail-fast: múi giờ (thiếu tzdata trên Linux sẽ dừng app ngay, không đợi request đầu tiên) ──
    app.Services.GetRequiredService<IAppClock>();

    // ── Auto-apply EF Core Migrations (cờ Database:AutoMigrateOnStartup) ──
    if (StartupSettings.ResolveAutoMigrate(app.Configuration, app.Environment))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartMacroDbContext>();
        if (db.Database.IsSqlServer())
        {
            try
            {
                db.Database.Migrate();
            }
            catch (Exception ex)
            {
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
                logger.LogError(ex, "Không thể tự động Migrate Database. Hãy đảm bảo SQL Server đang chạy và ConnectionString hợp lệ.");

                // Ngoài Development không chạy tiếp với schema cũ.
                if (!app.Environment.IsDevelopment())
                {
                    throw;
                }
            }
        }
    }

    // ── Seed dữ liệu tham chiếu VTN-FCT 2007 (cờ Database:SeedReferenceData), chạy SAU migrate ──
    // Cờ tắt thì không mở kết nối DB. Ngoài Development, lỗi seed được log rồi ném lại.
    ReferenceDataStartup.SeedIfEnabledAsync(app.Services, app.Configuration, app.Environment)
        .GetAwaiter().GetResult();

    Log.Information("Starting SmartMacro API host...");
    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    // Thoát với mã khác 0 để App Service/Docker nhận biết khởi động thất bại.
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
