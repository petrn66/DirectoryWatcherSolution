namespace DirectoryWatcher.Models;

/// <summary>
/// Požadavek na analýzu adresáře.
/// </summary>
/// <param name="DirectoryPath">Cesta k adresáři, který má být analyzován.</param>
internal record ScanRequest(string DirectoryPath);
