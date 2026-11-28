namespace NidaConnect.Core.Notifications;

/// <summary>Shows notifications. The services only talk to this interface.</summary>
public interface INotifier
{
    /// <summary>Shows the notification now.</summary>
    void Show(PlannedNotification notification);
}
