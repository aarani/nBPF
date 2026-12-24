// The VS Code side of the playground: it serves the sample workspaces and hands the editor's questions to the .NET language service in a worker.
// All the logic is C# (playground/Session); this is the part VS Code requires to be JavaScript.
const vscode = require('vscode');

/** One call to the worker at a time; a queued call the editor no longer wants is dropped, so typing never waits behind stale requests. */
class Service {
    constructor(workerUrl) {
        this.worker = new Worker(workerUrl);
        this.queue = [];
        this.busy = false;
        this.next = 0;
        this.worker.onmessage = event => {
            const current = this.current;
            if (!current || event.data?.id !== current.id) return;
            this.current = undefined;
            this.busy = false;
            event.data.error ? current.reject(new Error(event.data.error)) : current.resolve(event.data.result);
            this.pump();
        };
        // Nothing answers after this: what waits fails, and so does whatever is asked later, instead of waiting for good.
        this.worker.onerror = event => {
            this.stopped = new Error(event.message || 'the language service stopped');
            for (const call of [this.current, ...this.queue]) call?.reject(this.stopped);
            this.current = undefined;
            this.queue = [];
        };
    }

    call(method, args, token) {
        if (this.stopped) return Promise.reject(this.stopped);
        return new Promise((resolve, reject) => {
            this.queue.push({ id: ++this.next, method, args, token, resolve, reject });
            this.pump();
        });
    }

    pump() {
        while (!this.busy && this.queue.length) {
            const call = this.queue.shift();
            if (call.token?.isCancellationRequested) { call.resolve(undefined); continue; }
            this.busy = true;
            this.current = call;
            this.worker.postMessage({ id: call.id, method: call.method, args: call.args });
        }
    }

    async json(method, args, token) {
        const text = await this.call(method, args, token);
        return text === undefined ? undefined : JSON.parse(text);
    }
}

/** The files of a sample, under nbpf:/<name>/: read from the extension's projects folder, and kept in memory once edited. */
class Samples {
    constructor(root) {
        this.root = root;
        this.edited = new Map();
        this.changed = new vscode.EventEmitter();
        this.onDidChangeFile = this.changed.event;
    }

    async index() {
        this.list ??= JSON.parse(new TextDecoder().decode(await vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.root, 'index.json'))));
        return this.list;
    }

    watch() { return new vscode.Disposable(() => { }); }

    async entries(uri) {
        const [name, ...rest] = uri.path.split('/').filter(Boolean);
        const files = (await this.index())[name];
        if (!files) throw vscode.FileSystemError.FileNotFound(uri);
        return { name, path: rest.join('/'), files };
    }

    async stat(uri) {
        const { path, files } = await this.entries(uri);
        if (files.includes(path)) return { type: vscode.FileType.File, ctime: 0, mtime: this.edited.get(uri.path)?.mtime ?? 0, size: (await this.readFile(uri)).length };
        if (path === '' || files.some(f => f.startsWith(path + '/'))) return { type: vscode.FileType.Directory, ctime: 0, mtime: 0, size: 0 };
        throw vscode.FileSystemError.FileNotFound(uri);
    }

    async readDirectory(uri) {
        const { path, files } = await this.entries(uri);
        const prefix = path === '' ? '' : path + '/';
        const found = new Map();
        for (const file of files.filter(f => f.startsWith(prefix))) {
            const [head, ...tail] = file.slice(prefix.length).split('/');
            found.set(head, tail.length ? vscode.FileType.Directory : vscode.FileType.File);
        }
        return [...found];
    }

    async readFile(uri) {
        const edited = this.edited.get(uri.path);
        if (edited) return edited.content;
        const { name, path, files } = await this.entries(uri);
        if (!files.includes(path)) throw vscode.FileSystemError.FileNotFound(uri);
        return vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.root, name, path));
    }

    async writeFile(uri, content) {
        const { path, files } = await this.entries(uri);
        if (!files.includes(path)) throw vscode.FileSystemError.NoPermissions('The samples are a fixed set of files.');
        this.edited.set(uri.path, { content, mtime: Date.now() });
        this.changed.fire([{ type: vscode.FileChangeType.Changed, uri }]);
    }

    createDirectory() { throw vscode.FileSystemError.NoPermissions('The samples are a fixed set of files.'); }
    delete() { throw vscode.FileSystemError.NoPermissions('The samples are a fixed set of files.'); }
    rename() { throw vscode.FileSystemError.NoPermissions('The samples are a fixed set of files.'); }
}

