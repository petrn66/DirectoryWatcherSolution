using System.Collections.Frozen;

namespace DirectoryWatcher.Models;

/// <summary>
/// Reprezentuje snapshot adresáře v konkrétním čase. Obsahuje čas posledního skenování a kolekci záznamů (souborů/adresářů).
/// </summary>
/// <param name="LastScanTime">Čas posledního skenování adresáře.</param>
/// <param name="DirectoryPath">Cesta k adresáři, ke kterému snapshot patří.</param>
/// <param name="Entries">Relativní cesta, záznam o souboru/adresáři.</param>
internal sealed record DirectorySnapshot(DateTime LastScanTime, string DirectoryPath, FrozenDictionary<string, SnapshotEntry> Entries)
{
}
