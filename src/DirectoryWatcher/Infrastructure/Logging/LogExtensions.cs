namespace DirectoryWatcher.Infrastructure.Logging;

internal static partial class LogExtensions
{
	// --- Logy pro GlobalExceptionHandler ---
	[LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Nezachycená výjimka: TraceId: {TraceId}")]
	public static partial void LogUnhandledException(this ILogger logger, Exception exception, string traceId);

	// --- Logy pro DirectoryScannerService ---
	[LoggerMessage(EventId = 101, Level = LogLevel.Information, Message = "Zahájení analýzy adresáře: {Path}")]
	public static partial void LogScanStarted(this ILogger logger, string path);

	[LoggerMessage(EventId = 102, Level = LogLevel.Information, Message = "Analýza dokončena [{Path}]. Nové: {New}, Změněné: {Changed}, Odstraněné: {Deleted}, Beze změny: {Unchanged}")]
	public static partial void LogScanFinished(this ILogger logger, string path, int @new, int changed, int deleted, int unchanged);

	[LoggerMessage(EventId = 103, Level = LogLevel.Warning, Message = "Soubor '{FilePath}' nelze přečíst, bude přeskočen.")]
	public static partial void LogFileReadWarning(this ILogger logger, Exception exception, string filePath);

	// --- Logy pro SnapshotService ---
	[LoggerMessage(EventId = 201, Level = LogLevel.Information, Message = "Snapshot úložiště: {DataDirectory}")]
	public static partial void LogSnapshotStorageInitialized(this ILogger logger, string dataDirectory);

	[LoggerMessage(EventId = 202, Level = LogLevel.Warning, Message = "Snapshot '{SnapshotPath}' je poškozený a bude ignorován.")]
	public static partial void LogSnapshotCorruptedWarning(this ILogger logger, Exception exception, string snapshotPath);

	[LoggerMessage(EventId = 203, Level = LogLevel.Warning, Message = "Snapshot '{SnapshotPath}' nelze načíst a bude ignorován.")]
	public static partial void LogSnapshotLoadFailedWarning(this ILogger logger, Exception exception, string snapshotPath);
}
