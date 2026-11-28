namespace NidaConnect.Core.Notifications;

/// <summary>A notification to show, now (<see cref="Date"/> is null) or at a set moment. Value object.</summary>
public sealed record PlannedNotification(string Id, string Title, string Body, DateTimeOffset? Date);
