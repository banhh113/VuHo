using System.Reflection;
using CLBVo.Data;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public sealed class LegacyUploadMigrationService
{
    private static readonly (Type EntityType, string PropertyName, bool IgnoreQueryFilters)[] Targets =
    [
        (typeof(Member), nameof(Member.AvatarUrl), true),
        (typeof(Product), nameof(Product.ImageUrl), true),
        (typeof(Post), nameof(Post.ImageUrl), false),
        (typeof(Tournament), nameof(Tournament.ImageUrl), false),
        (typeof(GalleryImage), nameof(GalleryImage.ImageUrl), false),
        (typeof(ClubInfo), nameof(ClubInfo.ImageUrl), false),
        (typeof(ClubEvent), nameof(ClubEvent.ImageUrl), false),
        (typeof(BankAccount), nameof(BankAccount.QrImageUrl), false),
        (typeof(PackagePayment), nameof(PackagePayment.QrImageUrl), false)
    ];

    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;
    private readonly string _uploadsRoot;

    public LegacyUploadMigrationService(
        AppDbContext db,
        CloudinaryService cloudinary,
        IWebHostEnvironment environment)
    {
        _db = db;
        _cloudinary = cloudinary;
        _uploadsRoot = Path.GetFullPath(Path.Combine(environment.WebRootPath, "uploads"));
    }

    public async Task<int> RunAsync(bool execute, CancellationToken cancellationToken = default)
    {
        var method = GetType().GetMethod(nameof(MigrateEntityAsync), BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Không tìm thấy thao tác chuyển đổi ảnh cũ.");
        var candidateCount = 0;

        foreach (var target in Targets)
        {
            var task = (Task<int>)method.MakeGenericMethod(target.EntityType)
                .Invoke(this, [target.PropertyName, target.IgnoreQueryFilters, execute, cancellationToken])!;
            candidateCount += await task;
        }

        Console.WriteLine(execute
            ? $"Hoàn tất chuyển đổi {candidateCount} ảnh URL /uploads/."
            : $"Chế độ xem trước: tìm thấy {candidateCount} URL /uploads/. Chạy lại với --execute để tải lên và cập nhật DB.");
        return candidateCount;
    }

    private async Task<int> MigrateEntityAsync<TEntity>(
        string propertyName,
        bool ignoreQueryFilters,
        bool execute,
        CancellationToken cancellationToken) where TEntity : class
    {
        IQueryable<TEntity> query = _db.Set<TEntity>();
        if (ignoreQueryFilters)
            query = query.IgnoreQueryFilters();

        var records = await query
            .Where(entity =>
                EF.Property<string?>(entity, propertyName) != null
                && EF.Property<string?>(entity, propertyName)!.StartsWith("/uploads/"))
            .ToListAsync(cancellationToken);
        var migratedCount = 0;

        foreach (var record in records)
        {
            var entry = _db.Entry(record);
            var property = entry.Property<string?>(propertyName);
            var legacyUrl = property.CurrentValue!;

            if (!execute)
                continue;

            var localPath = ResolveLocalFile(legacyUrl);
            if (!File.Exists(localPath))
            {
                Console.Error.WriteLine($"Bỏ qua vì không tìm thấy tệp: {legacyUrl}");
                continue;
            }

            var cloudinaryUrl = await _cloudinary.UploadFileAsync(localPath, "clb-vo/migrated-uploads");
            if (string.IsNullOrWhiteSpace(cloudinaryUrl))
            {
                Console.Error.WriteLine($"Bỏ qua vì Cloudinary không trả URL: {legacyUrl}");
                continue;
            }

            property.CurrentValue = cloudinaryUrl;
            await _db.SaveChangesAsync(cancellationToken);
            migratedCount++;
            Console.WriteLine($"Đã cập nhật {typeof(TEntity).Name}.{propertyName}: {legacyUrl}");
        }

        return execute ? migratedCount : records.Count;
    }

    private string ResolveLocalFile(string legacyUrl)
    {
        var path = legacyUrl;
        if (!legacyUrl.StartsWith("/", StringComparison.Ordinal)
            && Uri.TryCreate(legacyUrl, UriKind.Absolute, out var absoluteUri)
            && (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            path = absoluteUri.AbsolutePath;
        }

        path = Uri.UnescapeDataString(path.Split('?', '#')[0]);
        if (!path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"URL không nằm trong /uploads/: {legacyUrl}");

        var relativePath = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_uploadsRoot, "..", relativePath));
        var uploadsPrefix = _uploadsRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(uploadsPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Đường dẫn ảnh không hợp lệ: {legacyUrl}");

        return fullPath;
    }
}
