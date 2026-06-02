using System.IO.Abstractions;
using System.IO.Hashing;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DirectoryWatcher.Infrastructure.Logging;
using DirectoryWatcher.Infrastructure.Serialization;
using DirectoryWatcher.Models;
using Microsoft.Extensions.Options;

namespace DirectoryWatcher.Services;

/// <summary>
/// Ukládá a načítá snapshoty jako JSON soubory v datovém adresáři.
/// Pro každý sledovaný adresář existuje jeden snapshot soubor,
/// pojmenovaný podle složka_XxHash3 hashe cesty adresáře.
/// </summary>
internal sealed partial class SnapshotService : ISnapshotService, IDisposable
{
	[GeneratedRegex(@"[\\/:*?""<>|]")]
	private static partial Regex InvalidCharsRegex();

	private readonly string _dataDirectory;
	private readonly ILogger<SnapshotService> _logger;
	private readonly JsonSerializerOptions _jsonOptions;
	private readonly IFileSystem _fileSystem;
	private readonly SemaphoreSlim _ioLock = new(1, 1);

	public SnapshotService(
		IOptions<SnapshotOptions> options,
		SnapshotJsonSerializerOptions jsonOptions,
		IWebHostEnvironment env,
		IFileSystem fileSystem,
		ILogger<SnapshotService> logger)
	{
		_fileSystem = fileSystem;
		_dataDirectory = _fileSystem.Path.GetFullPath(options.Value.DataDirectory, env.ContentRootPath);
		_jsonOptions = jsonOptions.Value;
		_logger = logger;
		_logger.LogSnapshotStorageInitialized(_dataDirectory);
	}

	/// <summary>
	/// Načte snapshot z disku pro danou cestu adresáře. Pokud soubor neexistuje nebo je poškozený, vrátí null.
	/// </summary>
	/// <param name="directoryPath">Cesta k adresáři, pro který se má načíst snapshot.</param>
	/// <param name="cancellationToken">Token pro zrušení operace.</param>
	/// <returns>Snapshot adresáře nebo null, pokud soubor neexistuje nebo je poškozený.</returns>
	public async Task<DirectorySnapshot?> LoadAsync(string directoryPath, CancellationToken cancellationToken = default)
	{
		var filePath = GetSnapshotFilePath(directoryPath);

		if (!_fileSystem.File.Exists(filePath))
		{
			return null;
		}

		await _ioLock.WaitAsync(cancellationToken);
		try
		{
			using var stream = _fileSystem.FileStream.New(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);

			return await JsonSerializer.DeserializeAsync<DirectorySnapshot>(stream, _jsonOptions, cancellationToken);
		}
		catch (JsonException ex)
		{
			_logger.LogSnapshotCorruptedWarning(ex, filePath);
			return null;
		}
		catch (IOException ex)
		{
			_logger.LogSnapshotLoadFailedWarning(ex, filePath);
			return null;
		}
		finally
		{
			_ = _ioLock.Release();
		}
	}

	/// <summary>
	/// Asynchronně uloží snapshot na disk. 
	/// Pokud cílová složka pro data neexistuje, automaticky ji vytvoří. 
	/// </summary>
	/// <param name="snapshot">Snapshot adresáře, který se má uložit.</param>
	/// <param name="cancellationToken">Token pro zrušení operace.</param>
	/// <returns></returns>
	public async Task SaveAsync(DirectorySnapshot snapshot, CancellationToken cancellationToken = default)
	{
		EnsureDirectoryExists();
		var filePath = GetSnapshotFilePath(snapshot.DirectoryPath);
		var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";

		await _ioLock.WaitAsync(cancellationToken);
		try
		{
			await using (var stream = _fileSystem.FileStream.New(
				tempPath,
				FileMode.Create,
				FileAccess.Write,
				FileShare.None,
				bufferSize: 4096,
				useAsync: true))
			{
				await JsonSerializer.SerializeAsync(stream, snapshot, _jsonOptions, cancellationToken);
			}

			_fileSystem.File.Move(tempPath, filePath, overwrite: true);
		}
		finally
		{
			_ = _ioLock.Release();
		}
	}

	/// <summary>
	/// Smaže snapshot soubor pro danou cestu adresáře. Pokud soubor neexistuje, operace je tichá.
	/// </summary>
	/// <param name="directoryPath">Cesta k adresáři, jehož snapshot se má smazat.</param>
	/// <param name="cancellationToken">Token pro zrušení operace.</param>
	/// <returns></returns>
	public async Task DeleteAsync(string directoryPath, CancellationToken cancellationToken = default)
	{
		var filePath = GetSnapshotFilePath(directoryPath);

		await _ioLock.WaitAsync(cancellationToken);
		try
		{
			_fileSystem.File.Delete(filePath);
		}
		finally
		{
			_ = _ioLock.Release();
		}
	}

	private void EnsureDirectoryExists() => _fileSystem.Directory.CreateDirectory(_dataDirectory);

	private string GetSnapshotFilePath(string directoryPath)
	{
		var lastFolder = _fileSystem.Path.GetFileName(directoryPath.TrimEnd(_fileSystem.Path.DirectorySeparatorChar, _fileSystem.Path.AltDirectorySeparatorChar));
		if (string.IsNullOrEmpty(lastFolder))
		{
			lastFolder = "root";
		}

		lastFolder = InvalidCharsRegex().Replace(lastFolder, "_");

		var normalized = NormalizePathForSnapshotKey(directoryPath);

		var hashBytes = XxHash3.Hash(Encoding.UTF8.GetBytes(normalized));

		var hashHex = Convert.ToHexString(hashBytes);

		return _fileSystem.Path.Combine(_dataDirectory, $"{lastFolder}_{hashHex}.json");
	}

	private string NormalizePathForSnapshotKey(string directoryPath)
	{
		var normalized = _fileSystem.Path.GetFullPath(directoryPath)
			.TrimEnd(_fileSystem.Path.DirectorySeparatorChar, _fileSystem.Path.AltDirectorySeparatorChar);

		return OperatingSystem.IsWindows()
			? normalized.ToUpperInvariant()
			: normalized;
	}

	public void Dispose()
	{
		_ioLock.Dispose();
	}
}
