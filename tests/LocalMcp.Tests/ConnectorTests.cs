using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using LocalMcp;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

public sealed class ConnectorTests : IAsyncLifetime
{
    private readonly CancellationTokenSource deadline = new(TimeSpan.FromSeconds(30));
    private readonly ConcurrentQueue<string> stderr = new();
    private McpClient client = null!;

    public async Task InitializeAsync()
    {
        var transport = new StdioClientTransport(new()
        {
            Command = "dotnet", Arguments = [typeof(ConnectorTools).Assembly.Location, "--stdio"],
            InheritEnvironmentVariables = false,
            EnvironmentVariables = StdioClientTransportOptions.GetDefaultEnvironmentVariables(),
            StandardErrorLines = stderr.Enqueue
        });
        client = await McpClient.CreateAsync(transport, new McpClientOptions { ProtocolVersion = "2025-11-25" },
            cancellationToken: deadline.Token);
    }

    public async Task DisposeAsync()
    {
        if (client != null) await client.DisposeAsync();
        deadline.Dispose();
    }

    private ValueTask<CallToolResult> Validate(string json) => client.CallToolAsync("validate_schedule",
        new Dictionary<string, object?> { ["scheduleJson"] = json }, cancellationToken: deadline.Token);

    [Fact]
    public async Task DiscoveryAdvertisesOnlyReadOnlyDevelopmentCapabilities()
    {
        Assert.Equal("ims-local-development", client.ServerInfo?.Name);
        Assert.Contains("No Project automation", client.ServerInstructions);
        var tools = await client.ListToolsAsync(cancellationToken: deadline.Token);
        Assert.Equal(new[] { "get_test_artifact", "validate_schedule" }, tools.Select(t => t.Name).Order().ToArray());
        foreach (var tool in tools)
        {
            Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
            Assert.False(tool.ProtocolTool.Annotations?.DestructiveHint);
            Assert.False(tool.ProtocolTool.Annotations?.OpenWorldHint);
            Assert.True(tool.ProtocolTool.Annotations?.IdempotentHint);
            Assert.NotNull(tool.ProtocolTool.OutputSchema);
        }
        var validation = tools.Single(t => t.Name == "validate_schedule").ProtocolTool;
        Assert.Equal("string", validation.InputSchema.GetProperty("properties").GetProperty("scheduleJson").GetProperty("type").GetString());
    }