const kinds = {
    Method: 'Method', ExtensionMethod: 'Method', Property: 'Property', Field: 'Field', Local: 'Variable', Parameter: 'Variable', Keyword: 'Keyword', Class: 'Class',
    Structure: 'Struct', Enum: 'Enum', EnumMember: 'EnumMember', Interface: 'Interface', Delegate: 'Class', Namespace: 'Module', Constant: 'Constant', Event: 'Event',
    Snippet: 'Snippet', TypeParameter: 'TypeParameter',
};

// What this page is made of, said before anything else: a visitor should know that the editor is VS Code and that the C# in it is the real compiler's.
const about = () => vscode.window.showInformationMessage('This is Visual Studio Code with an extension made for nBPF', {
    modal: true,
    detail: 'You are looking at VS Code for the Web, built from Microsoft\'s source, with one extension added by the nBPF project. '
        + 'The extension runs the usual C# compiler (Roslyn) and the nBPF compiler in your browser, as WebAssembly. '
        + 'Completion, hover and errors come from them, as they would on your machine, and nothing you type leaves this page.\n\n'
        + 'The programs are compiled as you type, and the button at the top right of an editor shows their BPF instructions. '
        + 'Nothing is run: loading a BPF program needs a Linux kernel.',
});

exports.activate = async context => {
    const samples = new Samples(vscode.Uri.joinPath(context.extensionUri, 'projects'));
    context.subscriptions.push(vscode.workspace.registerFileSystemProvider('nbpf', samples, { isCaseSensitive: true }),
        vscode.commands.registerCommand('nbpf.about', about));

    // Once for a browser: every sample is a page load, and the status bar brings the explanation back. The service loads behind it meanwhile.
    if (!context.globalState.get('nbpf.aboutShown')) {
        context.globalState.update('nbpf.aboutShown', true);
        about();
    }

    const folder = vscode.workspace.workspaceFolders?.[0];
    if (!folder) return;

    const log = vscode.window.createOutputChannel('nBPF');
    const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left, 100);
    const diagnostics = vscode.languages.createDiagnosticCollection('nbpf');
    context.subscriptions.push(log, status, diagnostics);
    status.text = '$(loading~spin) nBPF: loading C#';
    status.tooltip = 'About this playground';
    status.command = 'nbpf.about';
    status.show();

    // The workspace's own path of a file ("Kernel/Counter.cs"), or undefined for a file that is not part of the build.
    const relative = uri => {
        const prefix = folder.uri.path.replace(/\/?$/, '/');
        const path = uri.scheme === folder.uri.scheme && uri.path.startsWith(prefix) ? uri.path.slice(prefix.length) : undefined;
        return path && /^(Kernel|Host)\/[^/]+\.cs$/.test(path) ? path : undefined;
    };
    const uriOf = path => vscode.Uri.joinPath(folder.uri, path);

    const base = vscode.Uri.joinPath(context.extensionUri, 'dotnet').toString(true) + '/';
    const service = new Service(vscode.Uri.joinPath(context.extensionUri, 'worker.js').toString(true));
    const instructions = { text: '', changed: new vscode.EventEmitter() };
    const instructionsUri = vscode.Uri.parse('nbpf-asm:/instructions.bpfasm');

    let started;
    const start = async () => {
        const files = {};
        for (const directory of ['Kernel', 'Host']) {
            let entries = [];
            try { entries = await vscode.workspace.fs.readDirectory(uriOf(directory)); } catch { /* a sample with no application */ }
            for (const [name] of entries.filter(([name, type]) => type === vscode.FileType.File && name.endsWith('.cs'))) {
                const path = `${directory}/${name}`;
                const open = vscode.workspace.textDocuments.find(d => relative(d.uri) === path);
                files[path] = open ? open.getText() : new TextDecoder().decode(await vscode.workspace.fs.readFile(uriOf(path)));
            }
        }
        await service.call('Init', [base, JSON.stringify(files)]);
    };

    const ready = () => (started ??= start());

    const check = async () => {
        await ready();
        const result = await service.json('Check', []);
        const byFile = new Map();
        for (const p of result.problems) {
            const r = p.range;
            const diagnostic = new vscode.Diagnostic(new vscode.Range(r.line, r.character, r.endLine, r.endCharacter), p.message,
                p.severity === 'error' ? vscode.DiagnosticSeverity.Error : vscode.DiagnosticSeverity.Warning);
            diagnostic.code = p.code;
            diagnostic.source = p.code.startsWith('NBPF') ? 'nbpf' : 'csharp';
            byFile.set(p.path, [...(byFile.get(p.path) ?? []), diagnostic]);
        }
        diagnostics.clear();
        for (const [path, list] of byFile) diagnostics.set(uriOf(path), list);
        instructions.text = Object.entries(result.objects).map(([name, text]) => `; object ${name}\n\n${text}`).join('\n');
        instructions.changed.fire(instructionsUri);
        // A check that worked takes back what an earlier failure said; while the page loads, the text is the loading one.
        if (loaded) status.text = '$(check) nBPF ready';
    };

    let timer, loaded = false;
    const failed = error => { log.appendLine(error.stack ?? error.message); status.text = '$(error) nBPF: see the nBPF output'; status.show(); };

    // One check runs and at most one waits: pauses in typing during a build ask for one more build, of the latest text, not for one each.
    let checking, again = false;
    const checkLatest = () => (checking ??= (async () => {
        try { do { again = false; await check(); } while (again); } finally { checking = undefined; }
    })());
    const checkSoon = () => { clearTimeout(timer); timer = setTimeout(() => { if (checking) again = true; else checkLatest().catch(failed); }, 400); };

    // The worker learns of an edit before anything asked about it: calls are answered in order.
    context.subscriptions.push(vscode.workspace.onDidChangeTextDocument(event => {
        const path = relative(event.document.uri);
        if (!path || !event.contentChanges.length) return;
        ready().then(() => service.call('Update', [path, event.document.getText()])).catch(failed);
        checkSoon();
    }));

    const ask = (method, document, position, token) => ready().then(() => service.json(method, [relative(document.uri), position.line, position.character], token));
    const selector = { language: 'csharp', scheme: folder.uri.scheme };

    context.subscriptions.push(
        vscode.languages.registerCompletionItemProvider(selector, {
            async provideCompletionItems(document, position, token) {
                if (!relative(document.uri)) return;
                const result = await ask('Complete', document, position, token);
                if (!result) return;
                const items = result.items.map((s, index) => {
                    const item = new vscode.CompletionItem(s.label, vscode.CompletionItemKind[kinds[s.kind] ?? 'Text']);
                    item.sortText = s.sortText;
                    item.list = result.list;
                    item.index = index;
                    return item;
                });
                return new vscode.CompletionList(items, result.incomplete);
            },
            async resolveCompletionItem(item, token) {
                item.documentation = await service.call('Describe', [item.list, item.index], token);
                return item;
            },
        }, '.'),
        vscode.languages.registerHoverProvider(selector, {
            async provideHover(document, position, token) {
                if (!relative(document.uri)) return;
                const hover = await ask('Hover', document, position, token);
                if (!hover) return;
                const text = new vscode.MarkdownString().appendCodeblock(hover.signature, 'csharp');
                text.appendText(hover.documentation);
                return new vscode.Hover(text);
            },
        }),
        vscode.languages.registerSignatureHelpProvider(selector, {
            async provideSignatureHelp(document, position, token) {
                if (!relative(document.uri)) return;
                const help = await ask('SignatureHelp', document, position, token);
                if (!help) return;
                const result = new vscode.SignatureHelp();
                result.signatures = help.signatures.map(s => {
                    const signature = new vscode.SignatureInformation(s.label, s.documentation);
                    signature.parameters = s.parameters.map(p => new vscode.ParameterInformation(p));
                    return signature;
                });
                result.activeSignature = help.activeSignature;
                result.activeParameter = help.activeParameter;
                return result;
            },
        }, '(', ','),
        vscode.workspace.registerTextDocumentContentProvider('nbpf-asm', { onDidChange: instructions.changed.event, provideTextDocumentContent: () => instructions.text }),
        vscode.commands.registerCommand('nbpf.showInstructions', async () =>
            vscode.window.showTextDocument(await vscode.workspace.openTextDocument(instructionsUri), { viewColumn: vscode.ViewColumn.Beside, preview: false })),
    );

    // Everything slow happens now, not on the visitor's first keystroke: the runtime, the build, and the first completion and hover.
    try {
        await checkLatest();
        const path = 'Kernel';
        const [first] = (await vscode.workspace.fs.readDirectory(uriOf(path))).filter(([name]) => name.endsWith('.cs'));
        if (first) await service.call('Warm', [`${path}/${first[0]}`]);
        status.text = '$(check) nBPF ready';
    } catch (error) {
        failed(error);
    }
    loaded = true;
};
