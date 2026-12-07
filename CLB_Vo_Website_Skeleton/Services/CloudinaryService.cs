using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using CLBVo.Models;
using Microsoft.Extensions.Options;

namespace CLBVo.Services;

public class CloudinaryService
{
    private readonly Cloudinary _cloudinary;
    private readonly string _folderPrefix;

    public CloudinaryService(IOptions<CloudinarySettings> config)
    {
        var settings = config.Value;
        var account = new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret);
        _cloudinary = new Cloudinary(account);
        _cloudinary.Api.Secure = true;
        _folderPrefix = NormalizeFolder(settings.FolderPrefix);
        if (string.IsNullOrEmpty(_folderPrefix))
            _folderPrefix = "clb-vo";
    }

    public async Task<string?> UploadAsync(IFormFile? file, string folder = "clb-vo")
    {
        if (file == null || file.Length == 0) return null;
        if (file.Length > 5 * 1024 * 1024)
            throw new InvalidOperationException("File không được vượt quá 5MB.");

        using var stream = file.OpenReadStream();
        return await UploadStreamAsync(stream, file.FileName, folder);
    }

    public async Task<string?> UploadFileAsync(string filePath, string folder = "clb-vo")
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        ValidateImageExtension(extension);
        if (new FileInfo(filePath).Length > 5 * 1024 * 1024)
            throw new InvalidOperationException("File không được vượt quá 5MB.");

        await using var stream = File.OpenRead(filePath);
        return await UploadStreamAsync(stream, Path.GetFileName(filePath), folder);
    }

    private async Task<string> UploadStreamAsync(Stream stream, string fileName, string folder)
    {
        ValidateImageExtension(Path.GetExtension(fileName).ToLowerInvariant());
        var uploadParams = new ImageUploadParams()
        {
            File = new FileDescription(fileName, stream),
            Folder = ResolveFolder(folder),
            UseFilename = true,
            UniqueFilename = true,
            Overwrite = false
        };

        var uploadResult = await _cloudinary.UploadAsync(uploadParams);

        if (uploadResult.Error != null)
            throw new InvalidOperationException($"Upload lên Cloudinary thất bại: {uploadResult.Error.Message}");

        return uploadResult.SecureUrl.ToString();
    }

    private string ResolveFolder(string folder)
    {
        var requested = NormalizeFolder(folder);
        var requestedParts = requested.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var prefixParts = _folderPrefix.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (requestedParts.Length >= prefixParts.Length
            && requestedParts.Take(prefixParts.Length)
                .SequenceEqual(prefixParts, StringComparer.OrdinalIgnoreCase))
        {
            return string.Join("/", requestedParts);
        }

        // Existing callers include the former hard-coded root; remove it before
        // applying the configured prefix so staging never becomes clb-vo/clb-vo.
        if (requestedParts.Length > 0 && string.Equals(requestedParts[0], "clb-vo", StringComparison.OrdinalIgnoreCase))
            requestedParts = requestedParts.Skip(1).ToArray();

        return string.Join("/", new[] { _folderPrefix }
            .Concat(requestedParts)
            .Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    private static string NormalizeFolder(string? folder) =>
        string.Join("/", (folder ?? string.Empty)
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static void ValidateImageExtension(string extension)
    {
        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        if (!allowedExtensions.Contains(extension))
            throw new InvalidOperationException("Chỉ chấp nhận file ảnh (jpg, jpeg, png, gif, webp).");
    }

    public async Task DeleteAsync(string? imageUrl)
    {
        if (string.IsNullOrEmpty(imageUrl)) return;

        try
        {
            var uri = new Uri(imageUrl);
            var pathParts = uri.AbsolutePath.Split('/');
            var uploadIndex = Array.IndexOf(pathParts, "upload");
            if (uploadIndex == -1) return;

            var publicIdWithVersion = string.Join("/", pathParts.Skip(uploadIndex + 2));
            var publicId = Path.ChangeExtension(publicIdWithVersion, null);

            var deleteParams = new DeletionParams(publicId);
            await _cloudinary.DestroyAsync(deleteParams);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Không thể xóa ảnh trên Cloudinary: {ex.Message}");
        }
    }
}