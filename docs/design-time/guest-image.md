# The guest `dotnet nbpf` boots

## An initramfs the tool writes

The guest's userland is Microsoft's ASP.NET runtime image for .NET 10 (`mcr.microsoft.com/dotnet/aspnet`, Ubuntu),
pulled from the registry by a digest pinned in the tool, its layers merged and written as a cpio archive in C#. A second
archive has the built test output, the test runner (`Microsoft.TestPlatform.CLI` from nuget.org, pinned by SHA-512), the
objects, their compiler and a job file. The guest half of the tool runs the job, sends output, exit codes and result
files back over a virtio console port as framed records, and powers off.

The guest reads nothing of the host's disks, so it is the same on every host and architecture, and QEMU needs no 9p,
which Windows builds lack. nBPF redistributes no distribution's binaries.

Rejected: a self-contained publish (a restore for each runtime identifier, and a test project does not run that way); a
disk image (a file system to write, and the same files in it); a shared directory (not on Windows); the .NET SDK in the
guest (several times the size, and an initramfs is unpacked into memory on every boot).

## The network tools

Microsoft's image has none of the commands a test of a network program runs, so the tool adds them:

- Ubuntu's own packages of iproute2 (`ip`, `tc`, `ss`, `bridge`), iputils-ping, nftables, iptables, ethtool and kmod,
  with what they need, from snapshot.ubuntu.com, which keeps every file it has served.
- libbpf's build of `bpftool` from its release, since Ubuntu 24.04 ships it only inside a kernel's tools package.

Each is pinned by SHA-256 in `src/Nbpf.Tool/Registry/guest-packages.tsv`, unpacked where `dpkg` would put it (the
image's `/bin` is a link to `usr/bin`, which stays one) and written into the cached image. Ubuntu compresses its
packages with zstd, which .NET 10 cannot read, so the tool depends on ZstdSharp (MIT).

The booted kernels have the networking the commands ask for (`eng/kernel/qemu-net.config`: veth and the other
interfaces, `netem` and the other queueing disciplines, nf_tables). `examples/Network` is a test that uses them.

Rejected: an option that names the user's own image (everyone with an attach test would build and publish one); `dpkg`
in the guest (the same work at every boot).

## The pins

The image, vstest and the network tools are pinned, which is what makes a run checked and the same everywhere, and
means a user's guest gets no security fix until a pin moves and a release carries it. The **Guest pins** workflow looks
monthly, after .NET's servicing releases, tries what it finds with the tool and opens a pull request
([who moves them](../guest-image-and-test-runner-pins.md)).
