using Microsoft.EntityFrameworkCore;

namespace TrainingDiary.Api.Data;

internal sealed class DatabaseSetup(IHostEnvironment environment) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile bool _ready;

    public async Task EnsureAsync(TrainingDiaryDbContext database, CancellationToken cancellationToken)
    {
        if (_ready || !environment.IsDevelopment()) return;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_ready) return;
            await database.Database.EnsureCreatedAsync(cancellationToken);
            using var upgrade = new StreamReader(typeof(DatabaseSetup).Assembly
                .GetManifestResourceStream("TrainingDiary.Api.Data.UpgradeSessions.sql")!);
            await database.Database.ExecuteSqlRawAsync(await upgrade.ReadToEndAsync(cancellationToken), cancellationToken);
            _ready = true;
        }
        finally { _gate.Release(); }
    }

    public void Dispose() => _gate.Dispose();
}
