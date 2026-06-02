using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace DirectoryWatcher.Tests.TestHelpers;

public sealed class FakeWebHostEnvironment : IWebHostEnvironment
{
	public string ApplicationName { get; set; } = "DirectoryWatcher.Tests";

	public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

	public string ContentRootPath { get; set; } = string.Empty;

	public string EnvironmentName { get; set; } = "Test";

	public string WebRootPath { get; set; } = string.Empty;

	public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
