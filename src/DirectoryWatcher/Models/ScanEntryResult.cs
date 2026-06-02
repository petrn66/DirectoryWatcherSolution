namespace DirectoryWatcher.Models;

/// <summary>
/// Jeden záznam ve výsledku analýzy.
/// </summary>
/// <param name="RelativePath">Relativní cesta k souboru nebo adresáři ve výsledku analýzy.</param>
/// <param name="Type">Typ záznamu - soubor nebo adresář.</param>
/// <param name="Version">Aktuální číslo verze souboru.</param>
internal sealed record ScanEntryResult(string RelativePath, EntryType Type, int Version);
