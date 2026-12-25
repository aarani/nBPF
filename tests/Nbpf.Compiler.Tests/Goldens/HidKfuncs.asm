object Nbpf.Compiler.Fixtures.HidKfuncs

Events.HidDeviceEvent:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r2 = 0x0
    2: r3 = 0x8
    3: call kfunc hid_bpf_get_data
    4: r1 = r0
    5: if r1 == 0x0 goto +0x3
    6: w2 = *(u32 *)(r1 + 0x0)
    7: if w2 != 0x1 goto +0x1
    8: *(u32 *)(r1 + 0x4) = 0x0
    9: w0 = 0x0
   10: exit
        ; insn 3: Kfunc hid_bpf_get_data
