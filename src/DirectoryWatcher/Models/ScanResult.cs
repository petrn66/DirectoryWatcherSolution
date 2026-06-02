namespace DirectoryWatcher.Models;


/// <summary>
/// Výsledek analýzy adresáře vrácený přes API.
/// </summary>
/// <param name="DirectoryPath"></param>
/// <param name="ScanTime"></param>
/// <param name="IsFirstScan">true = první spuštění, stav byl právě zachycen poprvé.</param>
internal sealed record ScanResult(string DirectoryPath, DateTime ScanTime, bool IsFirstScan)
{
	/// <summary>
	/// Nové soubory a podadresáře (od minulé analýzy).
	/// </summary>
	public List<ScanEntryResult> NewEntries { get; init; } = [];

	/// <summary>
	/// Soubory, jejichž obsah se změnil.
	/// </summary>
	public List<ScanEntryResult> ChangedFiles { get; init; } = [];

	/// <summary>
	/// Odstraněné soubory a podadresáře.
	/// </summary> 
	public List<ScanEntryResult> DeletedEntries { get; init; } = [];

	/// <summary>
	/// Soubory a adresáře beze změny (pro úplný přehled).
	/// </summary>
	public List<ScanEntryResult> UnchangedEntries { get; init; } = [];
}
