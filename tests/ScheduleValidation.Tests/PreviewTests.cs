using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ScheduleValidation;
using Xunit;

public sealed class PreviewTests
{
    private static string FixturePath(string name = "labor-materials") =>
        Path.Combine(AppContext.BaseDirectory, "fixtures", $"{name}.json");
    private static JsonNode Fixture() => JsonNode.Parse(File.ReadAllText(FixturePath()))!;
    private static string Render(JsonNode input)
    {
        var result = SchedulePreview.Create(input.ToJsonString());
        Assert.True(result.Validation.IsValid, string.Join("; ", result.Validation.Errors));
        return Assert.IsType<string>(result.Html);
    }

    [Theory]
    [InlineData("basic")]
    [InlineData("labor-materials")]
    [InlineData("multi-phase")]
    public void AllFixturesProduceSelfContainedReviewPages(string name)
    {
        var result = SchedulePreview.Create(File.ReadAllText(FixturePath(name)));
        Assert.True(result.Validation.IsValid);
        var html = Assert.IsType<string>(result.Html);
        Assert.StartsWith("<!doctype html>", html);
        Assert.EndsWith("</html>", html);
        Assert.Contains("not a Microsoft Project schedule", html);
        Assert.Contains("default-src 'none'", html);
        Assert.Single(Regex.Matches(html, "<script>"));
        Assert.DoesNotContain("src=", html);
        Assert.DoesNotContain("href=", html);
        Assert.Contains("Assumptions to review", html);
    }

    [Fact]
    public void EstimatesUseWorkNotDurationOrAllocationAndDoNotDoubleCountSummaries()
    {
        var input = Fixture();
        input["tasks"]![1]!["duration"]!["value"] = "100";
        input["assignments"]![0]!["units"] = "0.5";
        var html = Render(input);
        Assert.Contains("Labor: <strong>USD 500.00</strong> · Materials: <strong>USD 75.00</strong> · Total: <strong>USD 575.00</strong>", html);
        Assert.Contains("10 hours; allocation 0.5", html);
        Assert.Contains("100 hours", html);
        Assert.Contains("3 panel", html);
        Assert.Contains("USD 50.00 / hour", html);
        Assert.Contains("USD 25.00 / panel", html);
    }

    [Fact]
    public void HierarchyUsesParentLinksEvenWhenParentsFollowChildren()
    {
        var input = Fixture();
        input["tasks"]![0]!["parentId"] = "root";
        var tasks = input["tasks"]!.AsArray();
        tasks.Add(JsonNode.Parse("""{"id":"root","name":"Root","kind":"summary","parentId":null,"calendarId":"standard"}"""));
        input["tasks"] = new JsonArray(tasks.Reverse().Select(t => t!.DeepClone()).ToArray());
        var html = Render(input);
        var root = html.IndexOf("<code>root</code>", StringComparison.Ordinal);
        var summary = html.IndexOf("<code>· installation</code>", StringComparison.Ordinal);
        var leaf = html.IndexOf("<code>·· install</code>", StringComparison.Ordinal);
        Assert.True(root >= 0 && summary > root && leaf > summary);
        Assert.Contains("Total: <strong>USD 575.00</strong>", html);
        Assert.Equal(3, html.Split("<td>USD 575.00</td>").Length - 1);
    }

