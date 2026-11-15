namespace rede_patas_backend.Models;

internal static class PhotoUpload
{
    internal static string? Decode(string? base64, out byte[]? image, out string? extension)
    {
        image = null;
        extension = null;
        if (base64 is null) return null;
        if (base64.Length > 7_000_000) return "Foto muito grande. O limite é 5 MB.";
        try { image = Convert.FromBase64String(base64); }
        catch (FormatException) { return "Foto inválida."; }
        if (image.Length > 5_000_000) return "Foto muito grande. O limite é 5 MB.";
        extension = image.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }) ? ".jpg" :
            image.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ? ".png" :
            image.Length >= 12 && image.AsSpan().StartsWith(new byte[] { 0x52, 0x49, 0x46, 0x46 }) &&
                image.AsSpan(8).StartsWith(new byte[] { 0x57, 0x45, 0x42, 0x50 }) ? ".webp" : null;
        return extension is null ? "Use uma foto JPEG, PNG ou WebP." : null;
    }
}
