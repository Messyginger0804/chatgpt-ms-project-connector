using System.Globalization;
using System.Text;
using System.Text.Json;
using Json.Schema;

namespace ScheduleValidation;

public sealed record ValidationError(string Path, string Code, string Message);
public sealed record ValidationReport(IReadOnlyList<ValidationError> Errors, IReadOnlyList<string> Assumptions)
{
    public bool IsValid => Errors.Count == 0;
}

public static class ScheduleValidator
{
    public const int MaximumBytes = 1_048_576;
    private static readonly Lazy<JsonSchema> Schema = new(() =>
    {
        using var stream = typeof(ScheduleValidator).Assembly.GetManifestResourceStream("schedule-v1.schema.json")!;
        using var reader = new StreamReader(stream);
        return JsonSchema.FromText(reader.ReadToEnd(), new BuildOptions { SchemaRegistry = new() });
    });

    public static ValidationReport Validate(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var errors = new List<ValidationError>();
        if (Encoding.UTF8.GetByteCount(json) > MaximumBytes)
            return new([new("", "input_limit", "Schedule exceeds 1 MiB.")], []);
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            CheckDuplicateProperties(document.RootElement, "", errors);
            if (errors.Count > 0) return new(errors, []);
            var result = Schema.Value.Evaluate(document.RootElement, new EvaluationOptions
            {
                OutputFormat = OutputFormat.List, RequireFormatValidation = true, IncludeApplicatorErrors = false
            });
            if (!result.IsValid)
            {
                foreach (var detail in (result.Details ?? []).Prepend(result).Where(d => !d.IsValid && d.Errors != null))
                    foreach (var error in detail.Errors!)
                        errors.Add(new(detail.InstanceLocation.ToString(), $"schema.{error.Key}", error.Value));
                if (errors.Count == 0) errors.Add(new("", "schema", "Schedule does not satisfy schema v1."));
                return new(errors.Distinct().ToArray(), []);
            }
            ValidateSemantics(document.RootElement, errors);
            return new(errors, document.RootElement.GetProperty("assumptions").EnumerateArray().Select(a => a.GetString()!).ToArray());
        }
        catch (JsonException)
        {
            return new([new("", "invalid_json", "Expected strict JSON with maximum depth 32.")], []);
        }
    }

    private static void ValidateSemantics(JsonElement root, List<ValidationError> errors)
    {
        void Error(string path, string code, string message) => errors.Add(new(path, code, message));
        var calendars = Index(root, "calendars", errors);
        var tasks = Index(root, "tasks", errors);
        var resources = Index(root, "resources", errors);
        void CalendarReference(string id, string path)
        {
            if (!calendars.ContainsKey(id)) Error(path, "missing_reference", "Calendar ID does not exist.");
        }
        CalendarReference(Text(root, "calendarId"), "/calendarId");
        var conversion = root.GetProperty("calendars")[0];
        foreach (var (calendar, i) in root.GetProperty("calendars").EnumerateArray().Select((v, i) => (v, i)))
        {
            var path = $"/calendars/{i}";
            foreach (var key in new[] { "minutesPerDay", "minutesPerWeek" })
                if (SchemaInteger(calendar.GetProperty(key)) != SchemaInteger(conversion.GetProperty(key)))
                    Error($"{path}/{key}", "calendar_conversion", "V1 requires common project-wide duration conversion settings.");
            var days = new HashSet<int>();
            var hasWork = false;
            foreach (var (day, j) in calendar.GetProperty("week").EnumerateArray().Select((v, j) => (v, j)))
            {
                if (!days.Add(SchemaInteger(day.GetProperty("day"))))
                    Error($"{path}/week/{j}/day", "duplicate_day", "Every ISO weekday must appear once.");
                CheckIntervals(day.GetProperty("intervals"), $"{path}/week/{j}/intervals", errors);
                hasWork |= day.GetProperty("intervals").GetArrayLength() > 0;
            }
            if (!hasWork) Error($"{path}/week", "nonworking_calendar", "V1 requires at least one regular working interval.");
            var dates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (exception, j) in calendar.GetProperty("exceptions").EnumerateArray().Select((v, j) => (v, j)))
            {
                if (!dates.Add(Text(exception, "date")))
                    Error($"{path}/exceptions/{j}/date", "duplicate_date", "Only one override per date is allowed.");
                CheckIntervals(exception.GetProperty("intervals"), $"{path}/exceptions/{j}/intervals", errors);
            }
        }
        var hierarchy = tasks.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var wbsCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (task, i) in root.GetProperty("tasks").EnumerateArray().Select((v, i) => (v, i)))
        {
            var path = $"/tasks/{i}";
            var id = Text(task, "id");
            CalendarReference(Text(task, "calendarId"), $"{path}/calendarId");
            if (task.TryGetProperty("wbsCode", out var wbs) && !wbsCodes.Add(wbs.GetString()!))
                Error($"{path}/wbsCode", "duplicate_wbs", "Supplied WBS display codes must be unique.");
            if (task.GetProperty("parentId").ValueKind != JsonValueKind.Null)
            {
                var parentId = Text(task, "parentId");
                if (!tasks.TryGetValue(parentId, out var parent))
                    Error($"{path}/parentId", "missing_reference", "Parent task ID does not exist.");
                else
                {
                    hierarchy[parentId].Add(id);
                    if (Text(parent, "kind") != "summary")
                        Error($"{path}/parentId", "invalid_parent", "Parent must be a summary task.");
                }
            }
            if (Text(task, "kind") == "task")
            {
                if (Number(task.GetProperty("duration"), "value") <= 0)
                    Error($"{path}/duration/value", "positive_quantity", "Ordinary tasks need positive duration; use a milestone for zero.");
                if (Text(task, "taskType") == "fixedWork" && !task.GetProperty("effortDriven").GetBoolean())
                    Error($"{path}/effortDriven", "fixed_work", "Fixed-work tasks must be effort driven.");
            }
        }
        CheckCycles(hierarchy, "/tasks", "hierarchy_cycle", errors);
        foreach (var (task, i) in root.GetProperty("tasks").EnumerateArray().Select((v, i) => (v, i)))
            if (Text(task, "kind") == "summary" && hierarchy[Text(task, "id")].Count == 0)
                Error($"/tasks/{i}", "empty_summary", "Summary tasks must have children.");
        var graph = tasks.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var links = new HashSet<(string, string)>();
        foreach (var (link, i) in root.GetProperty("dependencies").EnumerateArray().Select((v, i) => (v, i)))
        {
            var from = Text(link, "from");
            var to = Text(link, "to");
            foreach (var key in new[] { "from", "to" })
                if (!tasks.TryGetValue(Text(link, key), out var endpoint))
                    Error($"/dependencies/{i}/{key}", "missing_reference", "Dependency task ID does not exist.");
                else if (Text(endpoint, "kind") == "summary")
                    Error($"/dependencies/{i}/{key}", "summary_dependency", "V1 links only ordinary tasks and milestones.");
            if (!links.Add((from, to))) Error($"/dependencies/{i}", "duplicate_dependency", "Only one dependency per endpoint pair is allowed.");
            if (from == to) Error($"/dependencies/{i}/to", "self_dependency", "A task cannot depend on itself.");
            if (graph.ContainsKey(from) && graph.ContainsKey(to)) graph[from].Add(to);
        }
        CheckCycles(graph, "/dependencies", "dependency_cycle", errors);
        var precision = SchemaInteger(root.GetProperty("currency").GetProperty("decimalPlaces"));
        foreach (var (resource, i) in root.GetProperty("resources").EnumerateArray().Select((v, i) => (v, i)))
        {
            var work = Text(resource, "kind") == "work";
            if (work) CalendarReference(Text(resource, "calendarId"), $"/resources/{i}/calendarId");
            var rateKey = work ? "hourlyRate" : "unitRate";
            if (Text(resource, rateKey).Split('.').ElementAtOrDefault(1)?.Length > precision)
                Error($"/resources/{i}/{rateKey}", "money_precision", "Rate has more fractional digits than the currency allows.");
        }
        var pairs = new HashSet<(string, string)>();
        var assignedWork = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (assignment, i) in root.GetProperty("assignments").EnumerateArray().Select((v, i) => (v, i)))
        {
            var path = $"/assignments/{i}";
            var taskId = Text(assignment, "taskId");
            var resourceId = Text(assignment, "resourceId");
            if (!tasks.TryGetValue(taskId, out var task)) Error($"{path}/taskId", "missing_reference", "Task ID does not exist.");
            else if (Text(task, "kind") != "task") Error($"{path}/taskId", "assignment_target", "Assignments belong only to ordinary tasks.");
            if (!resources.TryGetValue(resourceId, out var resource)) Error($"{path}/resourceId", "missing_reference", "Resource ID does not exist.");
            else if (Text(resource, "kind") != Text(assignment, "kind"))
                Error($"{path}/kind", "assignment_kind", "Assignment kind must match the resource.");
            if (!pairs.Add((taskId, resourceId))) Error(path, "duplicate_assignment", "Only one assignment per task/resource pair is allowed.");
            var work = Text(assignment, "kind") == "work";
            var quantityKey = work ? "workHours" : "quantity";
            if (Number(assignment, quantityKey) <= 0) Error($"{path}/{quantityKey}", "positive_quantity", "Assigned quantity must be positive.");
            if (work)
            {
                assignedWork.Add(taskId);
                if (Number(assignment, "units") is <= 0 or > 1)
                    Error($"{path}/units", "allocation_range", "Allocation must be greater than zero and at most one.");
            }
        }
        foreach (var (task, i) in root.GetProperty("tasks").EnumerateArray().Select((v, i) => (v, i)))
            if (Text(task, "kind") == "task" && Text(task, "taskType") == "fixedWork" && !assignedWork.Contains(Text(task, "id")))
                Error($"/tasks/{i}/taskType", "missing_work", "Fixed-work tasks require a work assignment.");
    }

    private static Dictionary<string, JsonElement> Index(JsonElement root, string key, List<ValidationError> errors)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (item, i) in root.GetProperty(key).EnumerateArray().Select((v, i) => (v, i)))
            if (!result.TryAdd(Text(item, "id"), item))
                errors.Add(new($"/{key}/{i}/id", "duplicate_id", "IDs must be unique within the collection."));
        return result;
    }

    private static void CheckIntervals(JsonElement intervals, string path, List<ValidationError> errors)
    {
        var previousEnd = -1;
        foreach (var (interval, i) in intervals.EnumerateArray().Select((v, i) => (v, i)))
        {
            var start = SchemaInteger(interval[0]);
            var end = SchemaInteger(interval[1]);
            if (start >= end || start < previousEnd)
                errors.Add(new($"{path}/{i}", "invalid_interval", "Intervals must be ordered, nonoverlapping and have start before end."));
            previousEnd = end;
        }
    }

    private static void CheckCycles(Dictionary<string, List<string>> graph, string path, string code, List<ValidationError> errors)
    {
        var degrees = graph.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var next in graph.Values.SelectMany(edges => edges)) degrees[next]++;
        var queue = new Queue<string>(degrees.Keys.Where(id => degrees[id] == 0));
        var visited = 0;
        while (queue.TryDequeue(out var current))
        {
            visited++;
            foreach (var next in graph[current])
                if (--degrees[next] == 0) queue.Enqueue(next);
        }
        if (visited != graph.Count) errors.Add(new(path, code, "The graph contains a cycle."));
    }

    private static void CheckDuplicateProperties(JsonElement element, string path, List<ValidationError> errors)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                var childPath = $"{path}/{property.Name.Replace("~", "~0").Replace("/", "~1")}";
                if (!names.Add(property.Name)) errors.Add(new(childPath, "duplicate_property", "Duplicate JSON property is not allowed."));
                CheckDuplicateProperties(property.Value, childPath, errors);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var (item, i) in element.EnumerateArray().Select((v, i) => (v, i)))
                CheckDuplicateProperties(item, $"{path}/{i}", errors);
    }

    private static string Text(JsonElement item, string key) => item.GetProperty(key).GetString()!;
    private static decimal Number(JsonElement item, string key) =>
        decimal.Parse(Text(item, key), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    // JSON Schema "integer" also matches zero-fraction encodings such as 480.0 or 2.4e3,
    // which JsonElement.GetInt32 rejects. Schema validation has already enforced the type
    // and range bounds, so this only widens the numeric lexeme handling without hiding
    // genuine fractional or out-of-range inputs, which never reach semantic checks.
    private static int SchemaInteger(JsonElement element)
    {
        if (element.TryGetInt32(out var value)) return value;
        if (!decimal.TryParse(element.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
            number != decimal.Truncate(number) || number is < int.MinValue or > int.MaxValue)
            throw new FormatException($"Expected an integer JSON number but found '{element.GetRawText()}'.");
        return checked((int)number);
    }
}
