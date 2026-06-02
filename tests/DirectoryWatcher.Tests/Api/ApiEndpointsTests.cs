using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DirectoryWatcher.Tests.TestHelpers;

namespace DirectoryWatcher.Tests.Api;

/// <summary>
/// Integrační testy HTTP vrstvy.
/// Testuje cestu: HTTP požadavek, validační filtr, handler, JSON odpověď.
/// </summary>
public sealed class ApiEndpointsTests : IClassFixture<DirectoryWatcherApiFactory>, IDisposable
{
	private readonly HttpClient _client;
	private readonly TempDirectory _watchedDir = new();

	public ApiEndpointsTests(DirectoryWatcherApiFactory factory)
	{
		_client = factory.CreateClient();
	}

	public void Dispose() => _watchedDir.Dispose();

	[Fact]
	public async Task Scan_WithEmptyPath_Returns400WithValidationProblem()
	{
		var response = await PostScanAsync(directoryPath: "");

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		var json = await ParseJsonAsync(response);
		Assert.True(json.TryGetProperty("errors", out _), "Očekávána 'errors' sekce v ProblemDetails");
	}

	[Fact]
	public async Task Scan_WithWhitespacePath_Returns400()
	{
		var response = await PostScanAsync(directoryPath: "   ");

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task Scan_WithNonExistentDirectory_Returns422()
	{
		var nonExistentPath = Path.Combine(Path.GetTempPath(), $"nonexistent-{Guid.NewGuid():N}");

		var response = await PostScanAsync(directoryPath: nonExistentPath);

		Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
	}

	[Fact]
	public async Task Reset_WithEmptyPath_Returns400()
	{
		var response = await PostResetAsync(directoryPath: "");

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task Scan_FirstScan_Returns200()
	{
		var response = await PostScanAsync(_watchedDir.Path);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}

	[Fact]
	public async Task Scan_FirstScan_SetsIsFirstScanTrue()
	{
		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		Assert.True(json.GetProperty("isFirstScan").GetBoolean());
	}

	[Fact]
	public async Task Scan_FirstScan_ResponseContainsCorrectDirectoryPath()
	{
		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		var returnedPath = json.GetProperty("directoryPath").GetString();
		Assert.Equal(
			Path.GetFullPath(_watchedDir.Path),
			returnedPath,
			ignoreCase: OperatingSystem.IsWindows());
	}

	[Fact]
	public async Task Scan_SecondScan_SetsIsFirstScanFalse()
	{
		await PostScanAsync(_watchedDir.Path);

		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		Assert.False(json.GetProperty("isFirstScan").GetBoolean());
	}

	[Fact]
	public async Task Scan_SecondScan_NoChanges_AllListsAreEmpty()
	{
		_watchedDir.CreateFile("stable.txt", "content");
		await PostScanAsync(_watchedDir.Path);

		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		Assert.Equal(0, json.GetProperty("newEntries").GetArrayLength());
		Assert.Equal(0, json.GetProperty("changedFiles").GetArrayLength());
		Assert.Equal(0, json.GetProperty("deletedEntries").GetArrayLength());
		Assert.Equal(1, json.GetProperty("unchangedEntries").GetArrayLength());
	}

	// Detekce změn přes API

	[Fact]
	public async Task Scan_WhenNewFileAdded_DetectsItInNextScan()
	{
		await PostScanAsync(_watchedDir.Path);
		_watchedDir.CreateFile("new.txt", "hello");

		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		var newEntries = json.GetProperty("newEntries");
		Assert.Equal(1, newEntries.GetArrayLength());
		Assert.Equal("new.txt", newEntries[0].GetProperty("relativePath").GetString());
		Assert.Equal("File", newEntries[0].GetProperty("type").GetString());
		Assert.Equal(1, newEntries[0].GetProperty("version").GetInt32());
	}

	[Fact]
	public async Task Scan_WhenFileModified_DetectsChangedFileWithIncrementedVersion()
	{
		_watchedDir.CreateFile("file.txt", "original");
		await PostScanAsync(_watchedDir.Path);
		File.WriteAllText(Path.Combine(_watchedDir.Path, "file.txt"), "modified");

		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		var changedFiles = json.GetProperty("changedFiles");
		Assert.Equal(1, changedFiles.GetArrayLength());
		Assert.Equal(2, changedFiles[0].GetProperty("version").GetInt32());
	}

	[Fact]
	public async Task Scan_WhenFileDeleted_DetectsDeletedFile()
	{
		_watchedDir.CreateFile("bye.txt", "content");
		await PostScanAsync(_watchedDir.Path);
		File.Delete(Path.Combine(_watchedDir.Path, "bye.txt"));

		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		var deletedEntries = json.GetProperty("deletedEntries");
		Assert.Equal(1, deletedEntries.GetArrayLength());
		Assert.Equal("bye.txt", deletedEntries[0].GetProperty("relativePath").GetString());
	}

	// Reset

	[Fact]
	public async Task Reset_AfterFirstScan_Returns200()
	{
		await PostScanAsync(_watchedDir.Path);

		var response = await PostResetAsync(_watchedDir.Path);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}

	[Fact]
	public async Task Reset_WhenNoSnapshotExists_Returns200()
	{
		var response = await PostResetAsync(_watchedDir.Path);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
	}

	[Fact]
	public async Task Reset_ThenScan_TreatsNextScanAsFirstScan()
	{
		await PostScanAsync(_watchedDir.Path); // první scan
		await PostResetAsync(_watchedDir.Path); // smazání snapshotu

		var response = await PostScanAsync(_watchedDir.Path); // scan po resetu

		var json = await ParseJsonAsync(response);
		Assert.True(json.GetProperty("isFirstScan").GetBoolean());
	}

	[Fact]
	public async Task Reset_ThenScan_ForgetsPreviousVersions()
	{
		// Soubor byl změněn — v2. Po resetu by měla být opět v1.
		_watchedDir.CreateFile("file.txt", "v1");
		await PostScanAsync(_watchedDir.Path);
		File.WriteAllText(Path.Combine(_watchedDir.Path, "file.txt"), "v2");
		await PostScanAsync(_watchedDir.Path); // v2

		await PostResetAsync(_watchedDir.Path);
		var response = await PostScanAsync(_watchedDir.Path);

		var json = await ParseJsonAsync(response);
		// Po resetu je vše "beze změny" s v1
		var unchangedEntries = json.GetProperty("unchangedEntries");
		Assert.Equal(1, unchangedEntries.GetArrayLength());
		Assert.Equal(1, unchangedEntries[0].GetProperty("version").GetInt32());
	}

	// Helpers

	private Task<HttpResponseMessage> PostScanAsync(string directoryPath) =>
		_client.PostAsJsonAsync("/api/scan", new { directoryPath });

	private Task<HttpResponseMessage> PostResetAsync(string directoryPath) =>
		_client.PostAsJsonAsync("/api/reset", new { directoryPath });

	private static async Task<JsonElement> ParseJsonAsync(HttpResponseMessage response)
	{
		var content = await response.Content.ReadAsStringAsync();
		return JsonSerializer.Deserialize<JsonElement>(content, new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		});
	}
}
