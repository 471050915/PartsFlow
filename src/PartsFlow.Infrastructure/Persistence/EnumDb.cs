using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PartsFlow.Infrastructure.Persistence;

public static class EnumDb
{
    public static string ToSnake<T>(T value) where T : struct, Enum =>
        Regex.Replace(value.ToString(), "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant();

    public static T FromSnake<T>(string dbValue) where T : struct, Enum =>
        Enum.GetValues<T>().First(v => ToSnake(v) == dbValue.ToLowerInvariant());
}

public partial class SnakeCaseEnumConverter<T> : ValueConverter<T, string> where T : struct, Enum
{
    public SnakeCaseEnumConverter() : base(
        v => EnumDb.ToSnake(v),
        v => EnumDb.FromSnake<T>(v))
    { }
}
