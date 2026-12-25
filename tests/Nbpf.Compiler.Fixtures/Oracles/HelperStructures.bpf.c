// Oracle for the layouts of the structures a helper takes on the stack (Nbpf.Kernel.Structs, which eng/gen-helpers.cs writes from the UAPI header): one
// variable of each, so that this object's BTF describes them as clang lays them out. HelperStructureTests compares every member the two have.
//
// Unlike the other oracles this one includes the kernel's header, the build machine's, which may be older than the generator's newest: it then lacks the
// members added since, and has the same offsets for the rest. Regenerate HelperStructures.bpf.o with eng/gen-oracles.sh.

#include <linux/bpf.h>

struct bpf_fib_lookup fib_lookup;
struct bpf_pidns_info pidns_info;
struct bpf_redir_neigh redir_neigh;
struct bpf_sock_tuple sock_tuple;
struct bpf_tunnel_key tunnel_key;
struct bpf_xfrm_state xfrm_state;
struct btf_ptr typed_pointer;
