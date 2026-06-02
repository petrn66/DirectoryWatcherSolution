using System.Text.Json;

namespace DirectoryWatcher.Infrastructure.Serialization;

internal sealed class SnapshotJsonSerializerOptions(JsonSerializerOptions value)
{
	public JsonSerializerOptions Value { get; } = value;
}
