# The guest `dotnet nbpf` boots

## The image

The guest's userland is an image nBPF builds from [`src/Nbpf.Tool/Guest/Dockerfile`](../../src/Nbpf.Tool/Guest/Dockerfile):
Microsoft's ASP.NET runtime image for .NET 10 (Ubuntu) at a pinned digest, and on it the commands a test of a network
program runs:

- iproute2 (`ip`, `tc`, `ss`, `bridge`), iputils-ping, nftables, iptables, ethtool and kmod, from Ubuntu's archive as
  snapshot.ubuntu.com had it on a pinned day; `apt` checks the archive's signature.
- libbpf's build of `bpftool` from its release, checked by SHA-256, since Ubuntu 24.04 ships it only inside a kernel's
  tools package.

The booted kernels have the networking these commands ask for (`eng/kernel/qemu-net.config`: veth and the other
interfaces, `netem` and the other queueing disciplines, nf_tables). `examples/Network` is a test that uses them.

## Where it is published

**Live kernels** builds the image for amd64 and arm64 and publishes it to `ghcr.io/aarani/nbpf-guest`, under a tag that
is a hash of the Dockerfile. The tool carries that file and asks for that tag, so it boots the image of its own sources,
and a published tag is never written again.

Runs of `main` and of release tags publish there, the repository's own pull requests to `nbpf-guest-ci`, and forks
publish nothing: their jobs build the userland where they run. It is published before the tests, which boot it.

`--guest-registry` (or `NBPF_GUEST_REGISTRY`) names another registry. `--guest-root <tar>` boots the root file system in
a tar instead, which `dotnet run eng/guest-image.cs -- root <tar>` builds from the Dockerfile.

## What the tool trusts

It checks each download against the digest the registry's manifest gives for it, not against a digest built into the
tool. So whoever can write to the package can change what runs in the guest, as with the kernels. The guest has no
network device and reads nothing of the host's disks; what comes out of it is the report and the result files, which are
written inside the results directory.

## What is redistributed, and where its source is

The published image holds Ubuntu's and Microsoft's binaries and libbpf's `bpftool`. The comment at the head of the
Dockerfile says where the source of each is: Ubuntu's source packages in the archive at the pinned day, libbpf's
bpftool repository, and the repositories of the base image and of .NET. No separate archive of sources is published.

## An initramfs the tool writes

The tool pulls the image, merges its layers and writes them as a cpio archive in C#. A second archive has the built test
output, the test runner (`Microsoft.TestPlatform.CLI` from nuget.org, pinned by SHA-512), the objects, their compiler
and a job file. The guest half of the tool runs the job, sends output, exit codes and result files back over a virtio
console port as framed records, and powers off.

Since the guest reads nothing of the host's disks, it is the same on every host and architecture, and QEMU needs no 9p,
which Windows builds lack.

## Rejected

- Installing Ubuntu's packages in the tool, over Microsoft's image, so that nBPF would redistribute nothing: Ubuntu
  compresses its packages with zstd, which .NET 10 cannot read, so it took a third-party decompression library, shipped
  inside `Nbpf.Compiler`.
- Leaving the commands to an image the user builds: everyone with an attach test would build and publish one.
- `dpkg` in the guest: the same work at every boot.
- A self-contained publish (a restore for each runtime identifier, and a test project does not run that way).
- A disk image (a file system to write, and the same files in it), or a shared directory (not on Windows).
- The .NET SDK in the guest: several times the size, and an initramfs is unpacked into memory on every boot.

## The pins

The base image, the archive's day, `bpftool` and vstest are pinned, which is what makes a run the same everywhere, and
means a user's guest gets no security fix until a pin moves and a release carries it. The **Guest pins** workflow looks
monthly, after .NET's servicing releases, tries what it finds with the tool and opens a pull request
([who moves them](../guest-image-and-test-runner-pins.md)).
