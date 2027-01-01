#!/usr/bin/env bash
# Writes the Markdown of the website (website/docs/guide and website/docs/api/<library>): none of it is checked in.
#
#   eng/gen-site-docs.sh
#
# The API reference is made from the XML documentation of the libraries a program uses (Nbpf.Core, Nbpf.Extensions.Hosting, Nbpf.Kernel, Nbpf.Btf, Nbpf.Elf, Nbpf.Testing, and the generated kernel types, Nbpf.Kernel.Types)
# by DefaultDocumentation, a .NET tool (.config/dotnet-tools.json), one page for each namespace and each type. A library's links to the types of another are links between their pages
# (a links file for each library, read by the libraries that use it). The guide is the repository's own Markdown files.
# eng/gen-site-docs.cs then adds what Docusaurus needs to both, and condenses the kernel's thousands of structures into one page; then `npm run build` in website/ makes the site.
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet tool restore >/dev/null
rm -rf website/docs/guide website/docs/api/Nbpf.*
links="$(mktemp -d)"
trap 'rm -rf "$links"' EXIT

# In the order of their dependencies: a library's links file is made before the libraries that refer to it.
extern=()
for library in Nbpf.Btf Nbpf.Elf Nbpf.Kernel Nbpf.Core Nbpf.Extensions.Hosting Nbpf.Kernel.Types Nbpf.Testing; do
    dotnet build "src/$library" -c Release -nologo -v:q
    dll="$(ls src/$library/bin/Release/*/$library.dll | head -n 1)"
    dotnet defaultdocumentation \
        --AssemblyFilePath "$dll" \
        --OutputDirectoryPath "website/docs/api/$library" \
        --GeneratedPages Namespaces,Types \
        --FileNameFactory Name \
        --LinksOutputFilePath "$links/$library.links" \
        --LinksBaseUrl "../$library/" \
        ${extern[@]+--ExternLinksFilePaths "${extern[@]}"} \
        --LogLevel Error
    extern+=("$links/$library.links")
done

dotnet run eng/gen-site-docs.cs
