using TimeZoneConverter;

namespace NextQueue.Infrastructure.Time;

public sealed class SystemTimeZone
{
    public const string DefaultWindowsId = "Bangladesh Standard Time";

    public string WindowsId => DefaultWindowsId;
    public string IanaId => TZConvert.WindowsToIana(DefaultWindowsId);
    public TimeZoneInfo Info => TZConvert.GetTimeZoneInfo(DefaultWindowsId);

    public DateTime ToLocal(DateTime utcDateTime)
    {
        if (utcDateTime.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Input must be UTC.", nameof(utcDateTime));
        return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, Info);
    }

    public DateTime ToUtc(DateTime localDateTime) =>
        TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified),
            Info);
}
