/* ------------------------------------------------------------------ */
/* UI Controller & Bezpečné funkce                                    */
/* ------------------------------------------------------------------ */
const UI = {
    $: (id) => document.getElementById(id),

    // Bezpečné nastavení textu
    setTxt: (id, text) => { const el = UI.$(id); if (el) el.textContent = text; },

    // Přepínání stavů
    setLoading: (show) => UI.$('loadingRow')?.classList.toggle('hidden', !show),
    toggleResults: (show) => UI.$('results')?.classList.toggle('hidden', !show),
    showError: (msg) => { UI.setTxt('errorMsg', msg); UI.$('errorBox')?.classList.remove('hidden'); },
    hideError: () => UI.$('errorBox')?.classList.add('hidden'),
    setButtons: (disabled) => {
        UI.$('scanBtn').disabled = disabled;
        UI.$('resetBtn').disabled = disabled;
    }
};

/* ------------------------------------------------------------------ */
/* Logika zobrazení a seznamů                                        */
/* ------------------------------------------------------------------ */
function toggleList(sectionHead, listId, btnId) {
    const list = UI.$(listId);
    const btn = UI.$(btnId);
    if (!list || !btn) return;

    const isHidden = list.classList.toggle('hidden');
    btn.textContent = isHidden ? 'Zobrazit' : 'Skrýt';
    sectionHead.setAttribute('aria-expanded', !isHidden);
}

function entryIcon(type, path) {
    if (type === 'Directory') return '📂';
    const ext = (path.split('.').pop() || '').toLowerCase();
    const MAP = {
        txt: '📄', md: '📝', pdf: '📕', doc: '📘', docx: '📘', xls: '📗', xlsx: '📗', csv: '📊',
        json: '🔧', xml: '🔧', yaml: '🔧', yml: '🔧', toml: '🔧', cfg: '🔧', conf: '🔧',
        js: '📜', ts: '📜', jsx: '📜', tsx: '📜', vue: '📜', cs: '📜', py: '📜', java: '📜', cpp: '📜', c: '📜', go: '📜', rs: '📜',
        html: '🌐', css: '🎨', scss: '🎨', png: '🖼️', jpg: '🖼️', jpeg: '🖼️', gif: '🖼️', svg: '🖼️', ico: '🖼️', webp: '🖼️',
        zip: '📦', tar: '📦', gz: '📦', rar: '📦', '7z': '📦', mp4: '🎬', avi: '🎬', mkv: '🎬', mp3: '🎵', wav: '🎵',
        exe: '⚙️', dll: '⚙️', sh: '⚙️', bat: '⚙️', ps1: '⚙️',
    };
    return MAP[ext] || '📄';
}

function renderEntry(entry, verClass) {
    const item = document.createElement('li');
    item.className = 'entry-item';

    const left = document.createElement('div');
    left.className = 'entry-left';

    const icon = document.createElement('span');
    icon.className = 'entry-icon';
    icon.textContent = entryIcon(entry.type, entry.relativePath);

    const path = document.createElement('span');
    path.className = 'entry-path';
    path.title = entry.relativePath;
    path.textContent = entry.relativePath;

    const type = document.createElement('span');
    type.className = 'entry-type';
    type.textContent = `(${entry.type === 'Directory' ? 'adresář' : 'soubor'})`;

    const version = document.createElement('span');
    version.className = `ver-tag ${verClass}`;
    version.textContent = `v${entry.version}`;

    left.append(icon, path, type);
    item.append(left, version);

    return item;
}

function fillList(listId, entries, verClass) {
    const ul = UI.$(listId);
    if (!ul) return;
    ul.replaceChildren();

    if (!entries.length) {
        const empty = document.createElement('li');
        empty.className = 'empty-note';
        empty.textContent = '—';
        ul.append(empty);
        return;
    }

    // Výkonná optimalizace pomocí DocumentFragment
    const fragment = document.createDocumentFragment();
    entries.forEach(e => fragment.appendChild(renderEntry(e, verClass)));
    ul.append(fragment);
}

