using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Skycamp.ApiService.Common.Tracing;

public static class TelemetryConstants
{
    public const string ActivitySourceName = "Skycamp.ApiService";
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    public const string MeterName = "Skycamp.ApiService.Messages";
    public static readonly Meter Meter = new(MeterName);
    public static readonly Histogram<double> MessageDuration = Meter.CreateHistogram<double>(
        "skycamp.message.duration", "s", "Time to handle a command or query, by name and outcome.");
}
