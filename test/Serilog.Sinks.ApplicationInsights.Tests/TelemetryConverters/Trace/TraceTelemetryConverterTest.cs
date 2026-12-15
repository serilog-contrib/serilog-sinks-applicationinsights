using System.Diagnostics;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;
using Xunit;

namespace Serilog.Sinks.ApplicationInsights.Tests.TelemetryConverters.Trace;

public class TraceTelemetryConverterTest : ApplicationInsightsTest
{
    public TraceTelemetryConverterTest() : base(new TraceTelemetryConverter(), true, true)
    {
    }

    [Fact]
    public void MessagesAreFormattedWithoutQuotedStrings()
    {
        Logger.Information("Hello, {Name}!", "world");
        Assert.Equal("Hello, world!", LastSubmittedTraceTelemetry.Message);
    }

    [Fact]
    public void MessagesAreFormattedWithoutQuotedStringsWhenDestructuring()
    {
        Logger.Information("Hello, {@Name}", new { Foo = "foo", Bar = 123 });
        Assert.Equal("Hello, {\"Foo\":\"foo\",\"Bar\":123}", LastSubmittedTraceTelemetry.Message);
    }

    [Fact]
    public void MessageQuotesAreNotEscaped()
    {
        Logger.Information("Data: {MyData}", "This string is \"quoted\"");
        Assert.Equal("Data: This string is \"quoted\"", LastSubmittedTraceTelemetry.Message);
    }

    [Fact]
    public void DestructuredPropertyIsFormattedCorrectly()
    {
        Logger.Information("Hello, {@MyData}", new { Foo = "foo", Bar = 123 });
        Assert.Equal("{\"Foo\":\"foo\",\"Bar\":123}", LastSubmittedTraceTelemetry.Properties["MyData"]);
    }

    [Fact]
    public void TraceIdIsNullByDefault()
    {
        Logger.Information("Hello, {Name}!", "world");
        Assert.Null(LastTracked.TraceId);
    }

    [Fact]
    public void TraceIdIsSet()
    {
        using Activity activity = new("TestActivity");
        activity.Start();
        Logger.Information("Hello, {Name}!", "world");
        Assert.Equal(activity.TraceId, LastTracked.TraceId);
        Assert.Equal(activity.SpanId, LastTracked.SpanId);
        Assert.Same(activity, Activity.Current);
    }

    [Theory]
    [InlineData("Hello, {operationId}!")]
    [InlineData("Hello, {OperationId}!")]
    public void OperationIdTakesPrecedenceOverTraceId(string messageTemplate)
    {
        using Activity activity = new("TestActivity");
        activity.Start();
        string operationId = Guid.NewGuid().ToString("N");
        Logger.Information(messageTemplate, operationId);
        Assert.Equal(operationId, LastTracked.TraceId?.ToHexString());
        Assert.Same(activity, Activity.Current);
    }

    [Fact]
    public void OperationIdThatIsNotATraceIdIsIgnored()
    {
        using Activity activity = new("TestActivity");
        activity.Start();
        Logger.Information("Hello, {OperationId}!", "not-a-trace-id");
        Assert.Equal(activity.TraceId, LastTracked.TraceId);
    }

    [Fact]
    public void ParentSpanIdIsSet()
    {
        using Activity activity = new("TestActivity");
        activity.Start();
        string parentSpanId = ActivitySpanId.CreateRandom().ToHexString();
        Logger.Information("Test {ParentSpanId}", parentSpanId);
        Assert.Equal(activity.TraceId, LastTracked.TraceId);
        Assert.Equal(parentSpanId, LastTracked.ParentSpanId?.ToHexString());
        Assert.Same(activity, Activity.Current);
    }

    [Fact]
    public void VersionIsSet()
    {
        Logger.Information("Test {version}", "1.2.3");
        Assert.Equal("1.2.3", LastSubmittedTraceTelemetry.Context.Component.Version);
    }

    [Fact]
    public void OperationNameIsSet()
    {
        using Activity activity = new("MyOperation");
        activity.Start();

        Logger.Information("Test");

        Assert.Equal("MyOperation", LastSubmittedTraceTelemetry.Context.Operation.Name);
    }

    [Fact]
    public void BaggageIsSet()
    {
        using Activity activity = new("TestActivity");
        activity.AddBaggage("key1", "value1");
        activity.AddBaggage("key2", "value2");
        activity.Start();

        Logger.Information("Hello, world!");

        Assert.Equal("value1", LastSubmittedTraceTelemetry.Properties["key1"]);
        Assert.Equal("value2", LastSubmittedTraceTelemetry.Properties["key2"]);
    }
}
