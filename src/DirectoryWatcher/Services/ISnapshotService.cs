using DirectoryWatcher.Models;

namespace DirectoryWatcher.Services;

internal interface ISnapshotService
{
	Task<DirectorySnapshot?> LoadAsync(string directoryPath, CancellationToken cancellationToken = default);
	Task SaveAsync(DirectorySnapshot snapshot, CancellationToken cancellationToken = default);
	Task DeleteAsync(string directoryPath, CancellationToken cancellationToken = default);
}
