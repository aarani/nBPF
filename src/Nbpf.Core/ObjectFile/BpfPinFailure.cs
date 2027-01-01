namespace Nbpf.Core.ObjectFile;

/// <summary>
/// Which pin a load failed over, carried on the exception the load threw, whatever its type, so that a caller can tell which of the pins it asked for it
/// was without reading the message.
/// </summary>
/// <param name="Path">The pin's full path; null for a map pinned by name whose name is no file name.</param>
/// <param name="Map">The map's name, when the pin is a map's.</param>
/// <param name="Program">The program's name, when the pin is a program's.</param>
public sealed record BpfPinFailure(string? Path, string? Map, string? Program)
{
    private const string Key = "Nbpf.Core.ObjectFile.BpfPinFailure";

    /// <summary>The pin <paramref name="exception"/> is about, or null for a failure that is about none.</summary>
    public static BpfPinFailure? Of(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.Data[Key] as BpfPinFailure;
    }

    /// <summary>Puts this on <paramref name="exception"/>, and returns it.</summary>
    internal TException On<TException>(TException exception) where TException : Exception
    {
        exception.Data[Key] = this;
        return exception;
    }
}
