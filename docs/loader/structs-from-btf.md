# C# structs from BTF

Hand-written `[StructLayout]` mirrors of C structs are a permanent source of silent
corruption. BTF carries exact member byte offsets, sizes, and bitfield metadata, so
generate `LayoutKind.Explicit` with `[FieldOffset]` taken straight from BTF. Padding
and alignment mismatches become structurally impossible.

Mapping rules:

| C | C# |
|---|---|
| `char comm[16]` | `[InlineArray(16)] struct CommBuffer` + `ReadOnlySpan<byte>` accessor + NUL-stopping `ToString()` |
| bitfields | private backing integer + generated mask/shift properties |
| `enum` | C# enum with the correct underlying type |
| kernel pointer | `KPtr<T>` — a wrapper over `ulong`, deliberately not dereferenceable |
| nested struct | nested generated struct, same rules recursively |

**Emit a hash of the source BTF into the generated type and verify it at load time**,
so a stale pre-built `.bpf.o` fails loudly instead of misparsing.
