// Starts .NET and answers the extension's calls, one at a time. A classic worker: VS Code loads nested workers with importScripts, which a module worker refuses.
let ready;

async function boot(base) {
    const { dotnet } = await import(base + '_framework/dotnet.js');
    const runtime = await dotnet.create();
    return (await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)).Exports;
}

self.addEventListener('message', async event => {
    const { id, method, args } = event.data ?? {};
    if (!method) return; // VS Code's own messages to nested workers
    try {
        ready ??= boot(args[0]); // the first call is Init, whose first argument is where .NET is
        const exports = await ready;
        postMessage({ id, result: await exports[method](...args) });
    } catch (error) {
        postMessage({ id, error: String(error?.stack ?? error) });
    }
});
