// Opens VS Code for the Web on one sample (?sample=Counter), with the nBPF extension. Everything served is static: there is no server behind it.
import { create, URI } from './vscode/out/vs/workbench/workbench.web.main.internal.js';

const asked = new URL(window.location.href).searchParams.get('sample') ?? '';
const sample = /^[A-Za-z]+$/.test(asked) ? asked : 'Counter';

create(document.body, {
    workspaceProvider: { workspace: { folderUri: URI.from({ scheme: 'nbpf', path: `/${sample}` }) }, trusted: true, open: async () => false },
    additionalBuiltinExtensions: [URI.parse(new URL('extension', window.location.href).toString())],
    productConfiguration: {
        nameShort: 'nBPF playground',
        nameLong: 'nBPF playground',
        enableTelemetry: false,
        // The frame extensions run in comes from this site, not from Microsoft's CDN. The only extension here is ours, so it needs no origin of its own.
        webEndpointUrlTemplate: new URL('vscode', window.location.href).toString(),
    },
    configurationDefaults: {
        'workbench.startupEditor': 'none',
        'workbench.secondarySideBar.defaultVisibility': 'hidden',
        'chat.disableAIFeatures': true,
    },
    // Every sample is named after the file of its kernel project that it is about.
    defaultLayout: { force: true, editors: [{ uri: URI.from({ scheme: 'nbpf', path: `/${sample}/Kernel/${sample}.cs` }) }] },
});
