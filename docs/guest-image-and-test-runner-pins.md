# The pins of `dotnet nbpf`'s guest, and who moves them

For maintainers. The guest `dotnet nbpf` boots ([the guest](design-time/guest-image.md)) is made of what others publish,
each pinned so that what runs is what was tried:

| Pin | Where | Checked by |
|---|---|---|
| The .NET runtime image, `mcr.microsoft.com/dotnet/aspnet` | the `FROM` line of `src/Nbpf.Tool/Guest/Dockerfile` | the registry's sha256 digest |
| Ubuntu's archive, from which `apt` installs the network commands | `ARG SNAPSHOT` there, a day of snapshot.ubuntu.com | the archive's signature |
| libbpf's `bpftool` | `ARG BPFTOOL_VERSION` and a SHA-256 for each architecture there | SHA-256, against the one published beside the release when pinned |
| vstest's console runner, `Microsoft.TestPlatform.CLI` | `Version` and `Sha512` in `src/Nbpf.Tool/Registry/TestRunner.cs` | SHA-512, against nuget.org's published hash when it is pinned |

A pin that does not move gets no security fix: a user's guest has the .NET runtime and the commands their version of the
tool was built with.

The image is published under a hash of the Dockerfile, so any change to that file is a new image, which **Live kernels**
builds and publishes from the pull request that makes it. To add a command to the guest, add its package to the
Dockerfile's `apt-get install`.

## Who moves them, and when

1. The **Guest pins** workflow ([.github/workflows/guest-pins.yml](../.github/workflows/guest-pins.yml)) runs on the 16th
   of each month, after .NET's servicing releases. [eng/bump-guest-pins.cs](../eng/bump-guest-pins.cs) looks at what the
   tag of the same .NET major names now and at vstest's and bpftool's newest releases, and builds the image with today's
   archive: the day moves only when that gives other packages. When anything moved, the workflow runs the tool with it on
   one kernel and opens a pull request from `bump/guest-pins`.
2. **The maintainer** reads and merges it. Opened with the workflow's own token it starts no checks: close and reopen it
   to publish the image and run all of them, the whole suite on every kernel, before merging.
3. **A release carries it to users.** Merging alone changes nothing for anyone who installed the tool: tag a release when
   the move is a security fix.

For a security fix that cannot wait for the 16th, run the workflow by hand (Actions → Guest pins → Run workflow), then
merge and release as above.

A new major version of .NET is not a move of a pin: `DotNetMajor` in `GuestImage.cs` is changed by hand, with the `FROM`
line.

## Pins only CI has

The Live kernels workflow pins the installers it puts on two runners, by hash: MacPorts on the Intel Mac and QEMU's
arm64 build on Windows. Nothing of them reaches a user. They are moved by hand, when a download fails or a runner moves
to a newer system.
