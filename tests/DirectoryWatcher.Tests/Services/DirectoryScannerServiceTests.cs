using System.IO.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;
using DirectoryWatcher.Infrastructure.Serialization;
using DirectoryWatcher.Models;
using DirectoryWatcher.Services;
using DirectoryWatcher.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DirectoryWatcher.Tests.Services;

/// <summary>
/// Integrační testy
///   – XxHash3FileHashCalculator   (reálné hashování souborů)
///   – SnapshotComparer            (reálná logika porovnání)
///   – SnapshotService             (reálná perzistence na disk)
///
/// Každý test dostane izolovaný dočasný adresář.
/// </summary>
public sealed class DirectoryScannerServiceTests : IDisposable
{
	private readonly TempDirectory _temp = new();

	public void Dispose() => _temp.Dispose();

	// První scan
	[Fact]
	public async Task ScanAsync_FirstScan_ReturnsIsFirstScanTrue()
	{
		var (sut, watchedDir) = CreateSut();

		var result = await sut.ScanAsync(watchedDir);

		Assert.True(result.IsFirstScan);
	}

	[Fact]
	public async Task ScanAsync_FirstScan_EmptyDirectory_ReturnsNoEntries()
	{
		var (sut, watchedDir) = CreateSut();

		var result = await sut.ScanAsync(watchedDir);

		Assert.Empty(result.UnchangedEntries);
		Assert.Empty(result.NewEntries);
		Assert.Empty(result.ChangedFiles);
		Assert.Empty(result.DeletedEntries);
	}

