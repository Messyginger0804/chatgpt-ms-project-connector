using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ScheduleValidation;

public sealed record SchedulePreviewReport(ValidationReport Validation, string? Html);

public static class SchedulePreview
{
    public static SchedulePreviewReport Create(string json)
    {
        var validation = ScheduleValidator.Validate(json);
        if (!validation.IsValid) return new(validation, null);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tasks = root.GetProperty("tasks").EnumerateArray().ToArray();
        var resources = root.GetProperty("resources").EnumerateArray().ToDictionary(r => Text(r, "id"));
        var byId = tasks.ToDictionary(t => Text(t, "id"));
        var children = tasks.ToDictionary(t => Text(t, "id"), _ => new List<JsonElement>());
        var roots = new List<JsonElement>();
        foreach (var task in tasks)
        {
            if (task.GetProperty("parentId").ValueKind == JsonValueKind.Null) roots.Add(task);
            else children[Text(task, "parentId")].Add(task);
        }

        // Input order is preserved among siblings; parents need not precede children.
        var ordered = new List<(JsonElement Task, int Depth)>();
        var pending = new Stack<(JsonElement Task, int Depth)>(roots.AsEnumerable().Reverse().Select(t => (t, 0)));
        while (pending.TryPop(out var next))
        {
            ordered.Add(next);
            foreach (var child in children[Text(next.Task, "id")].AsEnumerable().Reverse())
                pending.Push((child, next.Depth + 1));
        }

        var labor = tasks.ToDictionary(t => Text(t, "id"), _ => 0m);
        var materials = tasks.ToDictionary(t => Text(t, "id"), _ => 0m);
        var assignments = root.GetProperty("assignments").EnumerateArray().ToArray();
        foreach (var assignment in assignments)
        {
            var resource = resources[Text(assignment, "resourceId")];
            var work = Text(assignment, "kind") == "work";
            var cost = Number(assignment, work ? "workHours" : "quantity") *
                Number(resource, work ? "hourlyRate" : "unitRate");
            (work ? labor : materials)[Text(assignment, "taskId")] += cost;
        }
        // Reverse hierarchy order rolls each child into its parent exactly once.
        foreach (var (task, _) in ordered.AsEnumerable().Reverse())
        {
            if (task.GetProperty("parentId").ValueKind == JsonValueKind.Null) continue;
            var parent = Text(task, "parentId");
            labor[parent] += labor[Text(task, "id")];
            materials[parent] += materials[Text(task, "id")];
        }

        var currency = Text(root.GetProperty("currency"), "code");
        var precision = (int)root.GetProperty("currency").GetProperty("decimalPlaces").GetDecimal();
        string Money(decimal value) => currency + " " +
            decimal.Round(value, precision, MidpointRounding.AwayFromZero).ToString($"F{precision}", CultureInfo.InvariantCulture);
        var totalLabor = roots.Sum(t => labor[Text(t, "id")]);
        var totalMaterials = roots.Sum(t => materials[Text(t, "id")]);
        var html = new StringBuilder("""
            <!doctype html>
            <html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'sha256-
            """);
        html.Append(PreviewBranding.ScriptHash).Append("""
            '; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
            <title>JC's Schedule Lab — Schedule review preview</title>
            <style>
            body{font:16px/1.5 system-ui,sans-serif;margin:auto;padding:2rem;max-width:100rem;color:#182536;background:#f5f7fa;overflow-wrap:anywhere}
            h1,h2{line-height:1.2}h2{margin-top:2rem}.notice{background:#fff3cd;padding:1rem;border-left:5px solid #946200}
            .table{overflow-x:auto}table{border-collapse:collapse;width:100%;background:white}th,td{text-align:left;padding:.6rem;border:1px solid #ccd4dd;vertical-align:top}
            caption{text-align:left;padding:.5rem 0;font-weight:bold}th{background:#e7edf5}code{white-space:pre-wrap;overflow-wrap:anywhere}.summary{font-weight:bold}
            .brand{padding:clamp(1.2rem,4vw,3rem);border-radius:1.5rem;color:#fff;background:linear-gradient(120deg,#201339,#3e246e 65%,#683028)}
            .eyebrow{font-size:.8rem;font-weight:800;letter-spacing:.14em}.brand-title{font-size:clamp(2rem,6vw,4.5rem);line-height:1.05;font-weight:900;margin:1rem 0}
            .hype{max-width:48rem;margin-top:2rem;padding:1.2rem;border:1px solid #b7a0de;border-radius:1rem;background:#24163d}
            #jc-quote{font-size:1.3rem;font-weight:700}.hype-controls{display:flex;flex-wrap:wrap;gap:.7rem}
            button{font:inherit;font-weight:700;min-height:44px;padding:.6rem 1rem;border:2px solid transparent;border-radius:.6rem;cursor:pointer;background:#ffcf77;color:#261630}
            button:focus-visible{outline:3px solid white;outline-offset:4px}button[aria-pressed=true]{background:#cfb4ff}button:disabled{opacity:.7;cursor:not-allowed}
            .hint{font-size:.85rem;color:#e0d5ef}.project-label{color:#603c8f;margin-top:2.5rem}footer{margin-top:3rem;padding-top:1.5rem;border-top:2px solid #d5c7e9}
            @media print{.brand{background:white;color:#182536;border:1px solid #ccc}.hype{display:none}body{padding:0}.table{overflow:visible}}
            </style></head><body>
            """);
        html.Append(PreviewBranding.Header).Append("<h1>").Append(E(Text(root, "name"))).Append("</h1>")
            .Append("<p class=\"notice\"><strong>Review preview only — not a Microsoft Project schedule.</strong> ")
            .Append("No dates, critical path, resource leveling, Gantt chart or native MPP have been calculated. ")
            .Append("Costs below are input-based estimates, not Project-verified costs. Missing assignments are not priced.</p>")
            .Append("<p>Requested project start: ").Append(E(Text(root, "startDate")))
            .Append(" · Project calendar: ").Append(E(Text(root, "calendarId"))).Append("</p>")
            .Append("<h2>Estimated assignment costs</h2><p>Labor: <strong>").Append(Money(totalLabor))
            .Append("</strong> · Materials: <strong>").Append(Money(totalMaterials))
            .Append("</strong> · Total: <strong>").Append(Money(totalLabor + totalMaterials)).Append("</strong></p>")
            .Append("<p>Labor = assigned work hours × hourly rate (allocation units are not multiplied again). ")
            .Append("Materials = quantity × unit rate. Summary rows roll up descendants; the project total counts each assignment once. ")
            .Append("No fixed costs, taxes or overtime are modeled in v1. Display values round half away from zero to the currency precision; ")
            .Append("totals use unrounded amounts, so displayed lines may not sum exactly.</p>")
            .Append("<h2>Task hierarchy</h2><p>Everybody has a job. JC has the vision.</p><div class=\"table\"><table><caption>Input durations; dates remain uncalculated</caption>")
            .Append("<thead><tr><th scope=\"col\">Task / WBS</th><th scope=\"col\">Kind</th><th scope=\"col\">Input duration</th>")
            .Append("<th scope=\"col\">Calendar</th><th scope=\"col\">Labor estimate</th><th scope=\"col\">Materials estimate</th><th scope=\"col\">Total estimate</th></tr></thead><tbody>");
        foreach (var (task, depth) in ordered)
        {
            var id = Text(task, "id");
            var kind = Text(task, "kind");
            var duration = kind == "task"
                ? Text(task.GetProperty("duration"), "value") + " " + Text(task.GetProperty("duration"), "unit")
                : kind == "milestone" ? "0 (milestone)" : "Not calculated";
            html.Append(kind == "summary" ? "<tr class=\"summary\">" : "<tr>")
                .Append("<td><code>").Append(new string('·', depth)).Append(depth > 0 ? " " : "")
                .Append(E(id)).Append("</code> — ").Append(E(Text(task, "name")));
            if (task.TryGetProperty("wbsCode", out var wbs)) html.Append(" (WBS ").Append(E(wbs.GetString()!)).Append(')');
            html.Append("</td><td>").Append(E(kind)).Append("</td><td>").Append(E(duration))
                .Append("</td><td>").Append(E(Text(task, "calendarId"))).Append("</td><td>")
                .Append(Money(labor[id])).Append("</td><td>").Append(Money(materials[id]))
                .Append("</td><td>").Append(Money(labor[id] + materials[id])).Append("</td></tr>");
        }
        html.Append("</tbody></table></div><h2>Dependencies</h2><p>Even legends have prerequisites.</p><ul>");
        foreach (var link in root.GetProperty("dependencies").EnumerateArray())
            html.Append("<li>").Append(E(Label(byId[Text(link, "from")]))).Append(" → ")
                .Append(E(Label(byId[Text(link, "to")]))).Append(" · ").Append(E(Text(link, "type")))
                .Append(" · lag ").Append(link.GetProperty("lagMinutes").GetDecimal().ToString("0", CultureInfo.InvariantCulture)).Append(" minutes</li>");
        if (root.GetProperty("dependencies").GetArrayLength() == 0) html.Append("<li>No dependencies supplied.</li>");
        html.Append("</ul><h2>Assignments</h2><p>The crew, the gear, and the part where we pay for both.</p><div class=\"table\"><table><caption>Supplied quantities and rates only</caption>")
            .Append("<thead><tr><th scope=\"col\">Task</th><th scope=\"col\">Resource</th><th scope=\"col\">Kind</th>")
            .Append("<th scope=\"col\">Input</th><th scope=\"col\">Rate</th><th scope=\"col\">Estimate</th></tr></thead><tbody>");
        foreach (var assignment in assignments)
        {
            var resource = resources[Text(assignment, "resourceId")];
            var work = Text(assignment, "kind") == "work";
            var quantity = Number(assignment, work ? "workHours" : "quantity");
            var rate = Number(resource, work ? "hourlyRate" : "unitRate");
            var input = work ? $"{Text(assignment, "workHours")} hours; allocation {Text(assignment, "units")}"
                : $"{Text(assignment, "quantity")} {Text(resource, "unitLabel")}";
            html.Append("<tr><td>").Append(E(Label(byId[Text(assignment, "taskId")]))).Append("</td><td>")
                .Append(E(Label(resource))).Append("</td><td>").Append(E(Text(assignment, "kind")))
                .Append("</td><td>").Append(E(input)).Append("</td><td>").Append(Money(rate))
                .Append(work ? " / hour" : " / " + E(Text(resource, "unitLabel")))
                .Append("</td><td>").Append(Money(quantity * rate)).Append("</td></tr>");
        }
        html.Append("</tbody></table></div>");
        if (assignments.Length == 0) html.Append("<p>No assignments supplied; zero estimates do not mean no cost.</p>");
        html.Append("<h2>Calendars</h2><p>JC is cool seven days a week. The working calendar may disagree.</p><ul>");
        foreach (var calendar in root.GetProperty("calendars").EnumerateArray())
            html.Append("<li>").Append(E(Label(calendar))).Append(" · ")
                .Append(calendar.GetProperty("exceptions").GetArrayLength()).Append(" date exceptions supplied. ")
                .Append("Working-time scheduling is not simulated.</li>");
        html.Append("</ul><h2>Assumptions to review</h2><p>“JC is the man” is settled. These still need your review.</p><ul>");
        foreach (var assumption in validation.Assumptions) html.Append("<li>").Append(E(assumption)).Append("</li>");
        if (validation.Assumptions.Count == 0) html.Append("<li>No assumptions supplied; confirm inputs before generation.</li>");
        html.Append("</ul>").Append(PreviewBranding.Footer)
            .Append("<script>").Append(PreviewBranding.Script).Append("</script></body></html>");
        return new(validation, html.ToString());
    }

    private static string Text(JsonElement item, string key) => item.GetProperty(key).GetString()!;
    private static decimal Number(JsonElement item, string key) =>
        decimal.Parse(Text(item, key), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    private static string Label(JsonElement item) => Text(item, "id") + " — " + Text(item, "name");
    private static string E(string value) => WebUtility.HtmlEncode(value);
}
