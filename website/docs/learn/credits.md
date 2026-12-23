---
title: Credits
sidebar_position: 9
---

# Credits

## eBPF Docs

The pages under [eBPF in small steps](concepts/what-is-ebpf.md) were written after studying
[eBPF Docs](https://docs.ebpf.io) ([source](https://github.com/isovalent/ebpf-docs)), the reference for eBPF on Linux written by
Isovalent and its contributors (the eBPF-Docs Authors). Their order of ideas (programs, helpers, maps, the verifier, BTF and CO-RE) is the
one used here, retold for C# and nBPF. The API reference and the [availability page](/availability) of this site also link each helper, map type
and program type to its page there.

eBPF Docs is published under the BSD 2-Clause license:

> Copyright (c) 2023 The eBPF-Docs Authors. All rights reserved.
>
> Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following
> conditions are met:
>
> 1. Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
> 2. Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer
>    in the documentation and/or other materials provided with the distribution.
>
> THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT
> NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE
> COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
> (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION)
> HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
> ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

## Other places to learn

- [ebpf.io](https://ebpf.io/what-is-ebpf/): the eBPF Foundation's introduction.
- [cilium/ebpf](https://github.com/cilium/ebpf): the Go library whose design nBPF's loader follows.
- The kernel's own [BPF documentation](https://docs.kernel.org/bpf/).
