using CLBVo.Data;
using CLBVo.Middleware;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Sentry;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

static bool IsMissingOrPlaceholder(string? value) =>
    string.IsNullOrWhiteSpace(value)
    || value.Contains("YOUR_", StringComparison.OrdinalIgnoreCase)
    || value.Contains("REPLACE_WITH_", StringComparison.OrdinalIgnoreCase);

if (IsMissingOrPlaceholder(builder.Configuration["JwtSecret"]))
    throw new InvalidOperationException("LỖI BẢO MẬT: Cần cấu hình JwtSecret bằng User Secrets (dotnet user-secrets set \"JwtSecret\" \"<secret-dai-ngau-nhien-it-nhat-32-ky-tu>\") hoặc biến môi trường JwtSecret. Tuyệt đối không hardcode secret vào source code/appsettings.json đã commit.");

// JwtSecret dùng làm khóa HMAC-SHA256: yêu cầu tối thiểu 32 ký tự (256-bit).
// Chỉ kiểm tra ĐỘ DÀI — TUYỆT ĐỐI không log giá trị secret.
if (builder.Configuration["JwtSecret"]!.Length < 32)
    throw new InvalidOperationException("LỖI BẢO MẬT: JwtSecret phải có ít nhất 32 ký tự. Tạo secret ngẫu nhiên dài (vd: [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))).");

// Kiểm tra cấu hình môi trường Production
if (!builder.Environment.IsDevelopment())
{
    var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
    var cloudName = builder.Configuration["CloudinarySettings:CloudName"];
    var cloudApiKey = builder.Configuration["CloudinarySettings:ApiKey"];
    var cloudApiSecret = builder.Configuration["CloudinarySettings:ApiSecret"];
    if (IsMissingOrPlaceholder(connStr))
        throw new InvalidOperationException("LỖI BẢO MẬT: Chưa cấu hình ConnectionStrings__DefaultConnection trong biến môi trường.");
    if (IsMissingOrPlaceholder(cloudName) || IsMissingOrPlaceholder(cloudApiKey) || IsMissingOrPlaceholder(cloudApiSecret))
        throw new InvalidOperationException("LỖI BẢO MẬT: Cần cấu hình CloudinarySettings__CloudName, CloudinarySettings__ApiKey và CloudinarySettings__ApiSecret.");
}

// Cấu hình ForwardedHeaders để lấy đúng IP khi chạy sau proxy (Render, Nginx, v.v.)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllersWithViews(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<AiChatService>();
builder.Services.AddScoped<AdminAiService>();
builder.Services.AddScoped<IAiUserContextService, AiUserContextService>();
builder.Services.AddScoped<IAiToolService, AiToolService>();
builder.Services.AddScoped<AiConversationStore>();
builder.Services.AddScoped<AiFaqService>();
builder.Services.AddScoped<AiAuditLogService>();
builder.Services.AddScoped<SubscriptionActivationService>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<AiAssistantService>();
builder.Services.AddScoped<InventoryLedgerService>();
builder.Services.AddScoped<DiscountService>();
builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<LegacyUploadMigrationService>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>("database", tags: new[] { "ready" });

builder.Services.AddDataProtection()
    .SetApplicationName("CLBVo")
    .PersistKeysToDbContext<AppDbContext>();

var sentryDsn = builder.Configuration["Sentry:Dsn"];
if (!string.IsNullOrWhiteSpace(sentryDsn) && !IsMissingOrPlaceholder(sentryDsn))
{
    if (!Uri.TryCreate(sentryDsn, UriKind.Absolute, out var sentryUri)
        || sentryUri.Scheme != Uri.UriSchemeHttps)
    {
        throw new InvalidOperationException("Sentry:Dsn phải là một URL HTTPS hợp lệ.");
    }

    builder.WebHost.UseSentry((Sentry.AspNetCore.SentryAspNetCoreOptions options) =>
    {
        options.Dsn = sentryDsn;
        options.SendDefaultPii = false;
        options.SetBeforeSend(sentryEvent =>
        {
            sentryEvent.Request = null!;
            sentryEvent.User = null!;
            return sentryEvent;
        });
    });
}

// SIGNALR
builder.Services.AddSignalR();

// BACKGROUND SERVICE
builder.Services.AddHostedService<NotificationBackgroundService>();
builder.Services.AddHostedService<RetentionCleanupBackgroundService>();

// SESSION — dùng cho CAPTCHA
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".CLBVo.Session";
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (!builder.Environment.IsDevelopment())
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

