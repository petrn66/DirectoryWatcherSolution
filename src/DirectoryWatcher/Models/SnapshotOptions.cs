namespace DirectoryWatcher.Models;

/// <summary>
/// Třída reprezentuje nastavení pro snapshoty adresářů, které jsou uloženy na disku.
/// </summary>
internal sealed record SnapshotOptions
{
	public const string SectionName = "SnapshotSettings";

	/// <summary>
	/// Cesta k adresáři, kde budou uloženy snapshoty. Může být relativní k pracovnímu adresáři aplikace.
	/// </summary>
	public string DataDirectory { get; init; } = "data";

	/// <summary>
	/// Maximální počet paralelních operací při vytváření snapshotů.
	/// </summary>
	public int MaxDegreeOfParallelism { get; init; } = Environment.ProcessorCount;
}

