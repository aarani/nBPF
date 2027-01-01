object Nbpf.Compiler.Fixtures.BloomMaps

BloomMaps.Ask:  ; 34 slots, stack 16 bytes (0 spilled)
    0: r1 = global[probe] ll
    2: r1 = *(u64 *)(r1 + 0x0)
    3: *(u64 *)(r10 - 0x8) = r1
    4: r1 = map[seen] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x59
    9: w1 = 0x1
   10: if r0 == 0x0 goto +0x1
   11: w1 = 0x0
   12: w2 = 0x1
   13: if w1 > 0x0 goto +0x1
   14: w2 = 0x0
   15: r2 <<= 0x20
   16: r2 s>>= 0x20
   17: r1 = global[found] ll
   19: *(u64 *)(r1 + 0x0) = r2
   20: r1 = global[addition] ll
   22: r1 = *(u64 *)(r1 + 0x0)
   23: *(u64 *)(r10 - 0x10) = r1
   24: r1 = *(u64 *)(r10 - 0x10)
   25: if r1 == 0x0 goto +0x6
   26: r1 = map[seen] ll
   28: r2 = r10
   29: r2 += -0x10
   30: r3 = 0x0
   31: call 0x57
   32: w0 = 0x2
   33: exit
        ; insn 0: GlobalData probe
        ; insn 4: MapFd seen
        ; insn 17: GlobalData found
        ; insn 20: GlobalData addition
        ; insn 26: MapFd seen
