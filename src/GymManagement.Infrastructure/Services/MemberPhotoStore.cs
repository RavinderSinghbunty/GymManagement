using GymManagement.Application.Common;
using Microsoft.Extensions.Hosting;

namespace GymManagement.Infrastructure.Services;

public sealed class MemberPhotoStore
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private readonly string _rootPath;

    public MemberPhotoStore(IHostEnvironment environment)
    {
        _rootPath = Path.Combine(environment.ContentRootPath, "App_Data", "member-photos");
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Guid memberId, Stream content, string contentType, string fileName, CancellationToken cancellationToken)
    {
        if (!AllowedContentTypes.Contains(contentType))
        {
            throw new AppValidationException("Profile photo must be a JPEG, PNG or WebP image.");
        }

        if (content.CanSeek && content.Length > 2 * 1024 * 1024)
        {
            throw new AppValidationException("Profile photo must be 2 MB or smaller.");
        }

        var extension = contentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => ".jpg"
        };

        var storedName = $"{memberId:N}{extension}";
        var fullPath = Path.Combine(_rootPath, storedName);

        await using var file = File.Create(fullPath);
        await content.CopyToAsync(file, cancellationToken);
        return storedName;
    }

    public (Stream Content, string ContentType)? Open(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return null;
        }

        var fullPath = Path.Combine(_rootPath, storedName);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        var contentType = Path.GetExtension(storedName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        return (File.OpenRead(fullPath), contentType);
    }
}
