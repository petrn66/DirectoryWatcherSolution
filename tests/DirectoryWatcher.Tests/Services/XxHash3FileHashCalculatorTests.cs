using DirectoryWatcher.Services;
using DirectoryWatcher.Tests.TestHelpers;

namespace DirectoryWatcher.Tests.Services;

/// <summary>
/// Testy pro XxHash3FileHashCalculator, který zajišťuje výpočet hashů souborů pomocí algoritmu XXH3.
/// </summary>
public sealed class XxHash3FileHashCalculatorTests
{
	private readonly XxHash3FileHashCalculator _sut = new();

	[Fact]
	public async Task ComputeAsync_WhenFilesHaveSameContent_ReturnsSameHash()
	{
		using var temp = new TempDirectory();
		var firstFile = temp.CreateFile("first.txt", "same content");
		var secondFile = temp.CreateFile("second.txt", "same content");

		var firstHash = await _sut.ComputeAsync(firstFile);
		var secondHash = await _sut.ComputeAsync(secondFile);

		Assert.Equal(firstHash, secondHash);
	}

	[Fact]
	public async Task ComputeAsync_WhenFilesHaveDifferentContent_ReturnsDifferentHash()
	{
		using var temp = new TempDirectory();
		var firstFile = temp.CreateFile("first.txt", "first content");
		var secondFile = temp.CreateFile("second.txt", "second content");

		var firstHash = await _sut.ComputeAsync(firstFile);
		var secondHash = await _sut.ComputeAsync(secondFile);

		Assert.NotEqual(firstHash, secondHash);
	}

	[Fact]
	public async Task ComputeAsync_ReturnsNonEmptyHexHash()
	{
		using var temp = new TempDirectory();
		var file = temp.CreateFile("file.txt", "content");

		var hash = await _sut.ComputeAsync(file);

		Assert.NotNull(hash);
		Assert.NotEmpty(hash);
		Assert.Matches("^[0-9A-F]+$", Convert.ToHexString(hash));
	}
}
