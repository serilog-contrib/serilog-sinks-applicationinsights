// Copyright 2026 Serilog Contributors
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

using System.Diagnostics;

namespace Serilog.Sinks.ApplicationInsights;

/// <summary>
///     Makes a log event's trace current while its telemetry is tracked. Application Insights 3 reads a telemetry item's
///     operation id and parent id from <see cref="Activity.Current" />, and no longer lets them be set on the item.
/// </summary>
/// <remarks>
///     Nothing changes when the log event's trace is already current, which is the case whenever it is written
///     synchronously inside the activity it was logged in. Otherwise a child of the log event's span is made current: the
///     operation id is exact, and the parent id is that child's own span id, since an <see cref="Activity" />'s span id
///     cannot be chosen. The activity comes from no <see cref="ActivitySource" />, so no listener records it.
/// </remarks>
readonly struct TraceContextScope : IDisposable
{
    internal const string ActivityName = "Serilog.Sinks.ApplicationInsights.TraceContext";

    readonly Activity _activity;
    readonly Activity _previous;

    TraceContextScope(Activity activity, Activity previous)
    {
        _activity = activity;
        _previous = previous;
    }

    public static TraceContextScope Enter((ActivityTraceId TraceId, ActivitySpanId SpanId)? context)
    {
        if (context == null) return default;

        var (traceId, spanId) = context.Value;
        var current = Activity.Current;
        if (current != null && current.TraceId == traceId && (spanId == default || current.SpanId == spanId))
            return default;

        // A W3C parent needs a span id; a log event with none still gets its own trace.
        var parentSpanId = spanId == default ? ActivitySpanId.CreateRandom() : spanId;

        var activity = new Activity(ActivityName);
        activity.SetParentId(traceId, parentSpanId, ActivityTraceFlags.Recorded);
        activity.Start();

        return new TraceContextScope(activity, current);
    }

    public void Dispose()
    {
        if (_activity == null) return;

        _activity.Stop();

        // Stopping an activity whose parent was given by id leaves no current activity, so restore the one before it.
        Activity.Current = _previous;
    }
}
