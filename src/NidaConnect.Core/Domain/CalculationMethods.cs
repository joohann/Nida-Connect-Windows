namespace NidaConnect.Core.Domain;

/// <summary>Aladhan's calculation methods, in the order the macOS app lists them. Names are in the language files.</summary>
public static class CalculationMethods
{
    public static IReadOnlyList<int> Ids { get; } = [3, 2, 4, 5, 1, 0, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23];

    public static string Key(int id) => $"method.{id}";
}
