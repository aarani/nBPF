object Nbpf.Compiler.Fixtures.NetfilterPrograms

NetfilterPrograms.Filter:  ; 35 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r7 = *(u64 *)(r1 + 0x8)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x6
    9: r1 = *(u64 *)(r0 + 0x0)
   10: r2 = r7
   11: r2 += 0x70
   12: w2 = *(u32 *)(r2 + 0x0)
   13: r1 += r2
   14: *(u64 *)(r0 + 0x0) = r1
   15: r7 += 0x70
   16: w1 = *(u32 *)(r7 + 0x0)
   17: if w1 != 0xfbc goto +0xa
   18: *(u32 *)(r10 - 0x8) = 0x1
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x8
   23: call 0x1
   24: if r0 == 0x0 goto +0x3
   25: r1 = *(u64 *)(r0 + 0x0)
   26: r1 += 0x1
   27: *(u64 *)(r0 + 0x0) = r1
   28: r6 += 0x0
   29: w1 = *(u8 *)(r6 + 0x0)
   30: if w1 == 0x3 goto +0x2
   31: w0 = 0x1
   32: exit
   33: w0 = 0x0
   34: exit
        ; insn 3: MapFd seen
        ; insn 11: CoreFieldOffset sk_buff.len
        ; insn 15: CoreFieldOffset sk_buff.len
        ; insn 19: MapFd seen
        ; insn 28: CoreFieldOffset nf_hook_state.hook
