using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.DataContracts;
using Serilog.Events;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;
using Xunit;

namespace Serilog.Sinks.ApplicationInsights.Tests.TelemetryConverters;

public class CustomTelemetryConversionTest : ApplicationInsightsTest
{
    public CustomTelemetryConversionTest() : base(new CustomConverter())
    {
    }

    [Fact]
    public void LogCustom()
    {
        Logger.Information("test");

        Assert.Equal("test", LastSubmittedTraceTelemetry.Message);
    }

    [Fact]
    public void CustomTraceContextIsUsed()
    {
        var traceId = ActivityTraceId.CreateRandom();
        var parentSpanId = ActivitySpanId.CreateRandom();

        Logger.Information("test {operation_Id} {operation_parentId}", traceId.ToHexString(), parentSpanId.ToHexString());

        Assert.Equal(traceId, LastTracked.TraceId);
        Assert.Equal(parentSpanId, LastTracked.ParentSpanId);
        Assert.False(LastSubmittedTraceTelemetry.Properties.ContainsKey("operation_Id"));
    }

    class CustomConverter : TraceTelemetryConverter
    {
        // Application Insights 3 takes the operation id and parent id from the current activity, so a converter
        // supplies them by overriding TryGetTraceContext rather than by setting them on the telemetry's context.
        public override bool TryGetTraceContext(LogEvent logEvent, out ActivityTraceId traceId, out ActivitySpanId spanId)
        {
            if (logEvent.Properties.TryGetValue("operation_Id", out var operationId)
                && logEvent.Properties.TryGetValue("operation_parentId", out var parentId))
            {
                traceId = ActivityTraceId.CreateFromString(operationId.ToString().Trim('"').AsSpan());
                spanId = ActivitySpanId.CreateFromString(parentId.ToString().Trim('"').AsSpan());
                return true;
            }

            return base.TryGetTraceContext(logEvent, out traceId, out spanId);
        }

        public override IEnumerable<ITelemetry> Convert(LogEvent logEvent, IFormatProvider formatProvider)
        {
            // first create a default TraceTelemetry using the sink's default logic
            // .. but without the log level, and (rendered) message (template) included in the Properties
            foreach (var telemetry in base.Convert(logEvent, formatProvider))
            {
                // then go ahead and post-process the telemetry's context to contain the user id as desired
                if (logEvent.Properties.ContainsKey("UserId"))
                    telemetry.Context.User.Id = logEvent.Properties["UserId"].ToString();
                // typecast to ISupportProperties so you can manipulate the properties as desired
                var propTelematry = (ISupportProperties)telemetry;

                // find redundent properties
                var removeProps = new[] { "UserId", "operation_parentId", "operation_Id" };
                removeProps = removeProps.Where(prop => propTelematry.Properties.ContainsKey(prop)).ToArray();

                foreach (var prop in removeProps)
                    // remove redundent properties
                    propTelematry.Properties.Remove(prop);

                yield return telemetry;
            }
        }
    }
}
