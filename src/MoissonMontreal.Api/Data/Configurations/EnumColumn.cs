namespace MoissonMontreal.Api.Data.Configurations;

public static class EnumColumn
{
    public static string IsValid<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(name => $"'{name}'"))})";
}
