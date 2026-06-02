using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.IO.Abstractions;
using System.Security;
using DirectoryWatcher.Infrastructure.Logging;
using DirectoryWatcher.Models;
using Microsoft.Extensions.Options;

namespace DirectoryWatcher.Services;

/// <summary>
/// Prochází adresář, porovnává aktuální stav s uloženým snapshotem a vrací přehled změn (nové / změněné / odstraněné).
/// Detekce změn obsahu souboru je provedena porovnáním obsahu přes hash kalkulátor.
/// Verze souboru začíná na 1 a s každou zjištěnou změnou obsahu se navyšuje o 1.
/// </summary>
internal sealed class DirectoryScannerService(
	ISnapshotService snapshotService,
	ISnapshotComparer snapshotComparer,
	IFileHashCalculator hashCalculator,
	TimeProvider timeProvider,
	IOptions<SnapshotOptions> options,
	IFileSystem fileSystem,
	ILogger<DirectoryScannerService> logger) : IDirectoryScannerService
{
	/// <summary>
	/// Skenuje zadaný adresář, porovná aktuální stav s uloženým snapshotem a vrátí přehled změn (nové / změněné / odstraněné / beze změny).
	/// </summary>
	/// <param name="directoryPath">Cesta k adresáři, který se má skenovat.</param>
	/// <param name="cancellationToken">Token pro zrušení operace.</param>
	/// <returns>Výsledek skenování adresáře.</returns>
	public async Task<ScanResult> ScanAsync(string directoryPath, CancellationToken cancellationToken = default)
	{
		logger.LogScanStarted(directoryPath);

		var previousSnapshot = await snapshotService.LoadAsync(directoryPath, cancellationToken);
		var isFirstScan = previousSnapshot is null;
		var scanTime = timeProvider.GetUtcNow().UtcDateTime;

		var currentEntries = await ScanDirectoryAsync(directoryPath, cancellationToken);

		var comparison = snapshotComparer.Compare(currentEntries, previousSnapshot, scanTime, directoryPath);

		await snapshotService.SaveAsync(comparison.UpdatedSnapshot, cancellationToken);

		logger.LogScanFinished(
			directoryPath,
			comparison.NewEntries.Count,
			comparison.ChangedFiles.Count,
			comparison.DeletedEntries.Count,
			comparison.UnchangedEntries.Count);

		return new ScanResult(directoryPath, scanTime, isFirstScan)
		{
			NewEntries = comparison.NewEntries,
			ChangedFiles = comparison.ChangedFiles,
			DeletedEntries = comparison.DeletedEntries,
			UnchangedEntries = comparison.UnchangedEntries
		};
	}

	private async Task<FrozenDictionary<string, SnapshotEntry>> ScanDirectoryAsync(
		string rootPath,
		CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var tempEntries = new ConcurrentDictionary<string, SnapshotEntry>(StringComparer.Ordinal);
		var enumerationOptions = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
		var allPaths = fileSystem.Directory.EnumerateFileSystemEntries(rootPath, "*", enumerationOptions);

		var parallelOptions = new ParallelOptions
		{
			MaxDegreeOfParallelism = options.Value.MaxDegreeOfParallelism,
			CancellationToken = cancellationToken
		};

		await Parallel.ForEachAsync(allPaths, parallelOptions, async (filePath, ct) =>
		{
			ct.ThrowIfCancellationRequested();

			try
			{
				var normalizeRelativePath = NormalizeRelativePath(fileSystem.Path.GetRelativePath(rootPath, filePath));
				EntryType type = fileSystem.File.GetAttributes(filePath).HasFlag(FileAttributes.Directory) ? EntryType.Directory : EntryType.File;

				var hash = type is EntryType.Directory ? [] : await hashCalculator.ComputeAsync(filePath, ct);

				tempEntries[normalizeRelativePath] = new SnapshotEntry
				{
					RelativePath = normalizeRelativePath,
					Type = type,
					ContentHash = hash,
					Version = 1
				};
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
			{
				// Soubor nelze přečíst (např. zamčen jiným procesem) — přeskočíme
				logger.LogFileReadWarning(ex, filePath);
			}
		});

		return tempEntries.ToFrozenDictionary(StringComparer.Ordinal);
	}

	private static string NormalizeRelativePath(string path) => path.Replace('\\', '/');
}
