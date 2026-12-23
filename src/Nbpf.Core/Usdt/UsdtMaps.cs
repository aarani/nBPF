using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core;

/// <summary>
/// The maps a loaded object's USDT programs find their arguments by, as libbpf's <c>usdt.bpf.h</c> declares them: <c>__bpf_usdt_specs</c>, the
/// argument descriptions by spec id, and, for kernels without BPF cookies, <c>__bpf_usdt_ip_to_spec_id</c>, the spec id by probed address.
/// Shared by the object's programs, whose attachments take and give back spec ids here.
/// </summary>
internal sealed class UsdtMaps
{
    internal const string SpecsMap = "__bpf_usdt_specs", AddressMap = "__bpf_usdt_ip_to_spec_id";
    private const int EEXIST = 17;

    private readonly BpfMapHandle _specs;
    private readonly BpfMapHandle? _addresses;
    private readonly int _capacity;
    private readonly Stack<int> _free = new();
    private int _next;

    /// <summary>Which libbpf's <c>struct __bpf_usdt_spec</c> the object's programs read: what <see cref="Add"/> takes.</summary>
    internal UsdtSpecLayout Layout { get; }

    private UsdtMaps(BpfMapHandle specs, UsdtSpecLayout layout, int capacity, BpfMapHandle? addresses)
    {
        _specs = specs;
        Layout = layout;
        _capacity = capacity;
        _addresses = addresses;
    }

    /// <summary>The object's USDT maps, or null when it has none.</summary>
    internal static UsdtMaps? Of(IReadOnlyDictionary<string, BpfObjectMap> maps)
    {
        if (!maps.TryGetValue(SpecsMap, out var specs))
            return null;
        if (specs.KeySize != 4 || UsdtArguments.LayoutOf(specs.ValueSize) is not { } layout)
            throw new InvalidDataException(
                $"The object's {SpecsMap} map has {specs.KeySize}-byte keys and {specs.ValueSize}-byte values: neither those of libbpf 0.8 to 1.6 " +
                $"(4 and {UsdtArguments.SpecSize(UsdtSpecLayout.Libbpf08)}) nor those of libbpf 1.7 and newer " +
                $"(4 and {UsdtArguments.SpecSize(UsdtSpecLayout.Libbpf17)}).");
        return new UsdtMaps(specs.Handle, layout, (int)specs.MaxEntries, maps.TryGetValue(AddressMap, out var addresses) ? addresses.Handle : null);
    }

    /// <summary>Writes <paramref name="spec"/> at an id of its own, which it returns.</summary>
    internal int Add(byte[] spec)
    {
        lock (_free)
        {
            if (!_free.TryPop(out var id))
            {
                if (_next >= _capacity)
                    throw new InvalidOperationException(
                        $"All {_capacity} USDT argument specs of the object are in use: detach some, or make {SpecsMap} larger (BPF_USDT_MAX_SPEC_CNT).");
                id = _next++;
            }

            Span<byte> key = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(key, id);
            BpfSyscall.UpdateElem(_specs, key, spec, MapUpdateFlags.Any);
            return id;
        }
    }

    /// <summary>Lets <paramref name="id"/> be used again; its entry is overwritten then.</summary>
    internal void Release(int id)
    {
        lock (_free)
            _free.Push(id);
    }

    /// <summary>Records the spec id of the probe at <paramref name="address"/>, for programs that cannot ask for their attach cookie.</summary>
    internal void AddAddress(ulong address, int id)
    {
        var addresses = _addresses ?? throw new InvalidOperationException(
            $"This kernel has no BPF cookies (Linux 5.15), and the object has no {AddressMap} map to find a USDT probe's arguments by.");
        Span<byte> key = stackalloc byte[8], value = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(key, address);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(value, id);
        try
        {
            BpfSyscall.UpdateElem(addresses, key, value, MapUpdateFlags.NoExist);
        }
        catch (BpfException e) when (e.Errno == EEXIST)
        {
            throw new InvalidOperationException(
                $"Another attachment of this object has a USDT probe at address 0x{address:x}, and without BPF cookies (Linux 5.15) " +
                "a program tells probes apart by their address only.", e);
        }
    }

    internal unsafe void RemoveAddress(ulong address)
    {
        if (_addresses is { IsClosed: false })
            BpfSyscall.DeleteElem(_addresses, &address);
    }
}
