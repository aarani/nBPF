namespace Nbpf.Tool;

/// <summary>A failure whose message is all the user needs: it is printed without a stack trace.</summary>
internal sealed class ToolException : Exception
{
    public ToolException(string message)
        : base(message)
    {
    }

    public ToolException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
