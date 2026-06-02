using DirectoryWatcher.Models;

namespace DirectoryWatcher.Services;

internal interface IDirectoryScannerService
{
	Task<ScanResult> ScanAsync(string directoryPath, CancellationToken cancellationToken = default);
}
