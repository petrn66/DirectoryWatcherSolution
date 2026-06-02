namespace DirectoryWatcher.Tests.TestHelpers;

public sealed class TempDirectory : IDisposable
{
	public TempDirectory()
	{
		Path = System.IO.Path.Combine(
			System.IO.Path.GetTempPath(),
			$"DirectoryWatcher.Tests.{Guid.NewGuid():N}");

		Directory.CreateDirectory(Path);
	}

	public string Path { get; }

	public string CreateDirectory(params string[] paths)
	{
		var directoryPath = Combine(paths);
		Directory.CreateDirectory(directoryPath);
		return directoryPath;
	}

	public string CreateFile(string relativePath, string contents)
	{
		var filePath = System.IO.Path.Combine(Path, relativePath);
		var directory = System.IO.Path.GetDirectoryName(filePath);

		if (!string.IsNullOrEmpty(directory))
			Directory.CreateDirectory(directory);

		File.WriteAllText(filePath, contents);
		return filePath;
	}

	public string Combine(params string[] paths)
	{
		return paths.Aggregate(Path, System.IO.Path.Combine);
	}

	public void Dispose()
	{
		try
		{
			if (Directory.Exists(Path))
				Directory.Delete(Path, recursive: true);
		}
		catch (IOException ex)
		{
			System.Diagnostics.Debug.WriteLine($"Smazání selhalo (IO): {ex.Message}");
		}
		catch (UnauthorizedAccessException ex)
		{
			System.Diagnostics.Debug.WriteLine($"Smazání selhalo (Auth): {ex.Message}");
		}
	}
}
