using System.Text.Json.Nodes;
using ScheduleValidation;
using Xunit;

public sealed class ValidationTests
{
    private static JsonNode Fixture(string name = "labor-materials") =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", $"{name}.json")))!;

    [Fact]
    public void AllFixturesPassAndRetainAssumptions()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fixtures"), "*.json"))
        {
            var report = ScheduleValidator.Validate(File.ReadAllText(file));
            Assert.True(report.IsValid, $"{file}: {string.Join("; ", report.Errors)}");
            Assert.NotEmpty(report.Assumptions);
        }
    }

    [Theory]
    [InlineData("parent", "missing_reference", "/tasks/1/parentId")]
    [InlineData("taskCalendar", "missing_reference", "/tasks/1/calendarId")]
    [InlineData("rootCalendar", "missing_reference", "/calendarId")]
    [InlineData("resourceCalendar", "missing_reference", "/resources/0/calendarId")]
    [InlineData("dependency", "missing_reference", "/dependencies/0/from")]
    [InlineData("assignmentTask", "missing_reference", "/assignments/0/taskId")]
    [InlineData("assignmentResource", "missing_reference", "/assignments/0/resourceId")]
    [InlineData("parentKind", "invalid_parent", "/tasks/1/parentId")]
    [InlineData("hierarchyCycle", "hierarchy_cycle", "/tasks")]
    [InlineData("dependencyCycle", "dependency_cycle", "/dependencies")]
    [InlineData("selfLink", "self_dependency", "/dependencies/0/to")]
    [InlineData("duplicateLink", "duplicate_dependency", "/dependencies/1")]
    [InlineData("summaryLink", "summary_dependency", "/dependencies/0/from")]
    [InlineData("duplicateTask", "duplicate_id", "/tasks/3/id")]
    [InlineData("duplicateCalendar", "duplicate_id", "/calendars/1/id")]
    [InlineData("duplicateResource", "duplicate_id", "/resources/2/id")]
    [InlineData("duplicateAssignment", "duplicate_assignment", "/assignments/2")]
    [InlineData("summaryAssignment", "assignment_target", "/assignments/0/taskId")]
    [InlineData("milestoneAssignment", "assignment_target", "/assignments/0/taskId")]
    [InlineData("assignmentKind", "assignment_kind", "/assignments/0/kind")]
    [InlineData("zeroWork", "positive_quantity", "/assignments/0/workHours")]
    [InlineData("zeroMaterial", "positive_quantity", "/assignments/1/quantity")]
    [InlineData("zeroUnits", "allocation_range", "/assignments/0/units")]
    [InlineData("excessUnits", "allocation_range", "/assignments/0/units")]
    [InlineData("zeroDuration", "positive_quantity", "/tasks/1/duration/value")]
    [InlineData("fixedWork", "fixed_work", "/tasks/1/effortDriven")]
    [InlineData("missingWork", "missing_work", "/tasks/1/taskType")]
    [InlineData("moneyPrecision", "money_precision", "/resources/0/hourlyRate")]
    [InlineData("duplicateDay", "duplicate_day", "/calendars/0/week/1/day")]
    [InlineData("overlap", "invalid_interval", "/calendars/0/week/0/intervals/1")]
    [InlineData("reverseInterval", "invalid_interval", "/calendars/0/week/0/intervals/0")]
    [InlineData("duplicateDate", "duplicate_date", "/calendars/0/exceptions/1/date")]
    [InlineData("emptySummary", "empty_summary", "/tasks/0")]
    [InlineData("negativeWork", "schema.pattern", "/assignments/0/workHours")]
    [InlineData("negativeMaterial", "schema.pattern", "/assignments/1/quantity")]
    [InlineData("badUnit", "schema.enum", "/tasks/1/duration/unit")]
    [InlineData("badDate", "schema.format", "/startDate")]
    [InlineData("newlineDecimal", "schema.pattern", "/assignments/0/workHours")]
    [InlineData("duplicateWbs", "duplicate_wbs", "/tasks/1/wbsCode")]
    [InlineData("conversion", "calendar_conversion", "/calendars/1/minutesPerDay")]
    [InlineData("emptyWeek", "nonworking_calendar", "/calendars/0/week")]
    [InlineData("exceptionInterval", "invalid_interval", "/calendars/0/exceptions/0/intervals/0")]
    public void InvalidInputsReturnFieldSpecificErrors(string scenario, string code, string path)
    {
        var s = Fixture();
        switch (scenario)
        {
            case "parent": s["tasks"]![1]!["parentId"] = "missing"; break;
            case "taskCalendar": s["tasks"]![1]!["calendarId"] = "missing"; break;
            case "rootCalendar": s["calendarId"] = "missing"; break;
            case "resourceCalendar": s["resources"]![0]!["calendarId"] = "missing"; break;
            case "dependency": s["dependencies"]![0]!["from"] = "missing"; break;
            case "assignmentTask": s["assignments"]![0]!["taskId"] = "missing"; break;
            case "assignmentResource": s["assignments"]![0]!["resourceId"] = "missing"; break;
            case "parentKind": s["tasks"]![1]!["parentId"] = "complete"; break;
            case "hierarchyCycle": s["tasks"]![0]!["parentId"] = "installation"; break;
            case "dependencyCycle": s["dependencies"]!.AsArray().Add(JsonNode.Parse("""{"from":"complete","to":"install","type":"SS","lagMinutes":0}""")); break;
            case "selfLink": s["dependencies"]![0]!["to"] = "install"; break;
            case "duplicateLink": s["dependencies"]!.AsArray().Add(s["dependencies"]![0]!.DeepClone()); break;
            case "summaryLink": s["dependencies"]![0]!["from"] = "installation"; break;
            case "duplicateTask": s["tasks"]!.AsArray().Add(s["tasks"]![1]!.DeepClone()); break;
            case "duplicateCalendar": s["calendars"]!.AsArray().Add(s["calendars"]![0]!.DeepClone()); break;
            case "duplicateResource": s["resources"]!.AsArray().Add(s["resources"]![0]!.DeepClone()); break;
            case "duplicateAssignment": s["assignments"]!.AsArray().Add(s["assignments"]![0]!.DeepClone()); break;
            case "summaryAssignment": s["assignments"]![0]!["taskId"] = "installation"; break;
            case "milestoneAssignment": s["assignments"]![0]!["taskId"] = "complete"; break;
            case "assignmentKind": s["assignments"]![0]!["resourceId"] = "panels"; break;
            case "zeroWork": s["assignments"]![0]!["workHours"] = "0"; break;
            case "zeroMaterial": s["assignments"]![1]!["quantity"] = "0"; break;
            case "zeroUnits": s["assignments"]![0]!["units"] = "0"; break;
            case "excessUnits": s["assignments"]![0]!["units"] = "1.1"; break;
            case "zeroDuration": s["tasks"]![1]!["duration"]!["value"] = "0"; break;
            case "fixedWork": s["tasks"]![1]!["effortDriven"] = false; break;
            case "missingWork": s["assignments"]!.AsArray().RemoveAt(0); break;
            case "moneyPrecision": s["resources"]![0]!["hourlyRate"] = "50.001"; break;
            case "duplicateDay": s["calendars"]![0]!["week"]![1]!["day"] = 1; break;
            case "overlap": s["calendars"]![0]!["week"]![0]!["intervals"]!.AsArray().Add(new JsonArray(600, 700)); break;
            case "reverseInterval": s["calendars"]![0]!["week"]![0]!["intervals"]![0] = new JsonArray(900, 800); break;
            case "duplicateDate":
                s["calendars"]![0]!["exceptions"] = JsonNode.Parse("""[{"date":"2027-01-05","intervals":[]},{"date":"2027-01-05","intervals":[]}]"""); break;
            case "emptySummary":
                s["tasks"]![1]!["parentId"] = null;
                s["tasks"]![2]!["parentId"] = null; break;
            case "negativeWork": s["assignments"]![0]!["workHours"] = "-1"; break;
            case "negativeMaterial": s["assignments"]![1]!["quantity"] = "-1"; break;
            case "badUnit": s["tasks"]![1]!["duration"]!["unit"] = "months"; break;
            case "badDate": s["startDate"] = "2027-02-30"; break;
            case "newlineDecimal": s["assignments"]![0]!["workHours"] = "10\n"; break;
            case "duplicateWbs":
                s["tasks"]![0]!["wbsCode"] = "1";
                s["tasks"]![1]!["wbsCode"] = "1"; break;
            case "conversion":
                var other = s["calendars"]![0]!.DeepClone();
                other["id"] = "other";
                other["minutesPerDay"] = 420;
                s["calendars"]!.AsArray().Add(other); break;
            case "emptyWeek":
                foreach (var day in s["calendars"]![0]!["week"]!.AsArray()) day!["intervals"] = new JsonArray();
                break;
            case "exceptionInterval":
                s["calendars"]![0]!["exceptions"] = JsonNode.Parse("""[{"date":"2027-01-05","intervals":[[720,540]]}]"""); break;
            default: throw new ArgumentException("Unknown test scenario.");
        }
        var report = ScheduleValidator.Validate(s.ToJsonString());
        Assert.False(report.IsValid);
        Assert.Contains(report.Errors, error => error.Code == code && error.Path == path);
    }

    [Fact]
    public void IntegralZeroFractionNumberEncodingsReturnReportsInsteadOfThrowing()
    {
        // Raw JSON lexemes are preserved by textual replacement because JsonNode
        // serialization would normalize 480.0 to 480 and 2.4e3 to 2400.
        var json = Fixture().ToJsonString()
            .Replace("\"minutesPerDay\":480", "\"minutesPerDay\":480.0")
            .Replace("\"minutesPerWeek\":2400", "\"minutesPerWeek\":2.4e3")
            .Replace("\"decimalPlaces\":2", "\"decimalPlaces\":2e0")
            .Replace("[[540,1020]]", "[[540.0,1020.0]]")
            .Replace("\"day\":1,", "\"day\":1.0,");
        Assert.Contains("\"minutesPerDay\":480.0", json);
        Assert.Contains("\"minutesPerWeek\":2.4e3", json);
        Assert.Contains("\"decimalPlaces\":2e0", json);
        Assert.Contains("[[540.0,1020.0]]", json);
        Assert.Contains("\"day\":1.0,", json);
        var report = ScheduleValidator.Validate(json);
        Assert.True(report.IsValid, string.Join("; ", report.Errors));
        Assert.NotEmpty(report.Assumptions);
    }

    [Theory]
    [InlineData("minutesPerDay", 480.5, "schema.type", "/calendars/0/minutesPerDay")]
    [InlineData("minutesPerDay", 2000, "schema.maximum", "/calendars/0/minutesPerDay")]
    [InlineData("minutesPerWeek", 2400.5, "schema.type", "/calendars/0/minutesPerWeek")]
    [InlineData("decimalPlaces", 2.5, "schema.type", "/currency/decimalPlaces")]
    [InlineData("day", 1.5, "schema.type", "/calendars/0/week/0/day")]
    [InlineData("intervalStart", 540.5, "schema.type", "/calendars/0/week/0/intervals/0/0")]
    [InlineData("intervalEnd", 1020.5, "schema.type", "/calendars/0/week/0/intervals/0/1")]
    public void FractionalAndOutOfRangeNumbersStillReturnFieldSpecificSchemaErrors(string key, double value, string code, string path)
    {
        var s = Fixture();
        switch (key)
        {
            case "decimalPlaces": s["currency"]![key] = value; break;
            case "day": s["calendars"]![0]!["week"]![0]!["day"] = value; break;
            case "intervalStart": s["calendars"]![0]!["week"]![0]!["intervals"]![0]![0] = value; break;
            case "intervalEnd": s["calendars"]![0]!["week"]![0]!["intervals"]![0]![1] = value; break;
            default: s["calendars"]![0]![key] = value; break;
        }
        var report = ScheduleValidator.Validate(s.ToJsonString());
        Assert.False(report.IsValid);
        Assert.Contains(report.Errors, error => error.Code == code && error.Path == path);
    }

    [Fact]
    public void SignedLagSplitShiftAndAllRelationshipTypesAreSupported()
    {
        foreach (var type in new[] { "FS", "SS", "FF", "SF" })
        {
            var s = Fixture();
            s["dependencies"]![0]!["type"] = type;
            s["dependencies"]![0]!["lagMinutes"] = -60;
            s["calendars"]![0]!["week"]![0]!["intervals"] = new JsonArray(new JsonArray(540, 720), new JsonArray(780, 1080));
            s["calendars"]![0]!["exceptions"] = JsonNode.Parse("""[{"date":"2027-01-05","intervals":[]}]""");
            Assert.True(ScheduleValidator.Validate(s.ToJsonString()).IsValid);
        }
    }

    [Theory]
    [InlineData("{", "invalid_json")]
    [InlineData("null", "schema.type")]
    [InlineData("""{"name":"first","name":"second"}""", "duplicate_property")]
    public void MalformedInputsFailWithoutCrashing(string json, string code) =>
        Assert.Contains(ScheduleValidator.Validate(json).Errors, error => error.Code == code);

    [Fact]
    public void OversizedAndDeepInputsFail()
    {
        Assert.Contains(ScheduleValidator.Validate(new string(' ', ScheduleValidator.MaximumBytes + 1)).Errors, e => e.Code == "input_limit");
        Assert.Contains(ScheduleValidator.Validate(new string('[', 33) + "0" + new string(']', 33)).Errors, e => e.Code == "invalid_json");
    }

    [Fact]
    public void IndependentRequestsDoNotShareErrorsOrAssumptions()
    {
        var valid = Fixture().ToJsonString();
        Parallel.For(0, 50, i =>
        {
            var report = ScheduleValidator.Validate(i % 2 == 0 ? valid : "{}");
            Assert.Equal(i % 2 == 0, report.IsValid);
            Assert.Equal(i % 2 == 0, report.Assumptions.Count > 0);
        });
    }

    [Fact]
    public void MaximumTaskChainIsValidatedWithoutRecursiveGraphTraversal()
    {
        var s = Fixture("basic");
        var template = s["tasks"]![1]!.DeepClone();
        template.AsObject().Remove("wbsCode");
        template["parentId"] = null;
        var tasks = new JsonArray();
        var links = new JsonArray();
        for (var i = 0; i < 1000; i++)
        {
            var task = template.DeepClone();
            task["id"] = $"task_{i}";
            tasks.Add(task);
            if (i > 0) links.Add(new JsonObject
            {
                ["from"] = $"task_{i - 1}", ["to"] = $"task_{i}", ["type"] = "FS", ["lagMinutes"] = 0
            });
        }
        s["tasks"] = tasks;
        s["dependencies"] = links;
        Assert.True(ScheduleValidator.Validate(s.ToJsonString()).IsValid);
        links.Add(new JsonObject { ["from"] = "task_999", ["to"] = "task_0", ["type"] = "FS", ["lagMinutes"] = 0 });
        Assert.Contains(ScheduleValidator.Validate(s.ToJsonString()).Errors, e => e.Code == "dependency_cycle");
    }
}
