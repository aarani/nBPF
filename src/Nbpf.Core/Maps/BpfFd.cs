using System.Runtime.InteropServices;

namespace Nbpf.Core.Maps;

/// <summary>Keeps a handle's descriptor open while a map is given it.</summary>
internal ref struct BpfFd
{
    private readonly SafeHandle _handle;
    private bool _added;

    public BpfFd(SafeHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        _handle = handle;
        _handle.DangerousAddRef(ref _added);
        Value = (int)_handle.DangerousGetHandle();
    }

    public int Value { get; }

    public void Dispose()
    {
        if (_added)
            _handle.DangerousRelease();
        _added = false;
    }
}
