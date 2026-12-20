# SPDX-License-Identifier: GPL-2.0-only
# Cuts the .BTF section out of a Linux boot image (a bzImage / vmlinuz): what scripts/extract-vmlinux does (find a compressed stream that inflates to an ELF),
# then reads that ELF's .BTF section by hand, because the tools in a container only read their own architecture and the image may be another.
#
#   python3 -I eng/extract-vmlinux-btf.py <vmlinuz> <output.btf>
#
# Needs zstd, xz and gzip on the PATH for whichever the image uses.
import struct
import subprocess
import sys


def vmlinux(image, path):
    codecs = [(b"\x28\xb5\x2f\xfd", ["zstd", "-dcq"]),
              (b"\xfd7zXZ\x00", ["xz", "-dcq"]),
              (b"\x1f\x8b\x08", ["gzip", "-dcq"])]
    for magic, cmd in codecs:
        pos = image.find(magic)
        while pos != -1:
            out = subprocess.run(cmd, input=image[pos:], capture_output=True).stdout
            if out[:4] == b"\x7fELF":
                return out
            pos = image.find(magic, pos + 1)
    sys.exit("no compressed vmlinux found in " + path)


def section(elf, wanted):
    assert elf[4] == 2 and elf[5] == 1, "expected a little-endian ELF64"
    shoff, = struct.unpack_from("<Q", elf, 0x28)
    shentsize, shnum, shstrndx = struct.unpack_from("<HHH", elf, 0x3A)

    def header(i):  # -> (name offset, file offset, size)
        name, _, _, _, off, size = struct.unpack_from("<IIQQQQ", elf, shoff + i * shentsize)
        return name, off, size

    _, stroff, _ = header(shstrndx)
    for i in range(shnum):
        name, off, size = header(i)
        if elf[stroff + name:].split(b"\0", 1)[0] == wanted:
            return elf[off:off + size]
    sys.exit("vmlinux has no %s section" % wanted.decode())


if len(sys.argv) != 3:
    sys.exit("usage: extract-vmlinux-btf.py <vmlinuz> <output.btf>")
open(sys.argv[2], "wb").write(section(vmlinux(open(sys.argv[1], "rb").read(), sys.argv[1]), b".BTF"))
