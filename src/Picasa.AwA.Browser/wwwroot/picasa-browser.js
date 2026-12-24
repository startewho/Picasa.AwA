// Folder selection for the WASM build via <input type="file" webkitdirectory>.
// Selected File objects stay in the browser; C# reads their bytes into WASM memory only when decoding.

const FIELD = '\u001f';
const RECORD = '\n';
const files = new Map();
let counter = 0;
let cancelActivePicker = null;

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
            const id = ++counter;
            files.set(id, file);
            const name = file.name || 'image';
            const relative = file.webkitRelativePath || name;
            const size = typeof file.size === 'number' && file.size > 0 ? file.size : 0;
            const modified = typeof file.lastModified === 'number' ? file.lastModified : 0;
            records.push([
                id,
                encodeURIComponent(name),
                encodeURIComponent(relative),
                size,
                Math.round(modified),
                encodeURIComponent(file.type || ''),
            ].join(FIELD));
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
