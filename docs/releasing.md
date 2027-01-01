# Versions and releases

The git tags are the only place a version is written.

A tag `v<major>.<minor>.<patch>[-<prerelease>]` is that version (`v0.1.0-preview.2` is 0.1.0-preview.2, `v0.1.0` is
stable; a suffix makes it a prerelease on nuget.org), and `eng/version.sh` works it out with MinVer
(`eng/version/Nbpf.Version.csproj`, the only project that uses it): a commit after a tag is `<tag>.<commits since>`
(0.1.0-preview.2.5), before any tag 0.1.0-preview.0.<commits>, and after a stable tag the next patch as
`0.1.1-preview.0.<commits>`.

`eng/pack.sh` passes that version to every pack and writes it to `artifacts/version.txt`; an ordinary build is
0.0.0-dev. To release: tag a commit of `main` and push the tag (`git tag v0.1.0-preview.2 && git push origin
v0.1.0-preview.2`).

**Publishing to nuget.org:** the tag runs `ci.yml`, whose `packages` job first runs `eng/check-release-tag.sh` (the tag
is a version, its commit is on `main`, and the version worked out from the checkout is exactly the tag's, so nothing
follows it), and its `publish` job, after build, packages, linux-tests, interop and the whole kernel matrix
(`live-kernels.yml`, which `ci.yml` calls for a tag) pass, pushes every `.nupkg` and `.snupkg` with `dotnet nuget push
--skip-duplicate`.

There is no API key: the job runs in the `package` environment with `id-token: write`, and `NuGet/login` trades its OIDC
token for a short-lived key under a trusted publishing policy on nuget.org (owner is the nuget.org user in the
repository variable `NUGET_USER`, patterns `nBPF*` and `Nbpf.*`, repository `aarani/nBPF`, workflow `ci.yml`,
environment `package`).

Each package carries `PACKAGE.md` as its readme, its XML documentation (for what an editor shows; not the compiler's), a
symbols package (none for the metas and the compiler, which have no assembly), and a deterministic build; `eng/pack.sh`
turns on `ContinuousIntegrationBuild` in CI only (it rewrites the PDBs' source paths to `/_/`, which the tests, reading
sources by those paths, cannot have).
