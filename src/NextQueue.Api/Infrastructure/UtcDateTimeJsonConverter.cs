using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NextQueue.Api.Infrastructure;

internal sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetString();
        if (value is null || !value.EndsWith('Z') ||
            !DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed) ||
            parsed.Kind != DateTimeKind.Utc)
            throw new JsonException("Date-time values must be ISO-8601 UTC values ending in Z.");
        return parsed;
    }

    public override void Write(
        Utf8JsonWriter writer,
        DateTime value,
        JsonSerializerOptions options)
    {
        if (value.Kind != DateTimeKind.Utc)
            value = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        writer.WriteStringValue(value.ToString("O", CultureInfo.InvariantCulture));
    }
}