    [Fact]
    public async Task AllFixturesValidateThroughRealMcpAndMatchAdvertisedOutputSchema()
    {
        var tools = await client.ListToolsAsync(cancellationToken: deadline.Token);
        var schema = JsonSchema.Build(tools.Single(t => t.Name == "validate_schedule").ProtocolTool.OutputSchema!.Value);
        foreach (var path in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "fixtures"), "*.json"))
        {
            var result = await Validate(await File.ReadAllTextAsync(path));
            Assert.False(result.IsError);
            var structured = result.StructuredContent!.Value;
            Assert.True(structured.GetProperty("isValid").GetBoolean());
            Assert.Equal(0, structured.GetProperty("errors").GetArrayLength());
            Assert.NotEmpty(structured.GetProperty("assumptions").EnumerateArray());
            Assert.True(schema.Evaluate(structured).IsValid);
            Assert.Equal(structured.GetRawText(), Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
        }
    }

    [Theory]
    [InlineData("{", "invalid_json")]
    [InlineData("{}", "schema.required")]
    [InlineData("file:///etc/passwd", "invalid_json")]
    public async Task InvalidSchedulesReturnStructuredToolErrors(string input, string code)
    {
        var result = await Validate(input);
        Assert.True(result.IsError);
        var report = result.StructuredContent!.Value;
        Assert.False(report.GetProperty("isValid").GetBoolean());
        Assert.Contains(report.GetProperty("errors").EnumerateArray(), e => e.GetProperty("code").GetString() == code);
    }

    [Fact]
    public async Task SemanticErrorsSurviveProtocolBoundaryWithoutLoggingScheduleText()
    {
        var input = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures/basic.json")))!;
        input["name"] = "PRIVATE_TEST_SENTINEL_DO_NOT_LOG";
        input["tasks"]![1]!["parentId"] = "missing";
        var result = await Validate(input.ToJsonString());
        Assert.True(result.IsError);
        Assert.Contains(result.StructuredContent!.Value.GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("path").GetString() == "/tasks/1/parentId" && e.GetProperty("code").GetString() == "missing_reference");
        Assert.DoesNotContain(stderr, line => line.Contains("PRIVATE_TEST_SENTINEL_DO_NOT_LOG", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OversizedPayloadIsRejectedAndSessionStillWorks()
    {
        var result = await Validate(new string('x', ScheduleValidation.ScheduleValidator.MaximumBytes + 1));
        Assert.True(result.IsError);
        Assert.Contains(result.StructuredContent!.Value.GetProperty("errors").EnumerateArray(),
            e => e.GetProperty("code").GetString() == "input_limit");
        Assert.False((await client.CallToolAsync("get_test_artifact", cancellationToken: deadline.Token)).IsError);
    }

    [Fact]
    public async Task ArtifactToolAndDirectResourceAgreeAndHashesMatch()
    {
        var listed = await client.ListResourcesAsync(cancellationToken: deadline.Token);
        Assert.Equal(TestArtifact.Uri, Assert.Single(listed).Uri);
        var result = await client.CallToolAsync("get_test_artifact", cancellationToken: deadline.Token);
        Assert.False(result.IsError);
        var embedded = Assert.IsType<TextResourceContents>(Assert.Single(result.Content.OfType<EmbeddedResourceBlock>()).Resource);
        var direct = Assert.IsType<TextResourceContents>(Assert.Single(
            (await client.ReadResourceAsync(TestArtifact.Uri, cancellationToken: deadline.Token)).Contents));
        Assert.Equal(TestArtifact.Text, direct.Text);
        Assert.Equal(direct.Text, embedded.Text);
        var metadata = result.StructuredContent!.Value;
        var bytes = Encoding.UTF8.GetBytes(direct.Text);
        Assert.Equal("connector-test.txt", metadata.GetProperty("filename").GetString());
        Assert.Equal("text/plain", metadata.GetProperty("mimeType").GetString());
        Assert.Equal(bytes.Length, metadata.GetProperty("byteSize").GetInt32());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), metadata.GetProperty("sha256").GetString());
        Assert.True(metadata.GetProperty("isTestArtifact").GetBoolean());
        Assert.False(metadata.GetProperty("nativeMppGenerated").GetBoolean());
        var tools = await client.ListToolsAsync(cancellationToken: deadline.Token);
        var schema = JsonSchema.Build(tools.Single(t => t.Name == "get_test_artifact").ProtocolTool.OutputSchema!.Value);
        Assert.True(schema.Evaluate(metadata).IsValid);
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://example.invalid/private")]
    [InlineData("ims-test://artifact/../private.txt")]
    public async Task ArbitraryResourceUrisAreRejected(string uri) =>
        await Assert.ThrowsAnyAsync<McpException>(() => client.ReadResourceAsync(uri, cancellationToken: deadline.Token).AsTask());

    [Fact]
    public async Task GenerationIsNotExposed() =>
        await Assert.ThrowsAnyAsync<McpException>(() => client.CallToolAsync("generate_mpp", cancellationToken: deadline.Token).AsTask());

    [Fact]
    public async Task MissingArgumentFailsWithoutBreakingTheSession()
    {
        var result = await client.CallToolAsync("validate_schedule", cancellationToken: deadline.Token);
        Assert.True(result.IsError);
        Assert.False((await client.CallToolAsync("get_test_artifact", cancellationToken: deadline.Token)).IsError);
    }

    [Fact]
    public async Task ConcurrentRequestsStayIndependent()
    {
        var fixture = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures/basic.json"));
        await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
        {
            var result = await Validate(i % 2 == 0 ? fixture : "{}");
            Assert.Equal(i % 2 != 0, result.IsError);
        }));
    }

    [Theory]
    [InlineData("get_test_artifact")]
    [InlineData("validate_schedule")]
    public async Task ExtraPathArgumentsAreRejected(string tool)
    {
        var arguments = new Dictionary<string, object?> { ["path"] = "/etc/passwd" };
        if (tool == "validate_schedule") arguments["scheduleJson"] = "{}";
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: deadline.Token);
        Assert.True(result.IsError);
        Assert.Contains(result.Content.OfType<TextContentBlock>(), block => block.Text.Contains("Unsupported tool argument", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(42)]
    public async Task NullOrNonStringScheduleIsRejected(object? value)
    {
        var result = await client.CallToolAsync("validate_schedule",
            new Dictionary<string, object?> { ["scheduleJson"] = value }, cancellationToken: deadline.Token);
        Assert.True(result.IsError);
    }

    [Fact]
    public async Task DemoSavesVerifiedArtifactAndRefusesOverwrite()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "demo-results", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var schedule = Path.Combine(AppContext.BaseDirectory, "fixtures/labor-materials.json");
            Assert.Equal(0, await ConnectorDemo.RunAsync(schedule, directory));
            var output = Path.Combine(directory, TestArtifact.Filename);
            Assert.Equal(TestArtifact.Text, await File.ReadAllTextAsync(output));
            Assert.Equal(2, await ConnectorDemo.RunAsync(schedule, directory));
            Assert.Equal(TestArtifact.Text, await File.ReadAllTextAsync(output));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task DemoDoesNotCreateAnArtifactForInvalidInput()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "demo-results", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var input = Path.Combine(directory, "invalid.json");
            var output = Path.Combine(directory, "output");
            await File.WriteAllTextAsync(input, "{}");
            Assert.Equal(1, await ConnectorDemo.RunAsync(input, output));
            Assert.False(Directory.Exists(output));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task EmptyOutputDirectoryIsRejectedBeforeInputOrClientStartup()
    {
        var missing = Path.Combine(AppContext.BaseDirectory, "demo-results", Guid.NewGuid().ToString("N"), "missing.json");
        var schedule = Path.Combine(AppContext.BaseDirectory, "fixtures/labor-materials.json");
        Assert.Equal(2, await ConnectorDemo.RunAsync(missing, string.Empty));
        Assert.Equal(2, await ConnectorDemo.RunAsync(schedule, string.Empty));
    }

    [Fact]
    public async Task UnsupportedModeExitsWithoutStartingAServer()
    {
        using var process = Process.Start(new ProcessStartInfo("dotnet")
        {
            ArgumentList = { typeof(ConnectorTools).Assembly.Location, "--http" },
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
        })!;
        var stdout = process.StandardOutput.ReadToEndAsync(deadline.Token);
        var error = process.StandardError.ReadToEndAsync(deadline.Token);
        await process.WaitForExitAsync(deadline.Token);
        Assert.Equal(2, process.ExitCode);
        Assert.Empty(await stdout);
        Assert.Contains("Usage:", await error);
    }
}
