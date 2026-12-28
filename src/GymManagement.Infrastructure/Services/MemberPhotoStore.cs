using GymManagement.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Services;

/// <summary>
/// Stores member photos on disk. The database keeps only the file name, never a path.
/// </summary>
public sealed class MemberPhotoStore
{
    /// <summary>
    /// Optional folder for photos, absolute or relative to the application folder.
    /// </summary>
    public const string StoragePathKey = "MemberPhotos:StoragePath";

    private const int MaxBytes = 2 * 1024 * 1024;

    private static readonly string[] Extensions = [".jpg", ".png", ".webp"];

    private readonly string _rootPath;
    private readonly string _defaultPath;
    private readonly ILogger<MemberPhotoStore> _logger;

    public MemberPhotoStore(IHostEnvironment environment, IConfiguration configuration, ILogger<MemberPhotoStore> logger)
    {
        // Folders are created on upload only, so a storage problem cannot break other member features.
        _defaultPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "member-photos"));
        var configuredPath = configuration[StoragePathKey]?.Trim();
        _rootPath = string.IsNullOrEmpty(configuredPath)
            ? _defaultPath
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
        _logger = logger;
    }

    public async Task<string> SaveAsync(Guid memberId, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var extension = contentType?.ToLowerInvariant() switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => throw new AppValidationException("Profile photo must be a JPEG, PNG or WebP image.")
        };

        if (content.CanSeek && content.Length > MaxBytes)
        {
            throw new AppValidationException("Profile photo must be 2 MB or smaller.");
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (!HasSignature(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), extension))
        {
            throw new AppValidationException("The file is not a valid JPEG, PNG or WebP image.");
        }

        Directory.CreateDirectory(_rootPath);
        var storedName = $"{memberId:N}{extension}";
        var temporaryPath = Path.Combine(_rootPath, $"{Guid.NewGuid():N}.tmp");
        try
        {
            // An interrupted upload must not damage the photo it replaces.
            buffer.Position = 0;
            await using (var file = File.Create(temporaryPath))
            {
                await buffer.CopyToAsync(file, cancellationToken);
            }

            File.Move(temporaryPath, Path.Combine(_rootPath, storedName), overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }

        return storedName;
    }

    /// <summary>
    /// Removes photos that the current one has replaced. Failure is logged and does not fail the upload.
    /// </summary>
    public void DeleteReplaced(Guid memberId, string currentName)
    {
        var current = Path.Combine(_rootPath, currentName);
        foreach (var path in Folders().SelectMany(folder => Extensions.Select(extension => Path.Combine(folder, $"{memberId:N}{extension}"))))
        {
            if (string.Equals(path, current, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            {
                continue;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "A replaced photo for member {MemberId} could not be deleted", memberId);
            }
        }
    }

    public (Stream Content, string ContentType)? Open(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return null;
        }

        // Only the file name is used, so a stored value can never lead outside the photo folders.
        var fileName = Path.GetFileName(storedName);
        var fullPath = Folders().Select(folder => Path.Combine(folder, fileName)).FirstOrDefault(File.Exists);
        if (fullPath is null)
        {
            _logger.LogWarning("Member photo {FileName} is recorded in the database but missing from storage", fileName);
            return null;
        }

        var contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        return (new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), contentType);
    }

    // Photos uploaded before a storage path was configured stay readable from the default folder.
    private IEnumerable<string> Folders() =>
        string.Equals(_rootPath, _defaultPath, StringComparison.OrdinalIgnoreCase) ? [_rootPath] : [_rootPath, _defaultPath];

    private static bool HasSignature(ReadOnlySpan<byte> bytes, string extension) => extension switch
    {
        ".jpg" => bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]),
        ".png" => bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        _ => bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)
    };
}
