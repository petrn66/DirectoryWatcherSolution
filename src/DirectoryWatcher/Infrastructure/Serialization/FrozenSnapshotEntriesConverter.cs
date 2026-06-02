using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using DirectoryWatcher.Models;

namespace DirectoryWatcher.Infrastructure.Serialization;

/// <summary>
/// Konvertor pro serializaci a deserializaci FrozenDictionary<string, SnapshotEntry>.
/// </summary>
internal sealed class FrozenSnapshotEntriesConverter : JsonConverter<FrozenDictionary<string, SnapshotEntry>>
{
	public override FrozenDictionary<string, SnapshotEntry>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		var dict = JsonSerializer.Deserialize<Dictionary<string, SnapshotEntry>>(ref reader, options);
		return dict?.ToFrozenDictionary() ?? FrozenDictionary<string, SnapshotEntry>.Empty;
	}

	public override void Write(Utf8JsonWriter writer, FrozenDictionary<string, SnapshotEntry> value, JsonSerializerOptions options)
	{
		JsonSerializer.Serialize(writer, (IDictionary<string, SnapshotEntry>)value, options);
	}
}