/* ------------------------------------------------------------------ */
/* Hlavní funkce (API)                                               */
/* ------------------------------------------------------------------ */
async function startScan() {
    const path = UI.$('dirPath')?.value.trim();
    if (!path) { UI.showError('Zadejte cestu k adresáři.'); return; }

    UI.hideError();
    UI.setButtons(true);
    UI.setLoading(true);
    UI.toggleResults(false);

    try {
        const res = await fetch('/api/scan', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ directoryPath: path })
        });
        const data = await res.json();

        if (!res.ok) {
            UI.showError(data.detail || data.title || 'Nastala chyba.');
            return;
        }
        renderResults(data);
    } catch (err) {
        UI.showError('Nepodařilo se spojit se serverem: ' + err.message);
    } finally {
        UI.setButtons(false);
        UI.setLoading(false);
    }
}

async function resetSnapshot() {
    const path = UI.$('dirPath')?.value.trim();
    if (!path) { UI.showError('Zadejte cestu k adresáři.'); return; }
    if (!confirm('Opravdu smazat uložený snapshot?')) return;

    UI.setButtons(true);
    try {
        const res = await fetch('/api/reset', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ directoryPath: path })
        });
        if (!res.ok) { UI.showError('Reset se nezdařil.'); return; }
        UI.toggleResults(false);
        alert('Snapshot byl smazán.');
    } catch (err) {
        UI.showError('Chyba: ' + err.message);
    } finally {
        UI.setButtons(false);
    }
}

/* ------------------------------------------------------------------ */
/* Vykreslení výsledků                                               */
/* ------------------------------------------------------------------ */
function renderResults(data) {
    UI.toggleResults(true);

    UI.setTxt('metaPath', data.directoryPath);
    UI.setTxt('metaTime', new Date(data.scanTime).toLocaleString('cs-CZ'));

    const isFirst = data.isFirstScan;
    const hasChanges = (data.newEntries.length + data.changedFiles.length + data.deletedEntries.length) > 0;

    UI.$('firstScanBanner')?.classList.toggle('hidden', !isFirst);
    UI.$('noChangesBanner')?.classList.toggle('hidden', isFirst || hasChanges);

    UI.setTxt('sumNew', isFirst ? 0 : data.newEntries.length);
    UI.setTxt('sumChanged', data.changedFiles.length);
    UI.setTxt('sumDeleted', isFirst ? 0 : data.deletedEntries.length);
    UI.setTxt('sumUnchanged', data.unchangedEntries.length);

    // Konfigurace sekcí
    const sections = [
        { id: 'secNew', list: 'listNew', btn: 'btnNew', pill: 'pillNew', count: isFirst ? 0 : data.newEntries.length, data: data.newEntries, color: 'ver-green' },
        { id: 'secChanged', list: 'listChanged', btn: 'btnChanged', pill: 'pillChanged', count: data.changedFiles.length, data: data.changedFiles, color: 'ver-yellow' },
        { id: 'secDeleted', list: 'listDeleted', btn: 'btnDeleted', pill: 'pillDeleted', count: isFirst ? 0 : data.deletedEntries.length, data: data.deletedEntries, color: 'ver-red' }
    ];

    sections.forEach(s => {
        const sec = UI.$(s.id);
        if (sec) {
            sec.classList.toggle('hidden', s.count === 0);
            if (s.count > 0) {
                UI.setTxt(s.pill, s.count);
                fillList(s.list, s.data, s.color);
            }
        }
    });

    UI.setTxt('pillUnchanged', data.unchangedEntries.length);
    UI.setTxt('titleUnchanged', isFirst ? 'Zachycené soubory' : 'Beze změny');
    fillList('listUnchanged', data.unchangedEntries, 'ver-muted');
}

/* ------------------------------------------------------------------ */
/* Inicializace (Event Delegation)                                   */
/* ------------------------------------------------------------------ */
document.addEventListener('DOMContentLoaded', () => {
    // Event listener pro tlačítka
    UI.$('scanForm')?.addEventListener('submit', e => e.preventDefault());
    UI.$('dirPath')?.addEventListener('keydown', e => { if (e.key === 'Enter') startScan(); });
    UI.$('scanBtn')?.addEventListener('click', startScan);
    UI.$('resetBtn')?.addEventListener('click', resetSnapshot);

    // Delegování událostí pro sekce (rychlejší a čistší)
    document.addEventListener('click', (e) => {
        const section = e.target.closest('.section-head');
        if (section) {
            toggleList(section, section.dataset.listId, section.dataset.buttonId);
        }
    });

    // Podpora klávesnice pro sekce
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') {
            const section = e.target.closest('.section-head');
            if (section) {
                e.preventDefault();
                toggleList(section, section.dataset.listId, section.dataset.buttonId);
            }
        }
    });
});
