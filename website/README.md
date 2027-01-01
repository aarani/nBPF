# The website

`website/` is a [Docusaurus](https://docusaurus.io) site (Node 20 or newer). Its API reference comes from the XML documentation of `Nbpf.Core`, `Nbpf.Extensions.Hosting`, `Nbpf.Kernel`, `Nbpf.Btf`, `Nbpf.Elf` and
`Nbpf.Kernel.Types`, and its "Project" section from `README.md`, `examples/README.md` and every file under `docs/`; the
[availability page](src/pages/availability.js) shows what the repository records for each kernel (`eng/helper-probes`, the helper table, the kernel versions CI runs). None
of the generated pages is checked in, so generate them before the site is built or started.

The pages a newcomer reads are written by hand and checked in, in `website/docs/learn/`: `concepts/` (what eBPF is, in
seven short pages, after the order of ideas of [docs.ebpf.io](https://docs.ebpf.io), which `credits.md` acknowledges),
`tutorial/` (a setup page and eight chapters, each adding one thing to a program and the application that loads it) and
`how-to/`.

They are about nBPF and C#: nothing in them is built with clang.

The code of the tutorial is `examples/Tutorial`, and a page shows it in a code block that follows a line `<!-- sample:
examples/Tutorial/... -->`; `eng/gen-site-docs.cs` stops if such a block is not, line for line, the file or a part of
it, and the `packages` job of CI builds the tutorial from the packed packages and runs every chapter on the runner's
kernel (`eng/tutorial-smoke.sh --run`). So change a sample in `examples/Tutorial` and in its page together.

To build the site:

```bash
eng/gen-site-docs.sh
cd website && npm ci && npm run build     # or `npm start` for a live preview
```

The kernel structures of `Nbpf.Kernel.Types` are condensed into one table (there are about 12,000 of them), as are the
value types of `Nbpf.Kernel.Structs`, and every page of that section carries a GPL-2.0-only notice, because they are
derived from the Linux kernel's BTF (`src/Nbpf.Kernel.Types/NOTICE.md`).

The **Website** workflow (`.github/workflows/pages.yml`) builds the site on a pull request, so a broken link fails it,
and publishes it to GitHub Pages on a push to `main`; `website/static/CNAME` names the domain, `nbpf.io`.

On `main` it also builds the playground (`playground/README.md`, with the extension compiled ahead of time) into the
site, where the [playground page](src/pages/playground.js) frames it and the tutorial's chapters link to their samples;
a pull request's site has the page without the playground behind it. The repository's Pages settings need the source set
to GitHub Actions and the custom domain, and the DNS needs to point at GitHub.
