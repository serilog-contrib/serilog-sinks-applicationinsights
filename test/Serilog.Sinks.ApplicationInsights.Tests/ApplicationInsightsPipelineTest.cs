using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.ApplicationInsights.Extensibility;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace Serilog.Sinks.ApplicationInsights.Tests;

/// <summary>
///     Writes log events through Application Insights 3's own OpenTelemetry pipeline into an in-memory exporter, to
///     check the trace and span each exported log record carries: Application Insights shows these as the operation id
///     and parent id.
/// </summary>
public sealed class ApplicationInsightsPipelineTest : IDisposable
{
    readonly List<LogRecord> _logRecords = new();
    readonly List<Activity> _spans = new();
    readonly TelemetryConfiguration _configuration;
    readonly Logger _logger;

    public ApplicationInsightsPipelineTest()
    {
        _configuration = new TelemetryConfiguration
        {
            ConnectionString = ApplicationInsightsTest.UnreachableConnectionString,
            DisableOfflineStorage = true
        };
        _configuration.ConfigureOpenTelemetryBuilder(builder => builder
            .WithLogging(logging => logging.AddInMemoryExporter(_logRecords))
            .WithTracing(tracing => tracing.AddInMemoryExporter(_spans)));

        _logger = new LoggerConfiguration()
            .WriteTo.ApplicationInsights(_configuration, TelemetryConverter.Traces)
            .CreateLogger();
    }

    public void Dispose()
    {
        _logger.Dispose();
        (_configuration as IDisposable)?.Dispose();
    }

    [Fact]
    public void LogWrittenInsideAnActivityIsExportedInItsSpan()
    {
        using var activity = new Activity("Request").Start();

        _logger.Information("Hello, {Name}!", "world");
        _logger.Error(new InvalidOperationException("boom"), "It failed");
        _logger.Dispose();

        Assert.Equal(2, _logRecords.Count);
        Assert.All(_logRecords, record =>
        {
            Assert.Equal(activity.TraceId, record.TraceId);
            Assert.Equal(activity.SpanId, record.SpanId);
        });
        Assert.Same(activity, Activity.Current);
    }

    [Fact]
    public void OperationIdPropertySetsTheExportedTrace()
    {
        var operationId = ActivityTraceId.CreateRandom();

        _logger.Information("Finished {OperationId}", operationId.ToHexString());
        _logger.Dispose();

        var record = Assert.Single(_logRecords);
        Assert.Equal(operationId, record.TraceId);
        Assert.Null(Activity.Current);
    }

    [Fact]
    public void LogEventFromAnEarlierTraceKeepsItsOwnTrace()
    {
        // As when a sink runs after the request that wrote the event, behind Serilog.Sinks.Async or a batching wrapper.
        LogEvent logEvent;
        ActivitySpanId earlierSpanId;
        using (var earlier = new Activity("Earlier").Start())
        {
            earlierSpanId = earlier.SpanId;
            logEvent = new LogEvent(DateTimeOffset.Now, LogEventLevel.Information, null,
                new MessageTemplateParser().Parse("From earlier"), Array.Empty<LogEventProperty>(),
                earlier.TraceId, earlier.SpanId);
        }

        using var later = new Activity("Later").Start();
        _logger.Write(logEvent);
        _logger.Dispose();

        var record = Assert.Single(_logRecords);
        Assert.Equal(logEvent.TraceId, record.TraceId);
        Assert.NotEqual(later.TraceId, record.TraceId);
        Assert.NotEqual(earlierSpanId, record.SpanId);
        Assert.Same(later, Activity.Current);
        Assert.DoesNotContain(_spans, span => span.OperationName.StartsWith("Serilog", StringComparison.Ordinal));
    }

    [Fact]
    public void LogOutsideAnyTraceHasNone()
    {
        _logger.Information("No trace here");
        _logger.Dispose();

        var record = Assert.Single(_logRecords);
        Assert.Equal(default, record.TraceId);
    }
}
