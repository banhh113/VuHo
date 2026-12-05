using CLBVo.Data;
using CLBVo.Middleware;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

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
    throw new InvalidOperationException("LỖI BẢO MẬT: Cần cấu hình JwtSecret bằng User Secrets hoặc biến môi trường.");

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
builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// SIGNALR
builder.Services.AddSignalR();

// BACKGROUND SERVICE
builder.Services.AddHostedService<NotificationBackgroundService>();

// SESSION — dùng cho CAPTCHA
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".CLBVo.Session";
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
    options.Password.RequiredLength = 6;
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
});

var app = builder.Build();

// Gọi UseForwardedHeaders NGAY ĐẦU pipeline
app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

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
app.Use(async (ctx, next) =>
{
    if (string.Equals(ctx.Request.Path.Value, "/health", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.ContentType = "application/json";
        ctx.Response.StatusCode = StatusCodes.Status200OK;
        await ctx.Response.WriteAsync("{\"status\":\"ok\"}");
        return;
    }

    await next();
});
app.UseAuthorization();

// MAP SIGNALR HUB
app.MapHub<CLBVo.Hubs.NotificationHub>("/notificationHub");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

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
catch { }
await CLBVo.Services.DbSeeder.SeedAsync(app.Services);
app.Run();