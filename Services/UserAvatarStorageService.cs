using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Processing;

namespace RazorDemo.Services;

public class UserAvatarStorageService
{
    private const int AvatarSize = 320;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly IWebHostEnvironment _environment;

    public UserAvatarStorageService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<string> SaveAvatarAsync(int userId, IFormFile avatarFile, CancellationToken cancellationToken = default)
    {
        if (avatarFile is null || avatarFile.Length == 0)
        {
            throw new InvalidOperationException("Vui lòng chọn ảnh đại diện hợp lệ.");
        }

        var extension = Path.GetExtension(avatarFile.FileName);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Ảnh đại diện chỉ hỗ trợ định dạng JPG, PNG hoặc WEBP.");
        }

        var avatarDirectory = GetAvatarDirectory();
        Directory.CreateDirectory(avatarDirectory);
        DeleteExistingAvatarFiles(userId, avatarDirectory);

        var normalizedExtension = extension.ToLowerInvariant();
        var fileName = BuildAvatarFileName(userId, normalizedExtension);
        var filePath = Path.Combine(avatarDirectory, fileName);

        await using var inputStream = avatarFile.OpenReadStream();

        try
        {
            using var image = await Image.LoadAsync(inputStream, cancellationToken);
            image.Mutate(context => context.AutoOrient().Resize(new ResizeOptions
            {
                Mode = ResizeMode.Crop,
                Size = new Size(AvatarSize, AvatarSize)
            }));

            await image.SaveAsync(filePath, cancellationToken);
        }
        catch (UnknownImageFormatException)
        {
            throw new InvalidOperationException("Tệp tải lên không phải là ảnh hợp lệ.");
        }

        return BuildAvatarUrl(fileName);
    }

    public string? GetAvatarUrl(int userId)
    {
        var avatarDirectory = GetAvatarDirectory();
        if (!Directory.Exists(avatarDirectory))
        {
            return null;
        }

        var avatarFile = Directory
            .EnumerateFiles(avatarDirectory, $"user-{userId}.*", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .FirstOrDefault(fileName => !string.IsNullOrWhiteSpace(fileName));

        return avatarFile is null ? null : BuildAvatarUrl(avatarFile);
    }

    private string GetAvatarDirectory()
    {
        return Path.Combine(_environment.WebRootPath, "images", "avatars");
    }

    private static void DeleteExistingAvatarFiles(int userId, string avatarDirectory)
    {
        foreach (var existingFile in Directory.EnumerateFiles(avatarDirectory, $"user-{userId}.*", SearchOption.TopDirectoryOnly))
        {
            File.Delete(existingFile);
        }
    }

    private static string BuildAvatarFileName(int userId, string extension)
    {
        return $"user-{userId}{extension}";
    }

    private static string BuildAvatarUrl(string fileName)
    {
        return $"/images/avatars/{fileName}";
    }
}