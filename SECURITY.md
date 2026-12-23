# Security policy

nBPF loads programs into the Linux kernel and reads files it is given (ELF objects, BTF). It is a preview: evaluate it
before relying on it, as [README.md](README.md) says.

## Reporting a vulnerability

Report it privately on GitHub: [Report a vulnerability](https://github.com/aarani/nBPF/security/advisories/new), which is
also under the repository's **Security** tab. Please do not open a public issue for it.

What helps: the nBPF version, the kernel (`uname -r`), what happens, and the smallest object file or program that shows
it.

Reports are handled as time allows. The project has one maintainer and promises no response time.

## Supported versions

Only the newest release on nuget.org gets fixes, and a fix is a new release. Older releases are not patched.

## What to report where

A crash, a hang or a memory-safety defect in nBPF on an object file it is handed, or a way to make nBPF do in the
kernel something the caller did not ask for, belongs here. A program that passes the kernel's verifier and should not
have is the kernel's defect: report it to the [kernel's security team](https://docs.kernel.org/process/security-bugs.html).
