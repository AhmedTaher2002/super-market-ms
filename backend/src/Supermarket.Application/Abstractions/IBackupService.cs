using Supermarket.Domain.Entities;

namespace Supermarket.Application.Abstractions;

public interface IBackupService
{
    Task<BackupRecord> CreateAsync(int? userId, string type, CancellationToken ct);
    Task<string> VerifyAsync();
}
