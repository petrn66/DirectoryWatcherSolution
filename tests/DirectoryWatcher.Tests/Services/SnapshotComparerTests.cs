using System.Collections.Frozen;
using DirectoryWatcher.Models;
using DirectoryWatcher.Services;

namespace DirectoryWatcher.Tests.Services;

/// <summary>
/// Testy pro třídu SnapshotComparer, která implementuje logiku porovnávání aktuálního stavu adresáře s předchozím snímkem.
/// </summary>
public sealed class SnapshotComparerTests
{
	private const string DirectoryPath = "C:/data";
	private static readonly DateTime ScanTime = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

	private readonly SnapshotComparer _sut = new();

	[Fact]
	public void Compare_WhenPreviousSnapshotIsNull_MarksAllCurrentEntriesAsUnchanged()
	{
		var currentEntries = CurrentEntries(
			File("b.txt", "hash-b"u8.ToArray()),
			Directory("src"),
			File("a.txt", "hash-a"u8.ToArray()));

		var result = _sut.Compare(currentEntries, null, ScanTime, DirectoryPath);

		Assert.Empty(result.NewEntries);
		Assert.Empty(result.ChangedFiles);
		Assert.Empty(result.DeletedEntries);
		Assert.Equal(["a.txt", "b.txt", "src"], result.UnchangedEntries.Select(entry => entry.RelativePath));
		Assert.All(result.UpdatedSnapshot.Entries.Values, entry => Assert.Equal(ScanTime, entry.LastScanned));
	}

