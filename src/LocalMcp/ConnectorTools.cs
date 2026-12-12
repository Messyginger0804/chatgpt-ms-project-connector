using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ScheduleValidation;

namespace LocalMcp;

public sealed class ConnectorTools
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "validate_schedule", ReadOnly = true, Destructive = false,
        Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(ValidationReport))]
    [Description("Validate schedule v1 JSON using structural and semantic rules. Returns errors and unapproved assumptions. " +
        "Does not generate a file, calculate dates/costs, approve assumptions or execute Windows jobs.")]
    public static CallToolResult ValidateSchedule(
        [Description("Complete schedule encoded as a JSON string, at most 1 MiB UTF-8. Never a filename or URL.")] string scheduleJson,
        RequestContext<CallToolRequestParams> context)
    {
        RejectUnexpectedArguments(context, "scheduleJson");
        var report = ScheduleValidator.Validate(scheduleJson ?? "");
        var structured = JsonSerializer.SerializeToElement(report, JsonOptions);
        return new CallToolResult
        {
            IsError = !report.IsValid,
            StructuredContent = structured,
            Content = [new TextContentBlock { Text = structured.GetRawText() }]
        };
    }

    [McpServerTool(Name = "get_test_artifact", ReadOnly = true, Destructive = false,
        Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(TestArtifactMetadata))]
    [Description("Return a fixed harmless UTF-8 text test artifact with byte count and SHA-256. " +
        "The embedded MCP resource is not an HTTP download URL, a ChatGPT attachment or an MPP file. Takes no paths or URLs.")]
    public static CallToolResult GetTestArtifact(RequestContext<CallToolRequestParams> context)
    {
        RejectUnexpectedArguments(context, null);
        var metadata = JsonSerializer.SerializeToElement(TestArtifact.Metadata, JsonOptions);
        return new CallToolResult
        {
            IsError = false,
            StructuredContent = metadata,
            Content =
            [
                new TextContentBlock { Text = metadata.GetRawText() },
                new EmbeddedResourceBlock { Resource = ConnectorResources.ReadTestArtifact() }
            ]
        };
    }

    private static void RejectUnexpectedArguments(RequestContext<CallToolRequestParams> context, string? allowed)
    {
        if (context.Params.Arguments?.Keys.Any(key => key != allowed) == true)
            throw new McpException("Unsupported tool argument. Paths, URLs and commands are not accepted.");
    }
}
