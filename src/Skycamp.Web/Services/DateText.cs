using System.Globalization;

namespace Skycamp.Web.Services;

public static class DateText
{
    public static string Day(DateOnly date, DateOnly today) =>
        date.ToString(date.Year == today.Year ? "MMM d" : "MMM d, yyyy", CultureInfo.CurrentCulture);

    public static string RelativeDay(DateOnly date, DateOnly today) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "Today",
        1 => "Tomorrow",
        -1 => "Yesterday",
        > 1 and < 7 => date.ToString("dddd", CultureInfo.CurrentCulture),
        _ => Day(date, today)
    };

    public static string Moment(DateTime local, DateTime localNow)
    {
        var age = localNow - local;

        // Clocks differ a little between the server that wrote the time and the one that shows it.
        if (age < TimeSpan.FromMinutes(1) && age > TimeSpan.FromMinutes(-5))
        {
            return "just now";
        }

        if (age > TimeSpan.Zero && age < TimeSpan.FromHours(1))
        {
            return $"{(int)age.TotalMinutes} min ago";
        }

        var day = DateOnly.FromDateTime(local);
        var today = DateOnly.FromDateTime(localNow);
        var time = local.ToString("h:mm tt", CultureInfo.CurrentCulture);

        return (today.DayNumber - day.DayNumber) switch
        {
            0 => $"Today at {time}",
            1 => $"Yesterday at {time}",
            _ => $"{Day(day, today)} at {time}"
        };
    }
}
