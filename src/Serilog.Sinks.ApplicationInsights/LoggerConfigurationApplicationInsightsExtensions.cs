// Copyright 2016 Serilog Contributors
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.Channel;
using Microsoft.ApplicationInsights.Extensibility;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.ApplicationInsights;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;

namespace Serilog;

/// <summary>
///     Adds the WriteTo.ApplicationInsights() extension method to <see cref="LoggerConfiguration" />.
/// </summary>
public static class LoggerConfigurationApplicationInsightsExtensions
{
    /// <summary>
    ///     Adds a Serilog sink that writes <see cref="LogEvent">log events</see> to Microsoft Application Insights
    ///     using a custom <see cref="ITelemetry" /> converter / constructor.
    /// </summary>
    /// <param name="loggerConfiguration">The logger configuration.</param>
    /// <param name="telemetryConfiguration">
    ///     The Application Insights configuration settings, usually the application's own. When null, the shared
    ///     default from <see cref="TelemetryConfiguration.CreateDefault" /> is used.
    /// </param>
    /// <param name="telemetryConverter">Required telemetry converter.</param>
    /// <param name="restrictedToMinimumLevel">The minimum log event level required in order to write an event to the sink.</param>
    /// <param name="levelSwitch">Logging level switch for this sink</param>
    /// <returns></returns>
    public static LoggerConfiguration ApplicationInsights(
        this LoggerSinkConfiguration loggerConfiguration,
        TelemetryConfiguration telemetryConfiguration,
        ITelemetryConverter telemetryConverter,
        LogEventLevel restrictedToMinimumLevel = LevelAlias.Minimum,
        LoggingLevelSwitch levelSwitch = null)
    {
        var client = new TelemetryClient(telemetryConfiguration ?? TelemetryConfiguration.CreateDefault());

        return loggerConfiguration.ApplicationInsights(client, telemetryConverter, restrictedToMinimumLevel, levelSwitch);
    }

    /// <summary>
    ///     Adds a Serilog sink that writes <see cref="LogEvent">log events</see> to Microsoft Application Insights
    ///     using the shared default <see cref="TelemetryConfiguration" /> from
    ///     <see cref="TelemetryConfiguration.CreateDefault" />, which reads its connection string from the
    ///     <c>APPLICATIONINSIGHTS_CONNECTION_STRING</c> environment variable unless one is set on it.
    /// </summary>
    /// <param name="loggerConfiguration">The logger configuration.</param>
    /// <param name="telemetryConverter">Required telemetry converter.</param>
    /// <param name="restrictedToMinimumLevel">The minimum log event level required in order to write an event to the sink.</param>
    /// <param name="levelSwitch">Logging level switch for this sink</param>
    /// <returns></returns>
    public static LoggerConfiguration ApplicationInsights(
        this LoggerSinkConfiguration loggerConfiguration,
        ITelemetryConverter telemetryConverter,
        LogEventLevel restrictedToMinimumLevel = LevelAlias.Minimum,
        LoggingLevelSwitch levelSwitch = null)
    {
        var client = new TelemetryClient(TelemetryConfiguration.CreateDefault());

        return loggerConfiguration.ApplicationInsights(client, telemetryConverter, restrictedToMinimumLevel, levelSwitch);
    }

    /// <summary>
    ///     Adds a Serilog sink that writes <see cref="LogEvent">log events</see> to Microsoft Application Insights
    ///     using a custom <see cref="ITelemetry" /> converter / constructor.
    /// </summary>
    /// <param name="loggerConfiguration">The logger configuration.</param>
    /// <param name="telemetryClient">Required Application Insights telemetry client.</param>
    /// <param name="telemetryConverter">Required telemetry converter.</param>
    /// <param name="restrictedToMinimumLevel">The minimum log event level required in order to write an event to the sink.</param>
    /// <param name="levelSwitch">Logging level switch for this sink</param>
    /// <returns></returns>
    public static LoggerConfiguration ApplicationInsights(
        this LoggerSinkConfiguration loggerConfiguration,
        TelemetryClient telemetryClient,
        ITelemetryConverter telemetryConverter,
        LogEventLevel restrictedToMinimumLevel = LevelAlias.Minimum,
        LoggingLevelSwitch levelSwitch = null)
    {
        return loggerConfiguration.Sink(new ApplicationInsightsSink(telemetryClient, telemetryConverter), restrictedToMinimumLevel, levelSwitch);
    }

    /// <summary>
    ///     Adds a Serilog sink that writes <see cref="LogEvent">log events</see> to Microsoft Application Insights
    ///     using a custom <see cref="ITelemetry" /> converter / constructor. Only use in rare cases when your application
    ///     doesn't have an already-constructed AI telemetry configuration, which is extremely rare.
    /// </summary>
    /// <param name="loggerConfiguration">The logger configuration.</param>
    /// <param name="connectionString">Required Application Insights connection string.</param>
    /// <param name="telemetryConverter">Required telemetry converter.</param>
    /// <param name="restrictedToMinimumLevel">The minimum log event level required in order to write an event to the sink.</param>
    /// <param name="levelSwitch">Logging level switch for this sink</param>
    /// <returns></returns>
    public static LoggerConfiguration ApplicationInsights(
        this LoggerSinkConfiguration loggerConfiguration,
        string connectionString,
        ITelemetryConverter telemetryConverter,
        LogEventLevel restrictedToMinimumLevel = LevelAlias.Minimum,
        LoggingLevelSwitch levelSwitch = null)
    {
        // CreateDefault() returns a configuration shared by the whole process, so the sink gets its own when it has
        // a connection string of its own.
        var config = string.IsNullOrWhiteSpace(connectionString)
            ? TelemetryConfiguration.CreateDefault()
            : new TelemetryConfiguration { ConnectionString = connectionString };

        var client = new TelemetryClient(config);

        return loggerConfiguration.ApplicationInsights(client, telemetryConverter, restrictedToMinimumLevel, levelSwitch);
    }
}
