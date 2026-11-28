namespace NidaConnect.Core.Time;

/// <summary>Called on every whole second of the system clock.</summary>
public interface ISecondListener
{
    void OnSecond(DateTimeOffset now);
}
