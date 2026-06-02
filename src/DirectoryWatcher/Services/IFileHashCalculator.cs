namespace DirectoryWatcher.Services;

internal interface IFileHashCalculator
{
	ValueTask<byte[]> ComputeAsync(
		string filePath,
		CancellationToken cancellationToken = default);
}