    [Fact]
    public void EveryUserControlledTextIsEncodedRatherThanExecuted()
    {
        var input = Fixture();
        const string attack = "<img src=x onerror=\"alert(1)\"> & <script>alert(1)</script>";
        input["name"] = attack;
        input["tasks"]![1]!["name"] = attack;
        input["tasks"]![1]!["wbsCode"] = attack;
        input["resources"]![1]!["name"] = attack;
        input["resources"]![1]!["unitLabel"] = attack;
        input["calendars"]![0]!["name"] = attack;
        input["assumptions"]![0] = attack;
        var html = Render(input);
        Assert.DoesNotContain(attack, html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Single(Regex.Matches(html, "<script>"));
        Assert.Contains("&lt;img", html);
        Assert.Contains("&amp;", html);
    }

    [Fact]
    public void BrandingScriptIsHashAllowlistedAndNeverContainsScheduleText()
    {
        var input = Fixture();
        input["name"] = "PRIVATE-SCHEDULE-NAME";
        var html = Render(input);
        var script = Regex.Match(html, "<script>([\\s\\S]*?)</script>").Groups[1].Value;
        Assert.NotEmpty(script);
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
        Assert.Contains($"script-src 'sha256-{hash}'", html);
        Assert.DoesNotContain("PRIVATE-SCHEDULE-NAME", script);
        Assert.DoesNotContain("innerHTML", script);
        Assert.Contains("JC / SCHEDULE LAB", html);
        Assert.Contains("JC is the man", html);
        Assert.Contains("aria-pressed=\"false\"", html);
        Assert.Contains("Silent by default", html);
        Assert.Contains("voice.localService", script);
        Assert.Contains("document.hidden", script);
    }

    [Fact]
    public void EmittedBrandingScriptUsesLfForBrowserHashNormalization()
    {
        var html = Render(Fixture());
        var script = Regex.Match(html, "<script>([\\s\\S]*?)</script>").Groups[1].Value;
        Assert.Contains("\n", script);
        Assert.DoesNotContain("\r", script);
    }

    [Theory]
    [InlineData("hypeLines", "JC")]
    [InlineData("roastLines", "Dilt")]
    public void HypeAndRoastPoolsHaveTwelveDistinctPersonalizedLines(string pool, string name)
    {
        var html = Render(Fixture());
        var array = Regex.Match(html, $@"const {pool} = (\[[\s\S]*?\]);").Groups[1].Value;
        using var document = JsonDocument.Parse(array);
        var lines = document.RootElement.EnumerateArray().Select(line => line.GetString()!).ToArray();
        Assert.Equal(12, lines.Length);
        Assert.Equal(lines.Length, lines.Distinct().Count());
        Assert.All(lines, line => Assert.Contains(name, line));
        Assert.Contains("Roast Dilt</button>", html);
    }

    [Theory]
    [InlineData("{", "invalid_json")]
    [InlineData("{}", "schema.required")]
    public void InvalidInputHasNoPreview(string json, string code)
    {
        var result = SchedulePreview.Create(json);
        Assert.Null(result.Html);
        Assert.False(result.Validation.IsValid);
        Assert.Contains(result.Validation.Errors, e => e.Code == code);
    }

    [Fact]
    public void SemanticErrorsAndOversizedInputsHaveNoPreview()
    {
        var input = Fixture();
        input["tasks"]![1]!["parentId"] = "missing";
        var result = SchedulePreview.Create(input.ToJsonString());
        Assert.Null(result.Html);
        Assert.Contains(result.Validation.Errors, e => e.Code == "missing_reference");
        Assert.Null(SchedulePreview.Create(new string(' ', ScheduleValidator.MaximumBytes + 1)).Html);
    }

    [Fact]
    public void EmptyAssignmentsAreNotPresentedAsAFreeProject()
    {
        var result = SchedulePreview.Create(File.ReadAllText(FixturePath("basic")));
        Assert.Contains("zero estimates do not mean no cost", result.Html!);
        Assert.Contains("Missing assignments are not priced", result.Html!);
    }

    [Fact]
    public void CurrencyRoundingIsExplicitAndIndependentOfMachineCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var input = Fixture();
            input["resources"]![0]!["hourlyRate"] = "0.01";
            input["resources"]![1]!["unitRate"] = "0.01";
            input["assignments"]![0]!["workHours"] = "0.5";
            input["assignments"]![1]!["quantity"] = "0.5";
            var html = Render(input);
            Assert.Contains("Labor: <strong>USD 0.01</strong> · Materials: <strong>USD 0.01</strong> · Total: <strong>USD 0.01</strong>", html);
            Assert.Contains("totals use unrounded amounts", html);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void SchemaValidIntegralEncodingsRemainSupported()
    {
        var json = File.ReadAllText(FixturePath()).Replace("\"decimalPlaces\": 2", "\"decimalPlaces\": 2.0")
            .Replace("\"lagMinutes\": 0", "\"lagMinutes\": -3e1");
        var result = SchedulePreview.Create(json);
        Assert.True(result.Validation.IsValid);
        Assert.Contains("lag -30 minutes", result.Html!);
        Assert.Contains("USD 575.00", result.Html!);
    }

    [Fact]
    public async Task CliEmitsHtmlOnlyForValidInputAndPreservesValidatorMode()
    {
        var valid = await RunCli("--preview", FixturePath());
        Assert.Equal(0, valid.Exit);
        Assert.StartsWith("<!doctype html>", valid.Output);
        Assert.Empty(valid.Error);
        var invalid = Path.Combine(Path.GetTempPath(), $"schedule-preview-test-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(invalid, "{}");
            var rejected = await RunCli("--preview", invalid);
            Assert.Equal(1, rejected.Exit);
            Assert.Empty(rejected.Output);
            Assert.Contains("schema.required", rejected.Error);
        }
        finally { File.Delete(invalid); }
        var missing = await RunCli("--preview", invalid);
        Assert.Equal(2, missing.Exit);
        Assert.Empty(missing.Output);
        var original = await RunCli(FixturePath());
        Assert.Equal(0, original.Exit);
        Assert.Contains("\"isValid\": true", original.Output);
        var usage = await RunCli("--preview", FixturePath(), "extra");
        Assert.Equal(2, usage.Exit);
        Assert.Empty(usage.Output);
        var emptyPath = await RunCli("--preview", "");
        Assert.Equal(2, emptyPath.Exit);
        Assert.Empty(emptyPath.Output);
        Assert.Contains("must not be empty", emptyPath.Error);
    }

    private static async Task<(int Exit, string Output, string Error)> RunCli(params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(ScheduleValidator).Assembly.Location);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var error = process.StandardError.ReadToEndAsync(deadline.Token);
        try
        {
            await process.WaitForExitAsync(deadline.Token);
            return (process.ExitCode, await output, await error);
        }
        finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
    }
}
