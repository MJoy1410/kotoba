using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Kotoba.Application.Media;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Kotoba.Infrastructure.Media;

public sealed class LocalMediaFiles : IMediaFiles
{
    private readonly string root;
    public LocalMediaFiles(IConfiguration configuration, IHostEnvironment environment)
    {
        root = Path.GetFullPath(configuration["Storage:RootPath"] ?? "../../../storage/media", environment.ContentRootPath);
        if (root.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p.Equals("wwwroot", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Media storage must be outside webroot.");
    }
    private string PathFor(string key)
    {
        if (!Guid.TryParseExact(key, "N", out _)) throw new InvalidOperationException("Invalid storage key.");
        return Path.Combine(root, key);
    }
    public Stream? Open(string key)
    {
        try { return new FileStream(PathFor(key), FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
    public void Remove(string key) => File.Delete(PathFor(key));
    public async Task<StoredMedia> SaveAsync(Stream input, string name, string kind, CancellationToken ct)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var contentType = (kind, extension) switch { ("Pdf", ".pdf") => "application/pdf", ("Audio", ".mp3") => "audio/mpeg", ("Audio", ".wav") => "audio/wav", ("Audio", ".m4a") => "audio/mp4", ("ImportFile", ".csv") => "text/csv", _ => null };
        if (contentType is null) throw new MediaFileException("media.unsupported_file");
        Directory.CreateDirectory(root);
        var key = Guid.NewGuid().ToString("N"); var path = PathFor(key); var temporary = path + ".upload";
        var max = kind == "ImportFile" ? 2 * 1024 * 1024 : 50 * 1024 * 1024;
        try
        {
            long size = 0;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous))
            {
                var buffer = new byte[65536]; int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    size += read; if (size > max) throw new MediaFileException("media.too_large");
                    hash.AppendData(buffer, 0, read); await file.WriteAsync(buffer.AsMemory(0, read), ct);
                }
                if (size == 0) throw new MediaFileException("media.unsupported_file");
                await file.FlushAsync(ct); file.Position = 0;
                if (!ValidFile(file, extension)) throw new MediaFileException("media.unsupported_file");
            }
            File.Move(temporary, path);
            return new(key, contentType, size, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }
        catch { File.Delete(temporary); File.Delete(path); throw; }
    }
    private static bool ValidFile(FileStream file, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        if (extension == ".csv")
        {
            using var reader = new StreamReader(file, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            try { var text = reader.ReadToEnd(); return !text.Contains('\0') && !text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) && !text.TrimStart('\ufeff', ' ', '\r', '\n').StartsWith('<'); }
            catch (DecoderFallbackException) { return false; }
        }
        if (file.Read(header) < 12) return false;
        if (extension == ".m4a") { file.Position = 0; return ValidMp4Audio(file); }
        if (extension == ".pdf")
        {
            if (!header[..5].SequenceEqual("%PDF-"u8)) return false;
            file.Position = Math.Max(0, file.Length - 1024);
            var tail = new byte[file.Length - file.Position]; file.ReadExactly(tail);
            return Encoding.ASCII.GetString(tail).TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal);
        }
        if (extension == ".wav")
        {
            if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..12].SequenceEqual("WAVE"u8) || BinaryPrimitives.ReadUInt32LittleEndian(header[4..8]) != file.Length - 8) return false;
            var format = false; var data = false; Span<byte> chunk = stackalloc byte[8];
            while (file.Position + 8 <= file.Length)
            {
                file.ReadExactly(chunk); var length = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
                if (file.Position + length > file.Length) return false;
                if (chunk[..4].SequenceEqual("fmt "u8)) format = length >= 16;
                if (chunk[..4].SequenceEqual("data"u8)) data = length > 0;
                file.Position += length + length % 2;
            }
            return format && data && file.Position == file.Length;
        }
        // Skip an ID3v2 tag and require a real MPEG audio frame header after it.
        long offset = 0;
        if (header[..3].SequenceEqual("ID3"u8))
        {
            if (header[3] is < 2 or > 4 || header[6..10].ContainsAnyInRange((byte)128, (byte)255)) return false;
            offset = 10L + (header[6] << 21 | header[7] << 14 | header[8] << 7 | header[9]);
            if (header[3] == 4 && (header[5] & 16) != 0) offset += 10;
        }
        if (offset + 4 > file.Length) return false;
        file.Position = offset; file.ReadExactly(header[..4]);
        if (header[0] != 255 || (header[1] & 224) != 224 || (header[1] & 24) == 8 || (header[1] & 6) != 2 || (header[2] & 240) is 0 or 240 || (header[2] & 12) == 12) return false;
        int[] rates = [44100, 48000, 32000];
        int[] bitrates = (header[1] & 24) == 24 ? [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320] : [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
        var rate = rates[(header[2] >> 2) & 3] / ((header[1] & 24) == 24 ? 1 : (header[1] & 24) == 16 ? 2 : 4);
        var frameSize = ((header[1] & 24) == 24 ? 144 : 72) * bitrates[header[2] >> 4] * 1000 / rate + ((header[2] >> 1) & 1);
        return file.Length - offset >= frameSize;
    }
    private static bool ValidMp4Audio(FileStream file)
    {
        var audio = false; var video = false; var mediaData = false; var fileType = false; var boxes = 0;
        bool Scan(long end, int depth)
        {
            if (depth > 8) return false;
            var header = new byte[8];
            while (file.Position < end)
            {
                if (++boxes > 10000 || end - file.Position < 8) return false;
                var start = file.Position; file.ReadExactly(header); long size = BinaryPrimitives.ReadUInt32BigEndian(header); var headerSize = 8;
                if (size == 1) { if (end - file.Position < 8) return false; var extended = new byte[8]; file.ReadExactly(extended); var value = BinaryPrimitives.ReadUInt64BigEndian(extended); if (value > long.MaxValue) return false; size = (long)value; headerSize = 16; }
                if (size == 0) size = end - start;
                if (size < headerSize || size > end - start) return false;
                var type = Encoding.ASCII.GetString(header, 4, 4);
                if (depth == 0 && start == 0) fileType = type == "ftyp" && size >= 16;
                if (depth == 0 && type == "mdat") mediaData |= size > headerSize;
                if (type == "hdlr" && size >= headerSize + 12)
                {
                    var handler = new byte[12]; file.ReadExactly(handler); var name = Encoding.ASCII.GetString(handler, 8, 4); audio |= name == "soun"; video |= name == "vide";
                }
                if (type is "moov" or "trak" or "mdia") { if (!Scan(start + size, depth + 1)) return false; }
                file.Position = start + size;
            }
            return file.Position == end;
        }
        return Scan(file.Length, 0) && fileType && mediaData && audio && !video;
    }
}
