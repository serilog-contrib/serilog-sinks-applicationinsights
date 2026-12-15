using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Microsoft.ApplicationInsights.Extensibility;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;

namespace Serilog.Sinks.ApplicationInsights.Tests;

public abstract class ApplicationInsightsTest
{
    // The recording sink below never hands telemetry to this client. Its endpoint refuses connections, so nothing
    // would leave the machine if it did.
    internal const string UnreachableConnectionString =
        "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=http://127.0.0.1:9/";

    static readonly TelemetryClient UnusedClient =
        new(new TelemetryConfiguration { ConnectionString = UnreachableConnectionString, DisableOfflineStorage = true });

    readonly RecordingSink _sink;

    protected ApplicationInsightsTest(ITelemetryConverter converter = null, bool addOperationNameEnricher = false, bool addBaggageEnricher = false)
    {
        _sink = new RecordingSink(UnusedClient, converter ?? TelemetryConverter.Traces);

        var loggerConfiguration = new LoggerConfiguration()
            .WriteTo.Sink(_sink)
            .MinimumLevel.Debug()
            .Enrich.FromLogContext();

        loggerConfiguration = loggerConfiguration.Enrich.WithActivityDetails(addOperationNameEnricher, addBaggageEnricher);
        Logger = loggerConfiguration.CreateLogger();
    }

    protected ILogger Logger { get; }

    protected List<ITelemetry> SubmittedTelemetry => _sink.Tracked.Select(t => t.Telemetry).ToList();

    protected ITelemetry LastSubmittedTelemetry => SubmittedTelemetry.LastOrDefault();

    /// <summary>The telemetry last tracked, with the activity that was current while it was.</summary>
    protected TrackedTelemetry LastTracked => _sink.Tracked.LastOrDefault();

    protected TraceTelemetry LastSubmittedTraceTelemetry => SubmittedTelemetry.OfType<TraceTelemetry>().LastOrDefault();

    protected EventTelemetry LastSubmittedEventTelemetry => SubmittedTelemetry.OfType<EventTelemetry>().LastOrDefault();

    /// <summary>
    ///     Records each telemetry item in place of tracking it. Application Insights 3 takes the operation id and parent
    ///     id from <see cref="Activity.Current" /> at that moment, so that is recorded with it.
    /// </summary>
    sealed class RecordingSink : ApplicationInsightsSink
    {
        public RecordingSink(TelemetryClient telemetryClient, ITelemetryConverter telemetryConverter)
            : base(telemetryClient, telemetryConverter)
        {
        }

        public List<TrackedTelemetry> Tracked { get; } = new();

        protected override void TrackTelemetry(ITelemetry telemetry) => Tracked.Add(new TrackedTelemetry(telemetry, Activity.Current));
    }
}

/// <summary>A telemetry item and the trace that was current when it was tracked.</summary>
public sealed class TrackedTelemetry
{
    public TrackedTelemetry(ITelemetry telemetry, Activity current)
    {
        Telemetry = telemetry;
        TraceId = current?.TraceId;
        SpanId = current?.SpanId;
        ParentSpanId = current?.ParentSpanId;
    }

    public ITelemetry Telemetry { get; }

    /// <summary>What Application Insights 3 uses as the operation id.</summary>
    public ActivityTraceId? TraceId { get; }

    /// <summary>What Application Insights 3 uses as the parent id.</summary>
    public ActivitySpanId? SpanId { get; }

    public ActivitySpanId? ParentSpanId { get; }
}
