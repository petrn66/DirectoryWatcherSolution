using DirectoryWatcher.Models;
using DirectoryWatcher.Tests.TestHelpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DirectoryWatcher.Tests.Api;

/// <summary>
/// Spustí celou ASP.NET Core aplikaci in-memory pro HTTP integrační testy.
/// Pro každou testovací třídu vznikne jedna instance.
/// </summary>
public sealed class DirectoryWatcherApiFactory : WebApplicationFactory<Program>
{
	// Sdílené snapshot úložiště pro celou testovací třídu.
	// Různé testy mají různé adresáře
	private readonly TempDirectory _snapshotDir = new();

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder.ConfigureServices(services =>
		{
			services.AddTransient<IOptions<SnapshotOptions>>(provider =>
			{
				var defaultOptions = new SnapshotOptions();
				var testOptions = defaultOptions with { DataDirectory = _snapshotDir.Path };
				return Options.Create(testOptions);
			});
		});
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_snapshotDir.Dispose();
		}

		base.Dispose(disposing);
	}
}
