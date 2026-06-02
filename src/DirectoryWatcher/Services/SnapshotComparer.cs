
using System.Collections.Frozen;
using DirectoryWatcher.Models;

namespace DirectoryWatcher.Services;

/// <summary>
/// Třída implementuje logiku porovnávání aktuálního stavu adresáře (aktuální záznamy) s předchozím snímkem (předchozí záznamy). 
/// Určuje, které položky jsou nové, které byly změněny, které smazány a které zůstaly beze změny. 
/// Na základě tohoto porovnání vytváří aktualizovaný snímek adresáře s novými verzemi záznamů. 
/// Tento proces umožňuje efektivní sledování změn v adresáři mezi jednotlivými skeny.
/// </summary>
internal sealed class SnapshotComparer : ISnapshotComparer
{
	/// <summary>
	/// Porovná aktuální záznamy se záznamy z předchozího snímku a určí, které položky jsou nové, které byly změněny, které smazány a které zůstaly beze změny. 
	/// Vytvoří také aktualizovaný snímek adresáře s novými verzemi záznamů.
	/// </summary>
	/// <param name="currentEntries">Aktuální záznamy adresáře.</param>
	/// <param name="previous">Předchozí snímek adresáře.</param>
	/// <param name="scanTime">Čas provedení skenování.</param>
	/// <param name="directoryPath">Cesta k adresáři, který se porovnává.</param>
	/// <returns>Výsledek porovnání snímků adresáře.</returns>
	public ScanComparisonResult Compare(
		FrozenDictionary<string, SnapshotEntry> currentEntries,
		DirectorySnapshot? previous,
		DateTime scanTime,
		string directoryPath)
	{
		bool isFirstScan = previous is null;
		int currentCount = currentEntries.Count;

		var newEntries = new List<ScanEntryResult>();
		var changedFiles = new List<ScanEntryResult>();
		var unchangedEntries = new List<ScanEntryResult>();
		var deletedEntries = new List<ScanEntryResult>();
		var updatedEntries = new Dictionary<string, SnapshotEntry>(currentCount);

		// První scan
		if (isFirstScan)
		{
			foreach (var (relativePath, current) in currentEntries)
			{
				updatedEntries.Add(relativePath, current with { LastScanned = scanTime });
				unchangedEntries.Add(MakeResult(relativePath, current.Type, 1));
			}

			return CreateResult(directoryPath, scanTime, updatedEntries, newEntries, changedFiles, deletedEntries, unchangedEntries);
		}

		// BĚŽNÝ SCAN
		var previousEntries = previous!.Entries;

		foreach (var (relativePath, current) in currentEntries)
		{
			if (!previousEntries.TryGetValue(relativePath, out var prevEntry))
			{
				// Nový soubor
				updatedEntries.Add(relativePath, current with { LastScanned = scanTime });
				newEntries.Add(MakeResult(relativePath, current.Type, 1));
			}
			// Detekce změny typu (Složka -> Soubor, nebo Soubor -> Složka)
			else if (current.Type != prevEntry.Type)
			{
				// Nový typ začíná znovu od verze 1
				updatedEntries.Add(relativePath, current with { Version = 1, LastScanned = scanTime });
				newEntries.Add(MakeResult(relativePath, current.Type, 1));

				// Starý typ nahlásíme jako smazaný
				deletedEntries.Add(MakeResult(relativePath, prevEntry.Type, prevEntry.Version));
			}
			else if (current.Type == EntryType.File && !current.ContentHash.AsSpan().SequenceEqual(prevEntry.ContentHash.AsSpan()))
			{
				// Změněný soubor
				int newVersion = prevEntry.Version + 1;
				updatedEntries.Add(relativePath, current with { Version = newVersion, LastScanned = scanTime });
				changedFiles.Add(MakeResult(relativePath, EntryType.File, newVersion));
			}
			else
			{
				// Beze změny
				updatedEntries.Add(relativePath, prevEntry with { LastScanned = scanTime });
				unchangedEntries.Add(MakeResult(relativePath, prevEntry.Type, prevEntry.Version));
			}
		}

		// Zjištění smazaných záznamů
		foreach (var (relativePath, prev) in previousEntries)
		{
			if (!currentEntries.ContainsKey(relativePath))
			{
				deletedEntries.Add(MakeResult(relativePath, prev.Type, prev.Version));
			}
		}

		return CreateResult(directoryPath, scanTime, updatedEntries, newEntries, changedFiles, deletedEntries, unchangedEntries);
	}

	private static ScanComparisonResult CreateResult(
		string path, DateTime scanTime, Dictionary<string, SnapshotEntry> entries,
		List<ScanEntryResult> added, List<ScanEntryResult> changed, List<ScanEntryResult> deleted, List<ScanEntryResult> unchanged)
	{
		SortResults(added);
		SortResults(changed);
		SortResults(deleted);
		SortResults(unchanged);

		var snapshot = new DirectorySnapshot(scanTime, path, entries.ToFrozenDictionary<string, SnapshotEntry>());

		return new ScanComparisonResult(added, changed, deleted, unchanged, snapshot);
	}

	private static ScanEntryResult MakeResult(string path, EntryType type, int version) =>
		new(path, type, version);

	private static void SortResults(List<ScanEntryResult> entries) => entries.Sort(static (a, b) =>
																			   string.CompareOrdinal(a.RelativePath, b.RelativePath));
}
