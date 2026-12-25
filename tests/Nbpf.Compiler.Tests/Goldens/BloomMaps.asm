object Nbpf.Compiler.Fixtures.BloomMaps

BloomMaps.Ask:  ; 38 slots, stack 16 bytes (0 spilled)
    0: r1 = global[probe] ll
    2: r1 = *(u64 *)(r1 + 0x0)
    3: *(u64 *)(r10 - 0x8) = r1
    4: r1 = map[seen] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x59
    9: r1 = r0
   10: w2 = 0x1
   11: if r1 == 0x0 goto +0x1
   12: w2 = 0x0
   13: w1 = 0x1
   14: if w2 > 0x0 goto +0x1
   15: w1 = 0x0
   16: w1 = w1
   17: r1 <<= 0x20
   18: r1 s>>= 0x20
   19: r2 = global[found] ll
   21: *(u64 *)(r2 + 0x0) = r1
   22: r1 = global[addition] ll
   24: r1 = *(u64 *)(r1 + 0x0)
   25: *(u64 *)(r10 - 0x10) = r1
   26: r1 = *(u64 *)(r10 - 0x10)
   27: if r1 == 0x0 goto +0x8
   28: r1 = map[seen] ll
   30: r2 = r10
   31: r2 += -0x10
   32: r3 = 0x0
   33: call 0x57
   34: r1 = r0
   35: if r1 == 0x0 goto +0x0
   36: w0 = 0x2
   37: exit
        ; insn 0: GlobalData probe
        ; insn 4: MapFd seen
        ; insn 19: GlobalData found
        ; insn 22: GlobalData addition
        ; insn 28: MapFd seen
