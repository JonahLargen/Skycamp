using TimeZoneConverter;

namespace Skycamp.Web.Services;

public sealed class TimeZoneService(BrowserState browser, TimeProvider timeProvider)
{
    private TimeZoneInfo? _timeZone;
    private string? _timeZoneId;

    public DateTime Now => ConvertFromUtc(timeProvider.GetUtcNow().UtcDateTime);

    public DateOnly Today => DateOnly.FromDateTime(Now);

    public string DisplayName => Current.DisplayName;

    private TimeZoneInfo Current
    {
        get
        {
            if (_timeZone is null || _timeZoneId != browser.TimeZoneId)
            {
                _timeZoneId = browser.TimeZoneId;
                _timeZone = _timeZoneId is not null && TZConvert.TryGetTimeZoneInfo(_timeZoneId, out var found) ? found : TimeZoneInfo.Utc;
            }

            return _timeZone;
        }
    }

    public DateTime ConvertFromUtc(DateTime utcDateTime) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc), Current);
}
