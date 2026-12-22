using System.Collections.Concurrent;
using System.Diagnostics;

namespace TinyFileViewer.Application.Telemetry;

/// <summary>
/// OpenTelemetry-compatible tracing via System.Diagnostics.ActivitySource
/// with a lightweight in-memory ring buffer for diagnostics.
/// </summary>
public static class ViewerTelemetry
{
    public const string SourceName = "TinyFileViewer";
    public static readonly ActivitySource Source = new(SourceName, "1.0.0");

    private static readonly ConcurrentQueue<string> RecentSpans = new();
    private static readonly ActivityListener Listener;

    static ViewerTelemetry()
    {
        Listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                string entry = $"[{activity.StartTimeUtc:HH:mm:ss.fff}] {activity.OperationName} ({activity.Duration.TotalMilliseconds:F2} ms)";
                RecentSpans.Enqueue(entry);
                while (RecentSpans.Count > 200)
                {
                    RecentSpans.TryDequeue(out _);
                }
            }
        };
        ActivitySource.AddActivityListener(Listener);
    }

    public static Activity? StartSpan(string operationName, string? detail = null)
    {
        var activity = Source.StartActivity(operationName, ActivityKind.Internal);
        if (activity is not null && !string.IsNullOrEmpty(detail))
        {
            activity.SetTag("detail", detail);
        }
        return activity;
    }

    public static IReadOnlyList<string> GetRecentSpans() => RecentSpans.ToArray();
}
