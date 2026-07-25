using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NextQueue.Infrastructure.Persistence;

internal static class UtcValueConverters
{
    public static readonly ValueConverter<DateTime, DateTime> DateTime =
        new(
            value => EnsureUtc(value),
            value => System.DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static readonly ValueConverter<DateTime?, DateTime?> NullableDateTime =
        new(
            value => value.HasValue ? EnsureUtc(value.Value) : value,
            value => value.HasValue
                ? System.DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : value);

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : throw new InvalidOperationException("Only UTC DateTime values may be persisted.");
}
