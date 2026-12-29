namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules for a column that holds the name of an enum value.
/// </summary>
public static class EnumColumn
{
    /// <summary>
    /// Writes the SQL condition that only accepts the names of the enum.
    /// </summary>
    /// <typeparam name="TEnum">Enum saved in the column.</typeparam>
    /// <param name="column">Name of the column.</param>
    public static string IsValid<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"))})";
}
