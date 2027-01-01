# The pins of `dotnet nbpf`'s guest, and who moves them

For maintainers. The guest `dotnet nbpf` boots ([DESIGN.md §7.3](../DESIGN.md#73-running-on-other-kernels-in-qemu)) is made of what is
downloaded from others, each pinned so that what runs is what was tried:

| Pin | Where | Checked by |
|---|---|---|
| The .NET runtime image, `mcr.microsoft.com/dotnet/aspnet` | `Digest` in `src/Nbpf.Tool/Registry/GuestImage.cs` | the registry's sha256 digest |
| vstest's console runner, `Microsoft.TestPlatform.CLI` | `Version` and `Sha512` in `src/Nbpf.Tool/Registry/TestRunner.cs` | SHA-512, against nuget.org's published hash when it is pinned |
| Ubuntu's packages of the network tools and what they need | `src/Nbpf.Tool/Registry/guest-packages.tsv`, as snapshot.ubuntu.com held them on its `snapshot` day | SHA-256, from the archive's index when pinned |
| libbpf's `bpftool` | the `bpftool` lines of the same file | SHA-256, against the one published beside the release when pinned |

A pin that does not move gets no security fix: a user's guest has the .NET runtime and the tools their version of the tool was built with.

The package hashes come from the archive's indices over HTTPS; the archive's own signature is not checked. Which packages are added is worked out, not
listed by hand: the ones `wanted` in [eng/bump-guest-pins.cs](../eng/bump-guest-pins.cs) names, and whatever they depend on that the pinned image does not
have. To add a command to the guest, add its package there and run the script.

## Who moves them, and when

1. The **Guest pins** workflow ([.github/workflows/guest-pins.yml](../.github/workflows/guest-pins.yml)) runs on the 16th of each month, after .NET's
   servicing releases. [eng/bump-guest-pins.cs](../eng/bump-guest-pins.cs) looks at what the tag of the same .NET major names now, at vstest's and bpftool's
   newest releases, and at the newest Ubuntu packages. When any of them moved, the workflow runs the tool with them on one kernel and opens a pull request from `bump/guest-pins`.
2. **The maintainer** reads and merges it. Opened with the workflow's own token it starts no checks: close and reopen it to run all of them, the whole
   suite on every kernel, before merging.
3. **A release carries it to users.** Merging alone changes nothing for anyone who installed the tool: tag a release when the move is a security fix.

For a security fix that cannot wait for the 16th, run the workflow by hand (Actions → Guest pins → Run workflow), then merge and release as above.

A new major version of .NET is not a move of a pin: `DotNetMajor` in `GuestImage.cs` is changed by hand, with the digest.

## Pins only CI has

The Live kernels workflow pins the installers it puts on two runners, by hash: MacPorts on the Intel Mac and QEMU's arm64 build on Windows. Nothing of
them reaches a user. They are moved by hand, when a download fails or a runner moves to a newer system.