// RATE LIMITING (Phân vùng theo IP)
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("RegistrationPolicy", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            })
    );

    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        await context.HttpContext.Response.WriteAsync("Bạn thao tác quá nhanh. Vui lòng thử lại sau 1 phút.", token);
    };
});

builder.Services.Configure<CloudinarySettings>(
    builder.Configuration.GetSection("CloudinarySettings"));
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));
builder.Services.AddScoped<CloudinaryService>();
builder.Services.AddScoped<FileUploadService>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<IEmailService, EmailService>();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true; // Cần cho SignalR định danh User
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 10;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.SignIn.RequireConfirmedAccount = false;

    // LOCKOUT: Sai 5 lần khóa 10 phút
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (!builder.Environment.IsDevelopment())
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

var app = builder.Build();

// Gọi UseForwardedHeaders NGAY ĐẦU pipeline
app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

if (app.Environment.IsStaging())
{
    app.Use(async (context, next) =>
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow, noarchive";
        if (string.Equals(context.Request.Path.Value, "/robots.txt", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("User-agent: *\nDisallow: /\n");
            return;
        }

        await next();
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseRateLimiter();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AccountSecurityMiddleware>();

// MAP SIGNALR HUB
app.MapHub<CLBVo.Hubs.NotificationHub>("/notificationHub");
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => false
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

if (args.Contains("--migrate-uploads-to-cloudinary", StringComparer.OrdinalIgnoreCase))
{
    var executeMigration = args.Contains("--execute", StringComparer.OrdinalIgnoreCase);
    using var scope = app.Services.CreateScope();
    var migration = scope.ServiceProvider.GetRequiredService<LegacyUploadMigrationService>();
    await migration.RunAsync(executeMigration);
    return;
}

// Apply database changes only when explicitly enabled after a database backup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseMigration");
    var pendingMigrations = await db.Database.GetPendingMigrationsAsync();
    var pendingMigrationList = pendingMigrations.ToList();
    if (pendingMigrationList.Count > 0)
    {
        logger.LogInformation("Found {Count} pending database migrations: {Migrations}",
            pendingMigrationList.Count, string.Join(", ", pendingMigrationList));
        if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            await db.Database.MigrateAsync();
        else
            throw new InvalidOperationException(
                "Database migrations are pending. Back up the database, apply the generated EF migration, then restart the application.");
    }
}

// SEED TRAINING PACKAGES (Từ hình ảnh Poster)
try
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!db.TrainingPackages.Any())
        {
            db.TrainingPackages.AddRange(
                new TrainingPackage
                {
                    Name = "Gói Cơ Bản",
                    SessionsPerWeek = "3 buổi/tuần",
                    PricePerMonth = 399000,
                    Benefits = "Tập luyện bài bản\nHướng dẫn kỹ thuật cơ bản\nCải thiện thể lực, sức khỏe",
                    Bonus3Months = "Bộ đồng phục CLB (trị giá 180K)",
                    Bonus6Months = "Tặng găng tập (trị giá 320K)",
                    Bonus12Months = "Đồng phục + găng tập (trị giá 500K)",
                    SortOrder = 1
                },
                new TrainingPackage
                {
                    Name = "Gói Nâng Cao",
                    SessionsPerWeek = "4 buổi/tuần",
                    PricePerMonth = 499000,
                    Benefits = "Tập luyện bài bản\nHướng dẫn kỹ thuật cao\nCải thiện thể lực, sức khỏe",
                    Bonus3Months = "Bộ đồng phục CLB (trị giá 180K)",
                    Bonus6Months = "Tặng găng tập (trị giá 320K)",
                    Bonus12Months = "Đồng phục + găng tập (trị giá 500K)",
                    SortOrder = 2
                }
            );
            db.SaveChanges();
        }
    }
}
catch (Exception seedEx)
{
    // Trước đây là catch rỗng: seed gói tập lỗi mà app vẫn chạy, bảng gói trống không ai biết.
    // Giờ log rõ để vận hành phát hiện ngay; app vẫn khởi động (seed là dữ liệu mẫu khởi tạo,
    // không phải điều kiện sống còn — migration/readiness mới là cổng chặn thật).
    app.Logger.LogError(seedEx, "Seed gói tập mẫu thất bại. Kiểm tra kết nối DB/migration rồi khởi động lại.");
}
await CLBVo.Services.DbSeeder.SeedAsync(app.Services);
app.Run();
