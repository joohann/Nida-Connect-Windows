namespace NidaConnect.Core.Diagnostics;

/// <summary>A short line about what the app did, for finding out why something does not work. No personal data.</summary>
public interface ILog
{
    void Info(string message);
}

public sealed class NullLog : ILog
{
    public static NullLog Instance { get; } = new();

    public void Info(string message)
    {
    }
}
