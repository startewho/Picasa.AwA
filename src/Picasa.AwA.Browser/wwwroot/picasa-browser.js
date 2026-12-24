// Folder selection for the WASM build via <input type="file" webkitdirectory>.
// Selected File objects stay in the browser; C# reads their bytes into WASM memory only when decoding.

const FIELD = '\u001f';
const RECORD = '\n';
const files = new Map();
let counter = 0;
let cancelActivePicker = null;
let pendingDrop = null;

// File and directory drops are snapshotted synchronously in the window capture phase, then traversed
// asynchronously through webkitGetAsEntry. AwAUI's canvas drop still fires so C# takes the pending payload.
function encodeFileRecord(file, relativePath, subfolderDepth = 0) {
    const id = ++counter;
    files.set(id, file);
    const name = file.name || 'image';
    const relative = relativePath || name;
    const size = typeof file.size === 'number' && file.size > 0 ? file.size : 0;
    const modified = typeof file.lastModified === 'number' ? file.lastModified : 0;
    return [
        id,
        encodeURIComponent(name),
        encodeURIComponent(relative),
        size,
        Math.round(modified),
        encodeURIComponent(file.type || ''),
        Math.max(0, subfolderDepth | 0),
    ].join(FIELD);
}

function relativeSubfolderDepth(relativePath) {
    const parts = String(relativePath || '').replace(/\\/g, '/').split('/').filter((part) => part.length > 0);
    // webkitRelativePath starts with the selected root folder name, so depth <= 1 means direct children.
    return Math.max(0, parts.length - 2);
}

function readEntryFile(entry) {
    return new Promise((resolve) => {
        try { entry.file(resolve, () => resolve(null)); }
        catch { resolve(null); }
    });
}

async function walkEntry(entry, prefix, records, subfolderDepth = 0) {
    if (!entry) return;
    if (entry.isFile) {
        const file = await readEntryFile(entry);
        if (!file) return;
        const relative = prefix ? prefix + '/' + (file.name || entry.name || 'image') : (file.name || entry.name || 'image');
        records.push(encodeFileRecord(file, relative, subfolderDepth));
        return;
    }
    if (!entry.isDirectory) return;
    const isRoot = prefix.length === 0;
    const dirPrefix = isRoot ? entry.name : prefix + '/' + entry.name;
    const childDepth = isRoot ? 0 : subfolderDepth + 1;
    const reader = entry.createReader();
    while (true) {
        const batch = await new Promise((resolve) => reader.readEntries(resolve, () => resolve([])));
        if (!batch || batch.length === 0) break;
        for (const child of batch) await walkEntry(child, dirPrefix, records, childDepth);
    }
}

function isFileDrag(dt) {
    if (!dt) return false;
    try {
        if (dt.files && dt.files.length > 0) return true;
    } catch { }
    try {
        if (dt.types) {
            for (const type of Array.from(dt.types)) {
                if (type === 'Files') return true;
            }
        }
    } catch { }
    try {
        if (dt.items) {
            for (const item of Array.from(dt.items)) {
                if (item && item.kind === 'file') return true;
            }
        }
    } catch { }
    return false;
}

function snapshotDrop(dt) {
    const snapshot = { entries: [], files: [] };
    if (!dt) return snapshot;
    try {
        const items = dt.items ? Array.from(dt.items) : [];
        for (const item of items) {
            if (!item || item.kind !== 'file') continue;
            let entry = null;
            try {
                if (typeof item.webkitGetAsEntry === 'function') entry = item.webkitGetAsEntry();
            } catch { }
            if (entry) { snapshot.entries.push(entry); continue; }
            let file = null;
            try {
                if (typeof item.getAsFile === 'function') file = item.getAsFile();
            } catch { }
            if (file) snapshot.files.push(file);
        }
    } catch { }
    if (snapshot.entries.length === 0 && snapshot.files.length === 0) {
        try {
            if (dt.files) {
                for (const file of Array.from(dt.files)) {
                    if (file) snapshot.files.push(file);
                }
            }
        } catch { }
    }
    return snapshot;
}

async function collectDropRecords(snapshot) {
    const records = [];
    for (const entry of snapshot.entries) {
        if (!entry) continue;
        if (entry.isFile) {
            const file = await readEntryFile(entry);
            if (file) records.push(encodeFileRecord(file, file.name || entry.name || 'image', 0));
        } else {
            await walkEntry(entry, '', records, 0);
        }
    }
    for (const file of snapshot.files) {
        if (!file) continue;
        const relative = (file.webkitRelativePath || file.name || 'image').replace(/\\/g, '/');
        const depth = file.webkitRelativePath ? relativeSubfolderDepth(relative) : 0;
        records.push(encodeFileRecord(file, relative, depth));
    }
    return records.length > 0 ? records.join(RECORD) : '\u0001';
}

