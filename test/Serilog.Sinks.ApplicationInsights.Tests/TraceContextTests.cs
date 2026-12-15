using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Serilog.Events;
using Serilog.Parsing;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;
using Xunit;

namespace Serilog.Sinks.ApplicationInsights.Tests;

public class TraceContextTests
{
    static readonly MessageTemplate Template = new MessageTemplateParser().Parse("test");

    static LogEvent Event(ActivityTraceId? traceId = null, ActivitySpanId? spanId = null, params (string Name, string Value)[] properties)
    {
        var props = new List<LogEventProperty>();
        foreach (var (name, value) in properties)
            props.Add(new LogEventProperty(name, new ScalarValue(value)));
        return traceId is { } t
            ? new LogEvent(DateTimeOffset.Now, LogEventLevel.Information, null, Template, props, t, spanId ?? default)
            : new LogEvent(DateTimeOffset.Now, LogEventLevel.Information, null, Template, props);
    }

    readonly TraceTelemetryConverter _converter = new();

    [Fact]
    public void NullLogEventIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _converter.TryGetTraceContext(null, out _, out _));
    }

    [Fact]
    public void UppercaseOperationIdIsAccepted()
    {
        var traceId = ActivityTraceId.CreateRandom();

        Assert.True(_converter.TryGetTraceContext(Event(properties: ("OperationId", traceId.ToHexString().ToUpperInvariant())), out var result, out _));
        Assert.Equal(traceId, result);
    }

    [Theory]
    [InlineData("00000000000000000000000000000000")] // all zeros is not a valid W3C id
    [InlineData("0123456789abcdef0123456789abcdeg")] // not hexadecimal
    [InlineData("0123456789abcdef")]                 // wrong length
    public void InvalidOperationIdFallsBackToTheLogEventsTrace(string operationId)
    {
        var traceId = ActivityTraceId.CreateRandom();
        var spanId = ActivitySpanId.CreateRandom();

        Assert.True(_converter.TryGetTraceContext(Event(traceId, spanId, ("OperationId", operationId)), out var resultTrace, out var resultSpan));
        Assert.Equal(traceId, resultTrace);
        Assert.Equal(spanId, resultSpan);
    }

    [Theory]
    [InlineData("0000000000000000")]
    [InlineData("parent123")]
    public void InvalidParentSpanIdFallsBackToTheLogEventsSpan(string parentSpanId)
    {
        var traceId = ActivityTraceId.CreateRandom();
        var spanId = ActivitySpanId.CreateRandom();

        Assert.True(_converter.TryGetTraceContext(Event(traceId, spanId, ("ParentSpanId", parentSpanId)), out _, out var resultSpan));
        Assert.Equal(spanId, resultSpan);
    }

    [Fact]
    public void OperationIdFromAnotherTraceDoesNotTakeTheLogEventsSpan()
    {
        var operationId = ActivityTraceId.CreateRandom();

        Assert.True(_converter.TryGetTraceContext(Event(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(),
            ("OperationId", operationId.ToHexString())), out var resultTrace, out var resultSpan));
        Assert.Equal(operationId, resultTrace);
        Assert.Equal(default, resultSpan);
    }

    [Fact]
    public void LogEventWithATraceButNoSpanHasNoSpan()
    {
        var traceId = ActivityTraceId.CreateRandom();

        Assert.True(_converter.TryGetTraceContext(Event(traceId), out var resultTrace, out var resultSpan));
        Assert.Equal(traceId, resultTrace);
        Assert.Equal(default, resultSpan);
    }

    [Fact]
    public void NoTraceWithoutOneOnTheLogEvent()
    {
        Assert.False(_converter.TryGetTraceContext(Event(), out _, out _));
    }

    [Fact]
    public void ConverterNotDerivedFromTheBaseUsesTheLogEventsTrace()
    {
        var sink = new RecordingSink(new MinimalConverter());
        var traceId = ActivityTraceId.CreateRandom();
        var spanId = ActivitySpanId.CreateRandom();

        using var current = new Activity("Current").Start();
        sink.Emit(Event(traceId, spanId));

        Assert.Equal(traceId, sink.LastTraceId);
        Assert.Equal(spanId, sink.LastParentSpanId);
        Assert.Same(current, Activity.Current);
    }

    [Fact]
    public void ConverterNotDerivedFromTheBaseTracksNoTraceWithoutOne()
    {
        var sink = new RecordingSink(new MinimalConverter());

        sink.Emit(Event());

        Assert.Null(sink.LastTraceId);
    }

    [Fact]
    public void CurrentTraceIsKeptWhenNoSpanIsKnown()
    {
        using var current = new Activity("Current").Start();
        var sink = new RecordingSink(new FixedTraceConverter(current.TraceId));

        sink.Emit(Event());

        Assert.Equal(current.TraceId, sink.LastTraceId);
        Assert.Equal(current.SpanId, sink.LastSpanId);
    }

    sealed class MinimalConverter : ITelemetryConverter
    {
        public IEnumerable<ITelemetry> Convert(LogEvent logEvent, IFormatProvider formatProvider)
        {
            yield return new TraceTelemetry("minimal");
        }
    }

    sealed class FixedTraceConverter : TraceTelemetryConverter
    {
        readonly ActivityTraceId _traceId;

        public FixedTraceConverter(ActivityTraceId traceId) => _traceId = traceId;

        public override bool TryGetTraceContext(LogEvent logEvent, out ActivityTraceId traceId, out ActivitySpanId spanId)
        {
            traceId = _traceId;
            spanId = default;
            return true;
        }
    }

    sealed class RecordingSink : ApplicationInsightsSink
    {
        static readonly Microsoft.ApplicationInsights.TelemetryClient Client = new(
            new Microsoft.ApplicationInsights.Extensibility.TelemetryConfiguration
            {
                ConnectionString = ApplicationInsightsTest.UnreachableConnectionString,
                DisableOfflineStorage = true
            });

        public RecordingSink(ITelemetryConverter converter) : base(Client, converter)
        {
        }

        public ActivityTraceId? LastTraceId { get; private set; }
        public ActivitySpanId? LastSpanId { get; private set; }
        public ActivitySpanId? LastParentSpanId { get; private set; }

        protected override void TrackTelemetry(ITelemetry telemetry)
        {
            LastTraceId = Activity.Current?.TraceId;
            LastSpanId = Activity.Current?.SpanId;
            LastParentSpanId = Activity.Current?.ParentSpanId;
        }
    }
}
