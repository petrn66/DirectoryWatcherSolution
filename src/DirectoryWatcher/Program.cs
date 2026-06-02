using System.IO.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;
using DirectoryWatcher.Infrastructure.ExceptionHandling;
using DirectoryWatcher.Infrastructure.Filters;
using DirectoryWatcher.Infrastructure.Serialization;
using DirectoryWatcher.Models;
using DirectoryWatcher.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ISnapshotService, SnapshotService>();
builder.Services.AddSingleton<ISnapshotComparer, SnapshotComparer>();
builder.Services.AddSingleton<IFileHashCalculator, XxHash3FileHashCalculator>();
builder.Services.AddSingleton<IDirectoryScannerService, DirectoryScannerService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IFileSystem, FileSystem>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddSingleton(_ => new SnapshotJsonSerializerOptions(CreateSnapshotJsonOptions(builder.Environment)));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureHttpJson(options.SerializerOptions));

builder.Services.AddOptions<SnapshotOptions>()
	.Bind(builder.Configuration.GetSection(SnapshotOptions.SectionName))
	.Validate(options => !string.IsNullOrWhiteSpace(options.DataDirectory), "Snapshot adresář je povinný.")
	.Validate(options => options.MaxDegreeOfParallelism > 0, "Maximalni pocet paralelních úloh musí být větší než nula.")
	.ValidateOnStart();
builder.Services.AddOpenApi();


var app = builder.Build();

app.UseExceptionHandler();
app.UseStaticFiles();

var apiGroup = app.MapGroup("/api")
				  .WithTags("Adresářový monitoring");

// POST /api/scan
apiGroup.MapPost("/scan", async (
	ScanRequest request,
	IDirectoryScannerService scanner,
	CancellationToken cancellationToken = default) =>
{
	var result = await scanner.ScanAsync(request.DirectoryPath, cancellationToken);
	return TypedResults.Ok(result);
})
.WithName("ScanDirectory")
.WithSummary("Analyzuje adresář a hlásí změny od posledního spuštění")
.WithDescription("Při prvním spuštění zachytí počáteční stav. Každé další spuštění vrátí diff.")
.AddEndpointFilter(DirectoryValidationFilter.Validate(requireExistingDirectory: true));

// POST /api/reset
apiGroup.MapPost("/reset", async (
	ScanRequest request,
	ISnapshotService snapshotService,
	CancellationToken cancellationToken = default) =>
{
	await snapshotService.DeleteAsync(request.DirectoryPath, cancellationToken);
	return TypedResults.Ok(new { message = "Snapshot byl smazán. Další analýza bude první skenování." });
})
.WithName("ResetSnapshot")
.WithSummary("Smaže uložený snapshot pro daný adresář")
.WithDescription("Použijte, pokud chcete vynutit, že další analýza bude považována za první skenování.")
.AddEndpointFilter(DirectoryValidationFilter.Validate(requireExistingDirectory: false));

if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
}
app.MapFallbackToFile("index.html");
app.Run();

static JsonSerializerOptions CreateSnapshotJsonOptions(IHostEnvironment environment)
{
	var options = new JsonSerializerOptions();
	ConfigureSharedJson(options, environment);
	return options;
}

void ConfigureHttpJson(JsonSerializerOptions options)
{
	ConfigureSharedJson(options, builder.Environment);
}

static void ConfigureSharedJson(JsonSerializerOptions options, IHostEnvironment environment)
{
	options.PropertyNameCaseInsensitive = true;
	options.WriteIndented = environment.IsDevelopment();
	options.Converters.Add(new JsonStringEnumConverter());
	options.Converters.Add(new FrozenSnapshotEntriesConverter());
}
