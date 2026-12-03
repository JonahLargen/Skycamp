using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    // The hour of the assignee's day from which reminders are sent.
    [Range(0, 23)]
    public int ReminderHour { get; set; } = 8;

    // Reminders are kept from repeating by the stored ones, so this has to be longer than a todo counts as due soon.
    [Range(typeof(TimeSpan), "7.00:00:00", "3650.00:00:00")]
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(90);
}
