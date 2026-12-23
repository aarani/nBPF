namespace Nbpf.Core.Tests;

/// <summary>A directory of a test's own on the BPF filesystem, removed with every pin in it when the test is done.</summary>
internal sealed class PinDirectory : IDisposable
{
    // bpffs refuses names with a '.', which neither the prefix nor a Guid in this form has.
    public string Path { get; } = System.IO.Path.Combine(BpfFs.DefaultPath, $"nbpf-test-{Guid.NewGuid():N}");

    public string this[string name] => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a leftover pin in a throwaway kernel is harmless.
        }
    }
}
