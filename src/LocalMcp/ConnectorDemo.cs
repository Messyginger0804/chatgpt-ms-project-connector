using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ScheduleValidation;

namespace LocalMcp;

public static class ConnectorDemo
{
    public static async Task<int> RunAsync(string schedulePath, string outputDirectory)
    {
        if (string.IsNullOrEmpty(outputDirectory))
        {
            Console.Error.WriteLine("Output directory must not be empty.");
            return 2;
        }
        try
        {
            if (new FileInfo(schedulePath).Length > ScheduleValidator.MaximumBytes)
            {
                Console.Error.WriteLine("Schedule exceeds 1 MiB.");
                return 2;
            }
            var input = await File.ReadAllTextAsync(schedulePath);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var transport = new StdioClientTransport(new()
            {
                Name = "ims-local-demo",
                Command = "dotnet",
                Arguments = [typeof(ConnectorTools).Assembly.Location, "--stdio"],
                InheritEnvironmentVariables = false,
                EnvironmentVariables = StdioClientTransportOptions.GetDefaultEnvironmentVariables()
            });
            await using var client = await McpClient.CreateAsync(transport, cancellationToken: deadline.Token);
            var tools = await client.ListToolsAsync(cancellationToken: deadline.Token);
            Console.WriteLine($"Local MCP connected: {string.Join(", ", tools.Select(t => t.Name))}");
            var validation = await client.CallToolAsync("validate_schedule",
                new Dictionary<string, object?> { ["scheduleJson"] = input }, cancellationToken: deadline.Token);
            var report = validation.StructuredContent ?? throw new InvalidOperationException("Missing validation report.");
            Console.WriteLine(report.GetRawText());
            if (validation.IsError == true || !report.GetProperty("isValid").GetBoolean()) return 1;
            var artifact = await client.CallToolAsync("get_test_artifact", cancellationToken: deadline.Token);
            var metadata = artifact.StructuredContent ?? throw new InvalidOperationException("Missing artifact metadata.");
            var resource = await client.ReadResourceAsync(TestArtifact.Uri, cancellationToken: deadline.Token);
            if (artifact.IsError == true || resource.Contents.Count != 1 ||
                resource.Contents[0] is not TextResourceContents text ||
                text.Uri != TestArtifact.Uri || text.MimeType != "text/plain" ||
                metadata.GetProperty("filename").GetString() != TestArtifact.Filename ||
                metadata.GetProperty("uri").GetString() != TestArtifact.Uri ||
                metadata.GetProperty("nativeMppGenerated").GetBoolean() ||
                !metadata.GetProperty("isTestArtifact").GetBoolean())
                throw new InvalidOperationException("Unexpected test artifact.");
            var bytes = Encoding.UTF8.GetBytes(text.Text);
            if (bytes.Length != metadata.GetProperty("byteSize").GetInt32() ||
                Convert.ToHexString(SHA256.HashData(bytes)) != metadata.GetProperty("sha256").GetString())
                throw new InvalidOperationException("Artifact integrity check failed.");
            Directory.CreateDirectory(outputDirectory);
            var path = Path.Combine(outputDirectory, TestArtifact.Filename);
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                await file.WriteAsync(bytes, deadline.Token);
            Console.WriteLine($"PASS: test artifact retrieved, hash verified and saved to {Path.GetFullPath(path)}");
            Console.WriteLine($"SHA-256: {metadata.GetProperty("sha256").GetString()}");
            Console.WriteLine("Local protocol proof only. No Microsoft Project, MPP generation or ChatGPT download was tested.");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or McpException
            or OperationCanceledException or InvalidOperationException or JsonException)
        {
            Console.Error.WriteLine($"Local MCP demo failed ({ex.GetType().Name}). No existing output file is overwritten.");
            return 2;
        }
    }
}
