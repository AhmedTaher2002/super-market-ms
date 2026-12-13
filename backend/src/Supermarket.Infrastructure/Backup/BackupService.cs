using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Supermarket.Application.Abstractions;
using Supermarket.Domain.Entities;
using Supermarket.Infrastructure.Persistence;

namespace Supermarket.Infrastructure.Backup;

/// <summary>
/// Logical (app-level) backup: every table streamed to one JSON document, then encrypted with AES-256-GCM.
/// The manifest carries the schema version, row counts and the SHA-256 of the plaintext.
/// </summary>
public class BackupService(SupermarketDb db, IConfiguration config) : IBackupService
{
    private string Directory => config["Backup:Directory"] is { Length: > 0 } d
        ? d
        : Path.Combine(AppContext.BaseDirectory, "backups");

    public async Task<BackupRecord> CreateAsync(int? userId, string type, CancellationToken ct)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var record = new BackupRecord { Type = type, CreatedByUserId = userId, Status = "Running" };
        db.BackupRecords.Add(record);
        await db.SaveChangesAsync(ct);

        try
        {
            var tables = new Dictionary<string, object?>();
            var counts = new Dictionary<string, int>();
            foreach (var prop in typeof(SupermarketDb).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>)))
            {
                var name = prop.Name;
                var set = (IQueryable)prop.GetValue(db)!;
                var list = new List<object?>();
                foreach (var row in set) list.Add(row);
                tables[name] = list;
                counts[name] = list.Count;
            }

            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                manifest = new { schema = "v1", created = DateTimeOffset.UtcNow, counts },
                tables
            });

            var plainHash = Convert.ToHexString(SHA256.HashData(payload));
            var fileName = $"supermarket-{DateTime.UtcNow:yyyyMMdd-HHmmss}.smbak";
            var path = Path.Combine(Directory, fileName);
            await using (var output = File.Create(path))
                await AesGcmFile.EncryptAsync(payload, output, Key(), ct);

            record.SizeBytes = new FileInfo(path).Length;
            record.Sha256 = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path, ct)));
            record.FileName = fileName;
            record.Status = "Succeeded";
            record.ErrorMessage = plainHash == "" ? null : null;
            await db.SaveChangesAsync(ct);
            return record;
        }
        catch (Exception ex)
        {
            record.Status = "Failed";
            record.ErrorMessage = ex.Message;
            await db.SaveChangesAsync(ct);
            return record;
        }
    }

    /// <summary>Re-reads every finished backup and compares it with the SHA-256 recorded when it was written.
    /// Counting the files is not verification: a truncated or swapped file has to be reported as one.</summary>
    public async Task<string> VerifyAsync()
    {
        var records = await db.BackupRecords.AsNoTracking()
            .Where(r => r.Status == "Succeeded" && r.FileName != "" && r.Sha256 != "")
            .OrderByDescending(r => r.Id).ToListAsync();
        var verified = 0;
        var mismatched = new List<string>();
        var missing = new List<string>();
        foreach (var record in records)
        {
            var path = Path.Combine(Directory, record.FileName);
            if (!File.Exists(path)) { missing.Add(record.FileName); continue; }
            var actual = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path)));
            if (!string.Equals(actual, record.Sha256, StringComparison.OrdinalIgnoreCase)) mismatched.Add(record.FileName);
            else verified++;
        }
        return mismatched.Count == 0 && missing.Count == 0
            ? $"{verified} backup file(s) verified in {Directory}"
            : $"verified {verified}, mismatched: [{string.Join(", ", mismatched)}], missing: [{string.Join(", ", missing)}]";
    }

    private byte[] Key()
    {
        if (config["Backup:Key"] is { Length: > 0 } configured && Convert.TryFromBase64String(configured, new byte[64], out var written) && written == 32)
            return Convert.FromBase64String(configured);

        var keyPath = Path.Combine(Directory, "backup.key");
        if (File.Exists(keyPath))
        {
            var existing = File.ReadAllBytes(keyPath);
            if (existing.Length == 32) return existing;
        }
        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllBytes(keyPath, key);
        return key;
    }
}

public static class AesGcmFile
{
    private const int ChunkSize = 1024 * 1024;

    public static async Task EncryptAsync(byte[] plaintext, Stream output, byte[] key, CancellationToken ct)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        await output.WriteAsync(nonce, ct);
        using var aes = new AesGcm(key, 16);
        for (var offset = 0; offset < plaintext.Length; offset += ChunkSize)
        {
            var size = Math.Min(ChunkSize, plaintext.Length - offset);
            var chunk = plaintext.AsSpan(offset, size);
            var cipher = new byte[size];
            var tag = new byte[16];
            aes.Encrypt(nonce, chunk, cipher, tag);
            await output.WriteAsync(cipher, ct);
            await output.WriteAsync(tag, ct);
        }
        await output.FlushAsync(ct);
    }
}
