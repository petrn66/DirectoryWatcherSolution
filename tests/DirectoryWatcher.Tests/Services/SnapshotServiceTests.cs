using System.Collections.Frozen;
using System.IO.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;
using DirectoryWatcher.Infrastructure.Serialization;
using DirectoryWatcher.Models;
using DirectoryWatcher.Services;
using DirectoryWatcher.Tests.TestHelpers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DirectoryWatcher.Tests.Services;

/// <summary>
/// Testy pro SnapshotService, který zajišťuje ukládání a načítání snapshotů jako JSON soubory na disk.
/// </summary>
public sealed class SnapshotServiceTests
{
	private static readonly DateTime ScanTime = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

	[Fact]
	public async Task SaveAsync_CreatesSnapshotFile()
	{
		using var temp = new TempDirectory();
		var sut = CreateService(temp, dataDirectory: "snapshots");

		await sut.SaveAsync(CreateSnapshot(temp.CreateDirectory("watched")));

		var snapshotDirectory = temp.Combine("snapshots");
		Assert.True(Directory.Exists(snapshotDirectory));
		Assert.Single(Directory.EnumerateFiles(snapshotDirectory, "*.json"));
	}

	[Fact]
	public async Task LoadAsync_WhenSnapshotExists_ReturnsSnapshot()
	{
		using var temp = new TempDirectory();
		var watchedDirectory = temp.CreateDirectory("watched");
		var sut = CreateService(temp, dataDirectory: "snapshots");
		var snapshot = CreateSnapshot(watchedDirectory);

		await sut.SaveAsync(snapshot);
		var loadedSnapshot = await sut.LoadAsync(watchedDirectory);

		Assert.NotNull(loadedSnapshot);
		Assert.Equal(watchedDirectory, loadedSnapshot.DirectoryPath);
		Assert.Equal(ScanTime, loadedSnapshot.LastScanTime);
		Assert.True(loadedSnapshot.Entries.ContainsKey("file.txt"));
	}

	[Fact]
	public async Task DeleteAsync_RemovesExistingSnapshot()
	{
		using var temp = new TempDirectory();
		var watchedDirectory = temp.CreateDirectory("watched");
		var sut = CreateService(temp, dataDirectory: "snapshots");

		await sut.SaveAsync(CreateSnapshot(watchedDirectory));
		await sut.DeleteAsync(watchedDirectory);

		Assert.Null(await sut.LoadAsync(watchedDirectory));
		Assert.Empty(Directory.EnumerateFiles(temp.Combine("snapshots"), "*.json"));
	}

	[Fact]
	public async Task LoadAsync_WhenSnapshotJsonIsCorrupted_ReturnsNull()
	{
		using var temp = new TempDirectory();
		var watchedDirectory = temp.CreateDirectory("watched");
		var sut = CreateService(temp, dataDirectory: "snapshots");

		await sut.SaveAsync(CreateSnapshot(watchedDirectory));
		var snapshotFile = Assert.Single(Directory.EnumerateFiles(temp.Combine("snapshots"), "*.json"));
		await File.WriteAllTextAsync(snapshotFile, "{ invalid json");

		Assert.Null(await sut.LoadAsync(watchedDirectory));
	}

	[Fact]
	public async Task SaveAsync_UsesSameSnapshotFileForPathWithTrailingSeparator()
	{
		using var temp = new TempDirectory();
		var watchedDirectory = temp.CreateDirectory("watched");
		var sut = CreateService(temp, dataDirectory: "snapshots");

		await sut.SaveAsync(CreateSnapshot(watchedDirectory));
		await sut.SaveAsync(CreateSnapshot(watchedDirectory + Path.DirectorySeparatorChar));

		Assert.Single(Directory.EnumerateFiles(temp.Combine("snapshots"), "*.json"));
	}

	[Fact]
	public async Task SaveAsync_UsesDifferentSnapshotFilesForDifferentDirectories()
	{
		using var temp = new TempDirectory();
		var firstDirectory = temp.CreateDirectory("first");
		var secondDirectory = temp.CreateDirectory("second");
		var sut = CreateService(temp, dataDirectory: "snapshots");

		await sut.SaveAsync(CreateSnapshot(firstDirectory));
		await sut.SaveAsync(CreateSnapshot(secondDirectory));

		Assert.Equal(2, Directory.EnumerateFiles(temp.Combine("snapshots"), "*.json").Count());
	}

	private static SnapshotService CreateService(TempDirectory temp, string dataDirectory)
	{
		var options = Options.Create(new SnapshotOptions
		{
			DataDirectory = dataDirectory,
			MaxDegreeOfParallelism = 1
		});
		var jsonOptions = new SnapshotJsonSerializerOptions(new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true,
			WriteIndented = true,
			Converters = { new JsonStringEnumConverter(), new FrozenSnapshotEntriesConverter() }
		});
		var environment = new FakeWebHostEnvironment
		{
			ContentRootPath = temp.Path,
			WebRootPath = temp.Combine("wwwroot")
		};

		return new SnapshotService(
			options,
			jsonOptions,
			environment,
			new FileSystem(),
			NullLogger<SnapshotService>.Instance);
	}

	private static DirectorySnapshot CreateSnapshot(string directoryPath)
	{
		var entry = new SnapshotEntry
		{
			RelativePath = "file.txt",
			Type = EntryType.File,
			ContentHash = "hash"u8.ToArray(),
			Version = 1,
			LastScanned = ScanTime
		};

		return new DirectorySnapshot(ScanTime, directoryPath, new Dictionary<string, SnapshotEntry>
		{
			[entry.RelativePath] = entry
		}.ToFrozenDictionary(StringComparer.Ordinal));
	}
}
