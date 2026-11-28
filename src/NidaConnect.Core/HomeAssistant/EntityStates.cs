using System.Text.Json;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>
/// The current states of subscribed entities, kept up to date from <c>subscribe_entities</c> events, which come
/// compressed: "a" added (full), "c" changed (diff with "+"), "r" removed.
/// </summary>
public sealed class EntityStates
{
    private readonly Dictionary<string, string> _states = [];

    public IReadOnlyDictionary<string, string> Current => _states;

    public void Clear() => _states.Clear();

    public void Apply(JsonElement @event)
    {
        if (@event.TryGetProperty("a", out var added) && added.ValueKind == JsonValueKind.Object)
        {
            foreach (var entity in added.EnumerateObject())
            {
                Set(entity.Name, entity.Value);
            }
        }
        if (@event.TryGetProperty("c", out var changed) && changed.ValueKind == JsonValueKind.Object)
        {
            foreach (var entity in changed.EnumerateObject())
            {
                if (entity.Value.TryGetProperty("+", out var plus))
                {
                    Set(entity.Name, plus);
                }
            }
        }
        if (@event.TryGetProperty("r", out var removed) && removed.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in removed.EnumerateArray())
            {
                if (id.GetString() is { } name)
                {
                    _states.Remove(name);
                }
            }
        }
    }

    private void Set(string id, JsonElement state)
    {
        if (state.TryGetProperty("s", out var s) && s.ValueKind == JsonValueKind.String && s.GetString() is { } value)
        {
            _states[id] = value;
        }
    }
}
