using System.IO.Hashing;

namespace DirectoryWatcher.Services;

internal sealed class XxHash3FileHashCalculator : IFileHashCalculator
{
	public async ValueTask<byte[]> ComputeAsync(
		string filePath,
		CancellationToken cancellationToken = default)
	{
		using var stream = new FileStream(
				filePath,
				FileMode.Open,
				FileAccess.Read,
				FileShare.ReadWrite,
				bufferSize: 4096,
				options: FileOptions.Asynchronous | FileOptions.SequentialScan);

		var hashProvider = new XxHash3();
		await hashProvider.AppendAsync(stream, cancellationToken);

		return hashProvider.GetCurrentHash();
	}
}
