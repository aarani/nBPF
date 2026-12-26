object Nbpf.Compiler.Fixtures.NetfilterPrograms

NetfilterPrograms.Filter:  ; 41 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r7 = *(u64 *)(r1 + 0x8)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: r1 = r0
    9: if r1 == 0x0 goto +0x7
   10: r2 = *(u64 *)(r1 + 0x0)
   11: r3 = r7
   12: r3 += 0x70
   13: w3 = *(u32 *)(r3 + 0x0)
   14: w3 = w3
   15: r2 += r3
   16: *(u64 *)(r1 + 0x0) = r2
   17: r1 = r7
   18: r1 += 0x70
   19: w1 = *(u32 *)(r1 + 0x0)
   20: if w1 != 0xfbc goto +0xc
   21: *(u32 *)(r10 - 0x8) = 0x1
   22: r1 = map[seen] ll
   24: r2 = r10
   25: r2 += -0x8
   26: call 0x1
   27: r1 = r0
   28: if r1 == 0x0 goto +0x4
   29: r2 = *(u64 *)(r1 + 0x0)
   30: r3 = 0x1
   31: r2 += r3
   32: *(u64 *)(r1 + 0x0) = r2
   33: r1 = r6
   34: r1 += 0x0
   35: w1 = *(u8 *)(r1 + 0x0)
   36: if w1 == 0x3 goto +0x2
   37: w0 = 0x1
   38: exit
   39: w0 = 0x0
   40: exit
        ; insn 3: MapFd seen
        ; insn 12: CoreFieldOffset sk_buff.len
        ; insn 18: CoreFieldOffset sk_buff.len
        ; insn 22: MapFd seen
        ; insn 34: CoreFieldOffset nf_hook_state.hook
