using Nbpf.Core.Insns;
using Nbpf.Core.Maps;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// Opening a map from a descriptor, in one process: what is checked, and whose the descriptors are. Passing them to a process without privileges is in
/// <see cref="UnprivilegedPinTests"/>.
/// </summary>
public class MapDescriptorTests
{
    [KernelFeatureFact(MapType = BpfMapType.Hash)]
    public void An_opened_map_has_a_descriptor_of_its_own()
    {
        var made = BpfMap<uint, ulong>.Create(BpfMapType.Hash, maxEntries: 8, name: "t_by_fd");
        made[1] = 42;

        using (var view = BpfMap<uint, ulong>.Open(made.Handle))
        {
            Assert.NotEqual(made.Handle.Fd, view.Handle.Fd);
            Assert.Equal((BpfMapType.Hash, 8u), (view.Type, view.MaxEntries));
            Assert.Equal(42UL, view[1]);
            view[2] = 7;
        }

        Assert.Equal(7UL, made[2]); // disposing the view closed its descriptor, not the caller's

        using var opened = BpfObjectMap.Open(made.Handle);
        made.Dispose(); // nor does the caller's closing take the map from the one opened
        Assert.Equal("t_by_fd", opened.Name);
        Assert.Equal((4u, 8u, 8u), (opened.KeySize, opened.ValueSize, opened.MaxEntries));
        Assert.Null(opened.PinnedPath);
        Assert.Equal(7UL, opened.AsTyped<uint, ulong>()[2]);

        // A view of an opened map leaves the map's descriptor to the map.
        using (opened.AsTyped<uint, ulong>()) { }
        Assert.False(opened.Handle.IsClosed);
        Assert.Throws<ObjectDisposedException>(() => BpfObjectMap.Open(made.Handle));
    }

    [KernelFeatureFact(MapType = BpfMapType.Queue)]
    public void Opening_checks_the_kind_and_the_sizes_of_the_map()
    {
        using var hash = BpfMap<uint, ulong>.Create(BpfMapType.Hash, maxEntries: 4);

        // The messages are those of opening a pin.
        Assert.Contains("4-byte keys", Assert.Throws<ArgumentException>(() => BpfMap<ulong, ulong>.Open(hash.Handle)).Message);
        Assert.Contains("8-byte values", Assert.Throws<ArgumentException>(() => BpfMap<uint, uint>.Open(hash.Handle)).Message);
        Assert.Throws<InvalidOperationException>(() => BpfPerCpuMap<uint, ulong>.Open(hash.Handle));
        Assert.Throws<InvalidOperationException>(() => BpfSequenceMap<ulong>.Open(hash.Handle));
        Assert.Throws<InvalidOperationException>(() => BpfRingBuf<ulong>.Open(hash.Handle));

        using var file = File.OpenHandle("/dev/null");
        Assert.Contains("not one of a map", Assert.Throws<BpfException>(() => BpfObjectMap.Open(file)).Message);
        using var program = BpfProgram.Load(BpfProgType.SocketFilter, [Asm.MovImm(Reg.R0, 0), Asm.Exit()]);
        Assert.Contains("of a program, not a map", Assert.Throws<BpfException>(() => BpfObjectMap.Open(program.Handle)).Message);
        Assert.Throws<ArgumentNullException>(() => BpfObjectMap.Open(null!));
    }

    // The other views of a map come from the map opened as any other.
    [KernelFeatureFact(MapType = BpfMapType.BloomFilter)]
    public void The_views_of_other_map_types_work_on_an_opened_map()
    {
        using var made = BpfSyscall.CreateMap(BpfMapType.BloomFilter, 0, 8, 16);
        using var opened = BpfObjectMap.Open(made);
        var filter = opened.AsBloomFilter<ulong>();
        filter.Add(5);
        Assert.True(filter.MayContain(5));
    }

    [KernelFeatureTheory(MapType = BpfMapType.Array)]
    [InlineData(BpfMapAccess.ReadOnly)]
    [InlineData(BpfMapAccess.WriteOnly)]
    public void A_descriptor_keeps_what_it_was_opened_for(BpfMapAccess access)
    {
        using var made = BpfSyscall.CreateMap(BpfMapType.Array, 4, 8, 1, (uint)access);
        using var map = BpfMap<uint, ulong>.Open(made);

        var refused = Assert.Throws<BpfPermissionException>(() =>
        {
            if (access == BpfMapAccess.ReadOnly)
                map[0] = 1;
            else
                _ = map[0];
        });
        Assert.Contains(access == BpfMapAccess.ReadOnly ? "read-only" : "write-only", refused.Message);
    }

    [KernelFeatureFact(MapType = BpfMapType.RingBuf, Pinning = true)]
    public void A_ring_buffer_is_consumed_through_a_descriptor_for_reading_and_writing()
    {
        using var pins = new PinDirectory();
        using var made = BpfRingBuf<ulong>.Create((uint)Environment.SystemPageSize, "t_ring_fd");
        made.Pin(pins["ring"]);

        using (var opened = BpfRingBuf<ulong>.Open(made.Handle))
            Assert.Equal(made.Size, opened.Size);

        using var readOnly = BpfObjectMap.Open(pins["ring"], BpfMapAccess.ReadOnly);
        var refused = Assert.Throws<BpfPermissionException>(() => BpfRingBuf<ulong>.Open(readOnly.Handle));
        Assert.Contains("read-only", refused.Message);
    }
}