	[Fact]
	public void Compare_WhenEntryDoesNotExistInPreviousSnapshot_ReturnsNewEntry()
	{
		var previousSnapshot = PreviousSnapshot(File("existing.txt", "hash-existing"u8.ToArray()));
		var currentEntries = CurrentEntries(
			File("existing.txt", "hash-existing"u8.ToArray()),
			File("new.txt", "hash-new"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		var newEntry = Assert.Single(result.NewEntries);
		Assert.Equal("new.txt", newEntry.RelativePath);
		Assert.Equal(EntryType.File, newEntry.Type);
		Assert.Equal(1, newEntry.Version);
	}

	[Fact]
	public void Compare_WhenFileHashChanges_ReturnsChangedFileWithIncrementedVersion()
	{
		var previousSnapshot = PreviousSnapshot(File("changed.txt", "old-hash"u8.ToArray(), version: 3));
		var currentEntries = CurrentEntries(File("changed.txt", "new-hash"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		var changedFile = Assert.Single(result.ChangedFiles);
		Assert.Equal("changed.txt", changedFile.RelativePath);
		Assert.Equal(4, changedFile.Version);
		Assert.Equal(4, result.UpdatedSnapshot.Entries["changed.txt"].Version);
	}

	[Fact]
	public void Compare_WhenEntryIsMissingFromCurrentEntries_ReturnsDeletedEntry()
	{
		var previousSnapshot = PreviousSnapshot(
			File("deleted.txt", "hash-deleted"u8.ToArray(), version: 2),
			File("kept.txt", "hash-kept"u8.ToArray()));
		var currentEntries = CurrentEntries(File("kept.txt", "hash-kept"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		var deletedEntry = Assert.Single(result.DeletedEntries);
		Assert.Equal("deleted.txt", deletedEntry.RelativePath);
		Assert.Equal(2, deletedEntry.Version);
		Assert.False(result.UpdatedSnapshot.Entries.ContainsKey("deleted.txt"));
	}

	[Fact]
	public void Compare_WhenFileIsUnchanged_PreservesVersionAndUpdatesLastScanned()
	{
		var previousSnapshot = PreviousSnapshot(File("same.txt", "same-hash"u8.ToArray(), version: 5));
		var currentEntries = CurrentEntries(File("same.txt", "same-hash"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		var unchangedEntry = Assert.Single(result.UnchangedEntries);
		Assert.Equal("same.txt", unchangedEntry.RelativePath);
		Assert.Equal(5, unchangedEntry.Version);
		Assert.Equal(5, result.UpdatedSnapshot.Entries["same.txt"].Version);
		Assert.Equal(ScanTime, result.UpdatedSnapshot.Entries["same.txt"].LastScanned);
	}

	[Fact]
	public void Compare_WhenDirectoryAlreadyExists_DoesNotMarkItAsChanged()
	{
		var previousSnapshot = PreviousSnapshot(Directory("src", version: 2));
		var currentEntries = CurrentEntries(Directory("src"));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		Assert.Empty(result.ChangedFiles);
		var unchangedEntry = Assert.Single(result.UnchangedEntries);
		Assert.Equal("src", unchangedEntry.RelativePath);
		Assert.Equal(2, unchangedEntry.Version);
	}

	[Fact]
	public void Compare_UpdatedSnapshotContainsNewScanMetadata()
	{
		var currentEntries = CurrentEntries(File("file.txt", "hash"u8.ToArray()));

		var result = _sut.Compare(currentEntries, null, ScanTime, DirectoryPath);

		Assert.Equal(DirectoryPath, result.UpdatedSnapshot.DirectoryPath);
		Assert.Equal(ScanTime, result.UpdatedSnapshot.LastScanTime);
	}

	[Fact]
	public void Compare_WhenEntryTypeChanges_FromDirectoryToFile_TriggersDeleteAndNew()
	{
		var previousSnapshot = PreviousSnapshot(Directory("data", version: 2));
		var currentEntries = CurrentEntries(File("data", "new-file-hash"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		// Stará složka nahlášena jako smazaná
		var deleted = Assert.Single(result.DeletedEntries);
		Assert.Equal("data", deleted.RelativePath);
		Assert.Equal(EntryType.Directory, deleted.Type);
		Assert.Equal(2, deleted.Version);

		// Nový soubor nahlášen jako nový
		var added = Assert.Single(result.NewEntries);
		Assert.Equal("data", added.RelativePath);
		Assert.Equal(EntryType.File, added.Type);
		Assert.Equal(1, added.Version);

		Assert.Equal(1, result.UpdatedSnapshot.Entries["data"].Version);
		Assert.Equal(EntryType.File, result.UpdatedSnapshot.Entries["data"].Type);
		Assert.Empty(result.ChangedFiles);
	}

	[Fact]
	public void Compare_ReturnsResultsSortedByRelativePath()
	{
		var previousSnapshot = PreviousSnapshot(
			File("z-deleted.txt", "hash-z"u8.ToArray()),
			File("a-changed.txt", "old-hash"u8.ToArray(), version: 1),
			File("m-unchanged.txt", "same-hash"u8.ToArray()));
		var currentEntries = CurrentEntries(
			File("b-new.txt", "hash-b"u8.ToArray()),
			File("a-changed.txt", "new-hash"u8.ToArray()),
			File("m-unchanged.txt", "same-hash"u8.ToArray()),
			File("a-new.txt", "hash-a"u8.ToArray()));

		var result = _sut.Compare(currentEntries, previousSnapshot, ScanTime, DirectoryPath);

		Assert.Equal(["a-new.txt", "b-new.txt"], result.NewEntries.Select(entry => entry.RelativePath));
		Assert.Equal(["a-changed.txt"], result.ChangedFiles.Select(entry => entry.RelativePath));
		Assert.Equal(["z-deleted.txt"], result.DeletedEntries.Select(entry => entry.RelativePath));
		Assert.Equal(["m-unchanged.txt"], result.UnchangedEntries.Select(entry => entry.RelativePath));
	}

	private static FrozenDictionary<string, SnapshotEntry> CurrentEntries(params SnapshotEntry[] entries)
	{
		return entries.ToDictionary(entry => entry.RelativePath, StringComparer.Ordinal)
			.ToFrozenDictionary(StringComparer.Ordinal);
	}

	private static DirectorySnapshot PreviousSnapshot(params SnapshotEntry[] entries)
	{
		return new DirectorySnapshot(ScanTime.AddMinutes(-10), DirectoryPath, CurrentEntries(entries));
	}

	private static SnapshotEntry File(string relativePath, byte[] contentHash, int version = 1)
	{
		return new SnapshotEntry
		{
			RelativePath = relativePath,
			Type = EntryType.File,
			ContentHash = contentHash,
			Version = version,
			LastScanned = ScanTime.AddMinutes(-10)
		};
	}

	private static SnapshotEntry Directory(string relativePath, int version = 1)
	{
		return new SnapshotEntry
		{
			RelativePath = relativePath,
			Type = EntryType.Directory,
			ContentHash = [],
			Version = version,
			LastScanned = ScanTime.AddMinutes(-10)
		};
	}
}
