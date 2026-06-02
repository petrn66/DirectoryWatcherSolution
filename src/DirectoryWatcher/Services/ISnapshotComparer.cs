using System.Collections.Frozen;
using DirectoryWatcher.Models;

namespace DirectoryWatcher.Services;

internal interface ISnapshotComparer
{
	ScanComparisonResult Compare(
		FrozenDictionary<string, SnapshotEntry> currentEntries,
		DirectorySnapshot? previousSnapshot,
		DateTime scanTime,
		string directoryPath);
}

internal sealed record ScanComparisonResult(
	List<ScanEntryResult> NewEntries,
	List<ScanEntryResult> ChangedFiles,
	List<ScanEntryResult> DeletedEntries,
	List<ScanEntryResult> UnchangedEntries,
	DirectorySnapshot UpdatedSnapshot);