if (typeof globalThis.addEventListener === 'function') {
    // Keep the browser from navigating away when files/folders are dragged over the canvas.
    const acceptFileDrag = (event) => {
        if (!isFileDrag(event.dataTransfer)) return;
        event.preventDefault();
        try { event.dataTransfer.dropEffect = 'copy'; } catch { }
    };
    globalThis.addEventListener('dragenter', acceptFileDrag, true);
    globalThis.addEventListener('dragover', acceptFileDrag, true);
    globalThis.addEventListener('drop', (event) => {
        try {
            const snapshot = snapshotDrop(event.dataTransfer);
            if (snapshot.entries.length === 0 && snapshot.files.length === 0) return;
            event.preventDefault();
            pendingDrop = collectDropRecords(snapshot);
        } catch { /* fall back to AwAUI's normal file drop handling */ }
    }, true);
}

export async function takeDroppedFiles() {
    const pending = pendingDrop;
    pendingDrop = null;
    if (!pending) return '';
    try { return await pending; }
    catch { return '\u0001'; }
}

// Opens the folder picker and returns metadata records (one per file, including subfolders).
// An empty string means the user cancelled or selected no files.
export async function pickFolder() {
    try {
        // A second click while a dialog is pending cancels the previous pick instead of leaving it dangling.
        if (cancelActivePicker) cancelActivePicker();
        const selected = await new Promise((resolve) => {
            const input = document.createElement('input');
            input.type = 'file';
            input.setAttribute('webkitdirectory', '');
            input.webkitdirectory = true;
            input.multiple = true;
            input.style.display = 'none';
            let done = false;
            let focusTimer = 0;
            const read = () => Array.from(input.files || []);
            const cleanup = () => {
                if (focusTimer) { clearTimeout(focusTimer); focusTimer = 0; }
                if (typeof globalThis.removeEventListener === 'function') {
                    globalThis.removeEventListener('focus', onFocus);
                }
                if (cancelActivePicker === cancel) cancelActivePicker = null;
                input.remove();
            };
            const cancel = () => finish([]);
            const finish = (list) => {
                if (done) return;
                done = true;
                cleanup();
                resolve(list || []);
            };
            input.addEventListener('change', () => finish(read()));
            input.addEventListener('cancel', () => finish([]));
            // Do NOT resolve empty when the window regains focus: Chromium/Edge may still be scanning a
            // directory (large folders, OneDrive, network paths) and `change` arrives later. Only use
            // focus as a positive check to pick up files if a browser failed to emit `change`.
            const onFocus = () => {
                if (focusTimer) clearTimeout(focusTimer);
                focusTimer = setTimeout(() => {
                    focusTimer = 0;
                    if (done) return;
                    const list = read();
                    if (list.length > 0) finish(list);
                }, 350);
            };
            cancelActivePicker = cancel;
            if (typeof globalThis.addEventListener === 'function') {
                globalThis.addEventListener('focus', onFocus);
            }
            document.body.appendChild(input);
            try { input.click(); } catch { finish([]); }
        });
        if (!selected || selected.length === 0) return '';
        const records = [];
        for (const file of selected) {
            if (!file) continue;
            const name = file.name || 'image';
            const relative = (file.webkitRelativePath || name).replace(/\\/g, '/');
            const depth = file.webkitRelativePath ? relativeSubfolderDepth(relative) : 0;
            records.push(encodeFileRecord(file, relative, depth));
        }
        return records.join(RECORD);
    } catch (error) {
        if (typeof console !== 'undefined' && console.error) console.error('Picasa.AwA folder picker failed', error);
        return '';
    }
}

// Copies the whole selected File into the WASM linear heap at [address, address + length).
export async function readFile(handle, address, length) {
    const file = files.get(handle);
    if (!file || length < 0) return false;
    try {
        const buffer = await file.arrayBuffer();
        if (buffer.byteLength > length) return false;
        const runtime = globalThis.getDotnetRuntime(0);
        const heap = runtime.localHeapViewU8();
        if (address < 0 || address + buffer.byteLength > heap.length) return false;
        heap.set(new Uint8Array(buffer), address);
        return true;
    } catch {
        return false;
    }
}
