// A user-space shared library with USDT probes and a few functions to put uprobes on, for the uprobe_multi and USDT tests, which load it
// with NativeLibrary and call it. The probes are written as sys/sdt.h writes them (a nop, a note in .note.stapsdt, the .stapsdt.base anchor
// and, for one, a semaphore in .probes), without needing that header. The argument strings are given by hand, so that each form an assembler
// writes is in here: registers, constants, memory at a register and offset, and at a base and a scaled index.
//
// x86_64 only. Regenerate with eng/gen-fixtures.sh — do not edit usdt-target.so by hand.

#define USDT(provider, name, semaphore, arguments, ...)                                                                                   \
    __asm__ __volatile__("990: nop\n"                                                                                                     \
                         ".pushsection .note.stapsdt,\"\",\"note\"\n"                                                                     \
                         ".balign 4\n"                                                                                                    \
                         ".4byte 992f-991f, 994f-993f, 3\n"                                                                               \
                         "991: .asciz \"stapsdt\"\n"                                                                                      \
                         "992: .balign 4\n"                                                                                               \
                         "993: .8byte 990b\n"                                                                                             \
                         ".8byte _.stapsdt.base\n"                                                                                        \
                         ".8byte " semaphore "\n"                                                                                         \
                         ".asciz \"" provider "\"\n"                                                                                      \
                         ".asciz \"" name "\"\n"                                                                                          \
                         ".asciz \"" arguments "\"\n"                                                                                     \
                         "994: .balign 4\n"                                                                                               \
                         ".popsection\n"                                                                                                  \
                         ".ifndef _.stapsdt.base\n"                                                                                       \
                         ".pushsection .stapsdt.base,\"aG\",\"progbits\",.stapsdt.base,comdat\n"                                          \
                         ".weak _.stapsdt.base\n"                                                                                         \
                         ".hidden _.stapsdt.base\n"                                                                                       \
                         "_.stapsdt.base: .space 1\n"                                                                                     \
                         ".size _.stapsdt.base, 1\n"                                                                                      \
                         ".popsection\n"                                                                                                  \
                         ".endif\n" ::__VA_ARGS__)

#define EXPORT __attribute__((visibility("default"), noinline, used))

struct pair
{
    long first;
    short second;
    signed char third;
};

// nbpf:args has one of each: a 4-byte and an 8-byte register, a constant, a 2-byte and a signed 1-byte memory operand, an element of an
// array (base and scaled index), and a negative constant.
EXPORT void nbpf_usdt_args(int number, unsigned long value, const struct pair *pair, const unsigned long *array, long index)
{
    register const unsigned long *base __asm__("rcx") = array;
    register long at __asm__("rdx") = index;
    USDT("nbpf", "args", "0", "-4@%0 8@%1 -4@$42 2@%2 -1@%3 8@%4 -4@$-7", "r"(number), "r"(value), "m"(pair->second), "m"(pair->third),
         "m"(base[at]));
}

// One probe at two places, with the argument in a different one each time.
EXPORT void nbpf_usdt_twice(long x)
{
    register long first __asm__("rax") = x;
    USDT("nbpf", "twice", "0", "-8@%0", "r"(first));
    register long second __asm__("rsi") = x + 1;
    USDT("nbpf", "twice", "0", "-8@%0", "r"(second));
}

__attribute__((section(".probes"), used, visibility("hidden"))) volatile unsigned short nbpf_guarded_semaphore;

// A probe with a semaphore: fired only while someone listens. Returns the semaphore's count.
EXPORT int nbpf_usdt_guarded(void)
{
    if (nbpf_guarded_semaphore)
        USDT("nbpf", "guarded", "nbpf_guarded_semaphore", "");
    return nbpf_guarded_semaphore;
}

// Targets for uprobe_multi.
EXPORT int nbpf_multi_one(int x)
{
    __asm__ __volatile__("");
    return x + 1;
}

EXPORT int nbpf_multi_two(int x)
{
    __asm__ __volatile__("");
    return x + 2;
}

EXPORT int nbpf_multi_three(int x)
{
    __asm__ __volatile__("");
    return x + 3;
}
