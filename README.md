# 📁 Directory Watcher

Webová aplikace pro sledování změn souborů a adresářů. Při prvním spuštění zachytí počáteční stav adresáře, každé další spuštění vrátí přehled změn oproti předchozímu stavu — bez databáze, bez automatického sledování.

---

## Obsah

- [Funkce](#funkce)
- [Architektura](#architektura)
- [Technologie](#technologie)
- [Spuštění](#spuštění)
- [Konfigurace](#konfigurace)
- [API](#api)
- [Testy](#testy)
- [Omezení](#omezení)

---

## Funkce

- **Detekce nových** souborů a podadresářů
- **Detekce změněných** souborů (porovnání obsahu přes XXH3 hash, nikoli timestamp)
- **Detekce smazaných** souborů a podadresářů
- **Verzování** — každý soubor začíná na `v1`, každá detekovaná změna obsahu verzi inkrementuje
- **Rekurzivní průchod** — sleduje celý strom podadresářů
- **Reset snapshotu** — umožňuje zapomenout předchozí stav a začít znovu
- **Perzistence bez databáze** — stav je uložen jako JSON soubory na disku

---

## Architektura

```
DirectoryWatcher/
├── Endpoints/                  # HTTP endpointy (Minimal API)
├── Infrastructure/
│   ├── ExceptionHandling/      # Globální zachytávání výjimek → ProblemDetails
│   ├── Filters/                # Validace vstupní cesty (EndpointFilter)
│   ├── Logging/                # Strukturované logy (source-generated)
│   └── Serialization/          # JSON konvertor pro FrozenDictionary
├── Models/                     # Doménové modely a DTO
├── Services/
│   ├── DirectoryScannerService # Orchestrace skenování
│   ├── SnapshotService         # Perzistence (čtení/zápis/smazání JSON)
│   ├── SnapshotComparer        # Výpočet diffu (nové/změněné/smazané)
│   └── XxHash3FileHashCalculator # Detekce změn obsahu souboru
└── wwwroot/                    # SPA frontend (HTML + CSS + JS, bez závislostí)
```

### Tok dat při skenování

```
POST /api/scan
  → DirectoryValidationFilter     ← normalizace a validace cesty
  → DirectoryScannerService
      → SnapshotService.Load()    ← načtení předchozího stavu z disku
      → ScanDirectoryAsync()      ← paralelní průchod + XXH3 hash souborů
      → SnapshotComparer.Compare() ← výpočet diffu
      → SnapshotService.Save()    ← atomický zápis nového snapshotu
  → 200 OK  ScanResult (JSON)
```

### Perzistence snapshotů

Každý sledovaný adresář má vlastní JSON soubor v datovém adresáři (výchozí: `data/`). Název souboru je odvozen z posledního segmentu cesty a XXH3 hashe plné cesty:

```
data/
  mojeProjekty_A3F2C1D8E4B7A091.json
  dokumenty_B9E1F3A2C5D8E7F0.json
```

Zápis je **atomický** — data se nejdříve zapíší do dočasného souboru, který se pak přejmenuje na cílový. Tím je zajištěna konzistence i při výpadku uprostřed zápisu.

---

## Technologie

| Oblast | Technologie |
|--------|-------------|
| Backend | ASP.NET Core 10, Minimal API, C# 14 |
| Hashing | `System.IO.Hashing` — XXH3 (64-bit, velmi rychlý, bez závislostí) |
| Souborový systém | `System.IO.Abstractions` (testovatelnost) |
| Serializace | `System.Text.Json` s `FrozenDictionary` konvertorem |
| Frontend | Vanilla HTML/CSS/JS — žádné NPM závislosti |
| Testy | xUnit, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers` |

---

## Spuštění

### Požadavky

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Lokálně

```bash
git clone <repo-url>
cd DirectoryWatcher

dotnet run --project src/DirectoryWatcher
```

Aplikace se spustí na `https://localhost:54160` (nebo dle `launchSettings.json`).

### Docker

```bash
docker build -t directory-watcher .
docker run -p 8080:8080 -v "$PWD/data:/app/data" directory-watcher
```

Aplikace běží na `http://localhost:8080`.

> **Poznámka k Dockeru:** Sledovaný adresář musí být přístupný uvnitř kontejneru. Připojte ho jako volume:
```bash
docker run -p 8080:8080 `
  -v "$PWD/data:/app/data" `
  -v "C:\Users\petr\projekty:/mnt/projekty:ro" `
  directory-watcher
```

---

## Konfigurace

Nastavení v `appsettings.json`:

```json
{
  "SnapshotSettings": {
    "DataDirectory": "data",
    "MaxDegreeOfParallelism": 4
  }
}
```

| Klíč | Výchozí | Popis |
|------|---------|-------|
| `DataDirectory` | `data` | Adresář pro ukládání JSON snapshotů. Relativní cesta je vůči `ContentRootPath` aplikace, nebo absolutní. |
| `MaxDegreeOfParallelism` | `4` | Počet paralelních vláken při hashování souborů. |

Nastavení lze přepsat přes proměnné prostředí:

```bash
export SnapshotSettings__DataDirectory=/var/data/snapshots
export SnapshotSettings__MaxDegreeOfParallelism=8
```

---

## API

### `POST /api/scan`

Analyzuje zadaný adresář a vrátí přehled změn oproti předchozímu spuštění.

**Request:**
```json
{ "directoryPath": "C:\\Users\\petr\\projekty" }
```

**Response `200 OK`:**
```json
{
  "directoryPath": "C:\\Users\\petr\\projekty",
  "scanTime": "2026-06-01T12:00:00Z",
  "isFirstScan": false,
  "newEntries":       [{ "relativePath": "novy.txt",     "type": "File",      "version": 1 }],
  "changedFiles":     [{ "relativePath": "zmeneny.txt",  "type": "File",      "version": 3 }],
  "deletedEntries":   [{ "relativePath": "smazany.txt",  "type": "File",      "version": 2 }],
  "unchangedEntries": [{ "relativePath": "stejny.txt",   "type": "File",      "version": 1 }]
}
```

**Chybové stavy:**

| HTTP kód | Příčina |
|----------|---------|
| `400 Bad Request` | Prázdná nebo neplatná cesta |
| `422 Unprocessable Entity` | Adresář neexistuje nebo není přístupný |
| `500 Internal Server Error` | Neočekávaná chyba serveru |

---

### `POST /api/reset`

Smaže uložený snapshot pro daný adresář. Následující skenování bude tratováno jako první.

**Request:**
```json
{ "directoryPath": "C:\\Users\\petr\\projekty" }
```

**Response `200 OK`:**
```json
{ "message": "Snapshot byl smazán. Další analýza bude první skenování." }
```

---

## Testy

```bash
dotnet test
```

Testovací projekt pokrývá:

| Vrstva | Typ testů | Nástroj |
|--------|-----------|---------|
| `SnapshotComparer` | Unit testy | xUnit |
| `SnapshotService` | Integrační (disk I/O) | xUnit + `TempDirectory` |
| `DirectoryScannerService` | Integrační (reálné soubory) | xUnit + `TempDirectory` |
| `XxHash3FileHashCalculator` | Unit testy | xUnit |
| HTTP API (`/api/scan`, `/api/reset`) | Integrační (in-memory server) | `WebApplicationFactory` |

Každý test pracuje s izolovaným dočasným adresářem (`TempDirectory`), který se po skončení testu automaticky smaže.

---

## Omezení

### Funkční

**Nedostupné soubory jsou přeskočeny**
Soubory zamčené jiným procesem nebo bez dostatečných oprávnění jsou tiše vynechány (do logu jde varování). Nejsou hlášeny jako chybné ani jako smazané — jejich stav zůstane z předchozího snapshotu.

**Souběžné požadavky na stejný adresář**
`SemaphoreSlim(1,1)` v `SnapshotService` serializuje přístupy k disk I/O. Dva souběžné požadavky na stejný adresář se nezablokují, ale druhý bude čekat na dokončení prvního.

**Symlinky**
Symbolické odkazy na adresáře nejsou následovány (`EnumerationOptions.RecurseSubdirectories` je při symlinky ve výchozím nastavení ignoruje). Symlinky na soubory jsou hashované standardně.

**Přejmenování souboru**
Přejmenování je detekováno jako smazání starého a přidání nového záznamu — verze se neuchovává. Aplikace nemá žádný mechanismus pro detekci identity souboru napříč přejmenováním.

### Výkonnostní

**Škálování počtu souborů**
Pro zadaný limit (100 souborů, 50 MB) je výkon bez problémů. Při tisících souborech začne být JSON snapshot velký a `FrozenDictionary` deserializace pomalejší.

**Škálování velikosti souborů**
Soubory jsou hashované streamingem (4 KB buffer), takže paměťová náročnost je nízká i pro velké soubory. CPU čas je lineárně závislý na velikosti — 50MB soubor trvá řádově desítky ms na XXH3.

### Bezpečnostní

**Žádná autentizace**
API je veřejné. Kdo má přístup k URL, může skenovat jakýkoliv adresář dostupný procesu. Pro produkční nasazení přidejte alespoň API klíč nebo IP whitelist na úrovni reverse proxy.

**Bez whitelistu cest**
Aplikace neomezuje, které adresáře lze skenovat — čte vše, k čemu má OS oprávnění. Zvažte konfiguraci `AllowedRoots` a validaci v `DirectoryValidationFilter`.

**HTTP v Dockeru**
Docker image naslouchá na plain HTTP (`8080`). Pro produkci terminujte TLS na úrovni reverse proxy (nginx, Caddy, Azure Application Gateway).

---

## Struktura projektu

```
DirectoryWatcher/
├── src/
│   └── DirectoryWatcher/           # Hlavní projekt
├── tests/
│   └── DirectoryWatcher.Tests/     # Testy
├── data/                           # Snapshoty (gitignored)
├── Dockerfile
├── DirectoryWatcher.slnx
└── README.md
```