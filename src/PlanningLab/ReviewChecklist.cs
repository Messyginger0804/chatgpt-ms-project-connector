using System.Globalization;
using System.Text.Json;

namespace PlanningLab;

public sealed record ReviewItem(string Code, string Path, string Message);
public sealed record Estimate(decimal Labor, decimal Materials, decimal Total, string Currency,
    string LaborDisplay, string MaterialsDisplay, string TotalDisplay);
public sealed record ReviewDetails(Estimate Estimate, IReadOnlyList<ReviewItem> Items);

public static class ReviewChecklist
{
    // Called only after the shared schema and semantic validator accepts input.
    public static ReviewDetails Build(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var items = new List<ReviewItem>
        {
            new("project_pending", "", "Microsoft Project has not calculated dates, costs, critical path or resource leveling."),
            new("assumptions_review", "/assumptions", "Confirm the supplied assumptions and requested start date with the owner."),
            new("calendars_review", "/calendars", "Confirm work weeks, holidays and date exceptions; this lab does not calculate calendar effects.")
        };
        var assignments = root.GetProperty("assignments").EnumerateArray().ToArray();
        var resources = root.GetProperty("resources").EnumerateArray().ToDictionary(r => r.GetProperty("id").GetString()!);
        var assigned = assignments.Select(a => a.GetProperty("taskId").GetString()!).ToHashSet();
        var linked = root.GetProperty("dependencies").EnumerateArray()
            .SelectMany(d => new[] { d.GetProperty("from").GetString()!, d.GetProperty("to").GetString()! }).ToHashSet();
        decimal labor = 0, materials = 0;
        foreach (var a in assignments)
        {
            var work = a.GetProperty("kind").GetString() == "work";
            var r = resources[a.GetProperty("resourceId").GetString()!];
            var quantity = decimal.Parse(a.GetProperty(work ? "workHours" : "quantity").GetString()!, CultureInfo.InvariantCulture);
            var rate = decimal.Parse(r.GetProperty(work ? "hourlyRate" : "unitRate").GetString()!, CultureInfo.InvariantCulture);
            if (work) labor += quantity * rate;
            else materials += quantity * rate;
        }
        foreach (var (task, index) in root.GetProperty("tasks").EnumerateArray().Select((t, i) => (t, i)))
        {
            if (task.GetProperty("kind").GetString() == "summary") continue;
            var id = task.GetProperty("id").GetString()!;
            if (task.GetProperty("kind").GetString() == "task" && !assigned.Contains(id))
                items.Add(new("unassigned_task", $"/tasks/{index}", $"{id}: no assignments supplied; this task is not priced."));
            if (!linked.Contains(id))
                items.Add(new("unlinked_task", $"/tasks/{index}", $"{id}: no dependency links supplied; confirm that it should stand alone."));
        }
        var currency = root.GetProperty("currency");
        var code = currency.GetProperty("code").GetString()!;
        var precision = (int)currency.GetProperty("decimalPlaces").GetDecimal();
        string Display(decimal value) => code + " " + decimal.Round(value, precision, MidpointRounding.AwayFromZero)
            .ToString($"F{precision}", CultureInfo.InvariantCulture);
        return new(new(labor, materials, labor + materials, code, Display(labor), Display(materials), Display(labor + materials)), items);
    }
}
