using System;
using Microsoft.ApplicationInsights.Extensibility;
using Xunit;

namespace Serilog.Sinks.ApplicationInsights.Tests;

public class ConfigurationOverloadTests
{
    [Fact]
    public void ConnectionStringOverloadGivesEachSinkItsOwnConfiguration()
    {
        // TelemetryConfiguration.CreateDefault() is shared by the process, and Application Insights 3 refuses a
        // connection string once it is built, so a second sink setting one on it would throw.
        using var first = new LoggerConfiguration()
            .WriteTo.ApplicationInsights(ApplicationInsightsTest.UnreachableConnectionString, TelemetryConverter.Traces)
            .CreateLogger();
        using var second = new LoggerConfiguration()
            .WriteTo.ApplicationInsights(ApplicationInsightsTest.UnreachableConnectionString, TelemetryConverter.Events)
            .CreateLogger();

        first.Information("one");
        second.Information("two");
    }

    // These overloads fall back to TelemetryConfiguration.CreateDefault(). Application Insights 3 builds it on first
    // use, and without a connection string, set on it or in APPLICATIONINSIGHTS_CONNECTION_STRING, building throws.
    // The tests run without that variable, as in CI.

    [Fact]
    public void NullConfigurationFallsBackToTheSharedDefault()
    {
        AssertNeedsAConnectionString(() => new LoggerConfiguration()
            .WriteTo.ApplicationInsights((TelemetryConfiguration)null, TelemetryConverter.Traces));
    }

    [Fact]
    public void ConverterOnlyOverloadUsesTheSharedDefault()
    {
        AssertNeedsAConnectionString(() => new LoggerConfiguration()
            .WriteTo.ApplicationInsights(TelemetryConverter.Traces));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankConnectionStringFallsBackToTheSharedDefault(string connectionString)
    {
        AssertNeedsAConnectionString(() => new LoggerConfiguration()
            .WriteTo.ApplicationInsights(connectionString, TelemetryConverter.Traces));
    }

    static void AssertNeedsAConnectionString(Func<LoggerConfiguration> configure)
    {
        Assert.Null(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING"));

        var exception = Assert.Throws<InvalidOperationException>(configure);
        Assert.Contains("connection string", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