	[Fact]
	public async Task ScanAsync_FirstScan_AllExistingEntriesAreUnchanged()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "content");
		_temp.CreateDirectory("watched", "subdir");

		var result = await sut.ScanAsync(watchedDir);

		Assert.Empty(result.NewEntries);
		Assert.Empty(result.ChangedFiles);
		Assert.Empty(result.DeletedEntries);
		Assert.Equal(2, result.UnchangedEntries.Count);
	}

	[Fact]
	public async Task ScanAsync_FirstScan_AllEntriesHaveVersionOne()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "a.txt"), "aaa");
		_temp.CreateFile(Path.Combine("watched", "b.txt"), "bbb");

		var result = await sut.ScanAsync(watchedDir);

		Assert.All(result.UnchangedEntries, entry => Assert.Equal(1, entry.Version));
	}

	[Fact]
	public async Task ScanAsync_FirstScan_NormalizesNestedRelativePathToForwardSlashes()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "nested", "file.txt"), "content");

		var result = await sut.ScanAsync(watchedDir);

		Assert.Contains(result.UnchangedEntries, entry => entry.RelativePath == "nested/file.txt");
		Assert.DoesNotContain(result.UnchangedEntries, entry => entry.RelativePath.Contains('\\'));
	}

	// Následné scany

	[Fact]
	public async Task ScanAsync_SubsequentScan_ReturnsIsFirstScanFalse()
	{
		var (sut, watchedDir) = CreateSut();
		await sut.ScanAsync(watchedDir);

		var result = await sut.ScanAsync(watchedDir);

		Assert.False(result.IsFirstScan);
	}

	[Fact]
	public async Task ScanAsync_SubsequentScan_NoChanges_AllEntriesAreUnchanged()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "stable content");
		await sut.ScanAsync(watchedDir);

		var result = await sut.ScanAsync(watchedDir);

		Assert.Empty(result.NewEntries);
		Assert.Empty(result.ChangedFiles);
		Assert.Empty(result.DeletedEntries);
		Assert.Single(result.UnchangedEntries);
	}

	// Nové soubory

	[Fact]
	public async Task ScanAsync_WhenFileAddedBetweenScans_DetectsNewFile()
	{
		var (sut, watchedDir) = CreateSut();
		await sut.ScanAsync(watchedDir); // první scan prázdného adresáře
		_temp.CreateFile(Path.Combine("watched", "new.txt"), "new content");

		var result = await sut.ScanAsync(watchedDir);

		var newEntry = Assert.Single(result.NewEntries);
		Assert.Equal("new.txt", newEntry.RelativePath);
		Assert.Equal(EntryType.File, newEntry.Type);
		Assert.Equal(1, newEntry.Version);
	}

	[Fact]
	public async Task ScanAsync_WhenDirectoryAddedBetweenScans_DetectsNewDirectory()
	{
		var (sut, watchedDir) = CreateSut();
		await sut.ScanAsync(watchedDir);
		_temp.CreateDirectory("watched", "new-subdir");

		var result = await sut.ScanAsync(watchedDir);

		var newEntry = Assert.Single(result.NewEntries);
		Assert.Equal("new-subdir", newEntry.RelativePath);
		Assert.Equal(EntryType.Directory, newEntry.Type);
	}

	// Odstraněné soubory

	[Fact]
	public async Task ScanAsync_WhenFileDeletedBetweenScans_DetectsDeletedFile()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "to-delete.txt"), "bye");
		await sut.ScanAsync(watchedDir);
		File.Delete(Path.Combine(watchedDir, "to-delete.txt"));

		var result = await sut.ScanAsync(watchedDir);

		var deletedEntry = Assert.Single(result.DeletedEntries);
		Assert.Equal("to-delete.txt", deletedEntry.RelativePath);
	}

	[Fact]
	public async Task ScanAsync_WhenFileDeleted_DeletedEntryPreservesLastKnownVersion()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "v1");
		await sut.ScanAsync(watchedDir);

		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "v2");
		await sut.ScanAsync(watchedDir);

		File.Delete(Path.Combine(watchedDir, "file.txt"));

		var result = await sut.ScanAsync(watchedDir);

		var deletedEntry = Assert.Single(result.DeletedEntries);
		Assert.Equal(2, deletedEntry.Version);
	}

	// Změněné soubory

	[Fact]
	public async Task ScanAsync_WhenFileContentChanges_DetectsChangedFile()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "original");
		await sut.ScanAsync(watchedDir);
		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "modified");

		var result = await sut.ScanAsync(watchedDir);

		var changedFile = Assert.Single(result.ChangedFiles);
		Assert.Equal("file.txt", changedFile.RelativePath);
	}

	[Fact]
	public async Task ScanAsync_WhenFileContentChanges_IncrementsVersion()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "v1 content");
		await sut.ScanAsync(watchedDir); // v1

		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "v2 content");
		var result = await sut.ScanAsync(watchedDir); // v2

		Assert.Equal(2, result.ChangedFiles[0].Version);
	}

	[Fact]
	public async Task ScanAsync_WhenFileChangesMultipleTimes_AccumulatesVersion()
	{
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "v1");
		await sut.ScanAsync(watchedDir); // v1

		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "v2");
		await sut.ScanAsync(watchedDir); // v2

		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "v3");
		var result = await sut.ScanAsync(watchedDir); // v3

		Assert.Equal(3, result.ChangedFiles[0].Version);
	}

	[Fact]
	public async Task ScanAsync_WhenFileRewrittenWithSameContent_DoesNotDetectChange()
	{
		// Hash je stejný, obsah se nezměnil tj. žádná detekce
		var (sut, watchedDir) = CreateSut();
		_temp.CreateFile(Path.Combine("watched", "file.txt"), "identical");
		await sut.ScanAsync(watchedDir);
		File.WriteAllText(Path.Combine(watchedDir, "file.txt"), "identical");

		var result = await sut.ScanAsync(watchedDir);

		Assert.Empty(result.ChangedFiles);
		Assert.Single(result.UnchangedEntries);
	}

	[Fact]
	public async Task ScanAsync_WhenDirectoryExistsBetweenScans_IsNeverReportedAsChanged()
	{
		// Adresáře nemají hash a nemohou být "změněné"
		var (sut, watchedDir) = CreateSut();
		_temp.CreateDirectory("watched", "stable-dir");
		await sut.ScanAsync(watchedDir);

		var result = await sut.ScanAsync(watchedDir);

		Assert.Empty(result.ChangedFiles);
		Assert.Single(result.UnchangedEntries, e => e.RelativePath == "stable-dir");
	}

	// Zrušení

	[Fact]
	public async Task ScanAsync_WithAlreadyCancelledToken_ThrowsOperationCancelledException()
	{
		var (sut, watchedDir) = CreateSut();
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => sut.ScanAsync(watchedDir, cts.Token));
	}

	// Helpers

	private (IDirectoryScannerService sut, string watchedDir) CreateSut(FakeTimeProvider? timeProvider = null)
	{
		timeProvider ??= new FakeTimeProvider(new DateTimeOffset(2026, 5, 30, 12, 0, 0, TimeSpan.Zero));
		var snapshotDir = _temp.CreateDirectory("snapshots");
		var watchedDir = _temp.CreateDirectory("watched");

		var options = Options.Create(new SnapshotOptions
		{
			DataDirectory = snapshotDir,
		});

		var jsonOptions = new SnapshotJsonSerializerOptions(new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true,
			WriteIndented = true,
			Converters = { new JsonStringEnumConverter(), new FrozenSnapshotEntriesConverter() }
		});

		var env = new FakeWebHostEnvironment
		{
			ContentRootPath = _temp.Path,
			WebRootPath = _temp.Combine("wwwroot")
		};

		var sut = new DirectoryScannerService(
			snapshotService: new SnapshotService(options, jsonOptions, env, new FileSystem(), NullLogger<SnapshotService>.Instance),
			snapshotComparer: new SnapshotComparer(),
			hashCalculator: new XxHash3FileHashCalculator(),
			timeProvider: timeProvider,
			logger: NullLogger<DirectoryScannerService>.Instance,
			fileSystem: new FileSystem(),
			options: options);

		return (sut, watchedDir);
	}
}
