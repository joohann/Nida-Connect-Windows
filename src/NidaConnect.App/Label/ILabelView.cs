using NidaConnect.Core.Labels;

namespace NidaConnect.App.Label;

/// <summary>Something that shows the label state: the moon in the notification area.</summary>
public interface ILabelView
{
    void Render(LabelState state);

    /// <summary>A line about where the times come from, or why they are missing.</summary>
    void ShowStatus(string text);
}
