using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace RaWMVC.Services;

public static class SafeImageUpload
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public sealed record SavedImage(string FileName, string Extension);

    // Signature screening, not a full image decoder or malware scanner.
    public static async Task<SavedImage?> SaveAsync(IFormFile? file, string webRoot, string folder, ILogger logger)
    {
        if (file == null || file.Length < 8 || file.Length > MaxBytes) return null;
        if (folder != "avatar" && folder != "storyImg") return null;
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension != ".jpg" && extension != ".jpeg" && extension != ".png") return null;
        var id = Guid.NewGuid().ToString();
        var path = Path.Combine(webRoot, folder, id + extension);
        bool created = false;
        try
        {
            using var input = file.OpenReadStream();
            var header = new byte[8];
            await input.ReadExactlyAsync(header);
            bool png = header.AsSpan().SequenceEqual(new byte[] {137,80,78,71,13,10,26,10});
            bool jpeg = header[0] == 255 && header[1] == 216 && header[2] == 255;
            if (extension == ".png" ? !png : !jpeg) return null;
            Directory.CreateDirectory(Path.Combine(webRoot, folder));
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                await output.WriteAsync(header);
                var buffer = new byte[81920];
                long total = header.Length;
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory())) != 0)
                {
                    total += read;
                    if (total > MaxBytes) throw new IOException("Image size limit exceeded.");
                    await output.WriteAsync(buffer.AsMemory(0, read));
                }
                if (total != file.Length) throw new IOException("Image length mismatch.");
            }
            return new SavedImage(id, extension.TrimStart('.'));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Image upload failed.");
            if (created)
            {
                try { File.Delete(path); }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
                { logger.LogWarning(cleanup, "Unable to remove incomplete image."); }
            }
            return null;
        }
    }
}
