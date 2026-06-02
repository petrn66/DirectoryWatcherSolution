namespace DirectoryWatcher.Models;

/// <summary>
/// Reprezentuje jeden záznam (soubor nebo adresář) uložený ve snapshotu.
/// </summary>
internal sealed record SnapshotEntry
{
	/// <summary>
	/// Relativní cesta k souboru nebo adresáři ve snapshotu.
	/// </summary>
	public required string RelativePath { get; init; } = string.Empty;

	/// <summary>
	/// Typ záznamu - soubor nebo adresář. Pro adresáře je ContentHash prázdný a verze je vždy 1.
	/// </summary>
	public required EntryType Type { get; init; }

	/// <summary>
	/// Hash obsahu souboru. Pro adresáře je pole prázdné.
	/// </summary>
	public required byte[] ContentHash { get; init; } = [];

	/// <summary>
	/// Číslo verze. Začíná na 1, s každou změnou obsahu se navyšuje o 1.
	/// </summary>
	public required int Version { get; init; } = 1;

	/// <summary>
	/// Čas posledního skenování tohoto záznamu.
	/// </summary>
	public DateTime LastScanned { get; init; }
}
