object Nbpf.Compiler.Fixtures.XdpOutputTracing

XdpOutputTracing.OnRedirect:  ; 15 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 = *(u64 *)(r1 + 0x10)
    2: *(u32 *)(r10 - 0x8) = 0x786470
    3: *(u32 *)(r10 - 0x4) = 0x1
    4: r2 = 0xffffffff ll
    6: r3 = r2
    7: r2 = map[frames] ll
    9: r4 = r10
   10: r4 += -0x8
   11: r5 = 0x8
   12: call 0x79
   13: w0 = 0x0
   14: exit
        ; insn 7: MapFd frames
