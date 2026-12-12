using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LocalMcp;

public sealed record TestArtifactMetadata(
    string Uri, string Filename, string MimeType, int ByteSize, string Sha256,
    bool IsTestArtifact, bool NativeMppGenerated);

public static class TestArtifact
{
    public const string Uri = "ims-test://artifact/connector-test.txt";
    public const string Filename = "connector-test.txt";
    public const string Text = "Local connector test artifact.\nNot a Microsoft Project file. No Windows automation was performed.\n";
    public static TestArtifactMetadata Metadata { get; } = new(
        Uri, Filename, "text/plain", Encoding.UTF8.GetByteCount(Text),
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text))), true, false);
}

public sealed class ConnectorResources
{
    [McpServerResource(UriTemplate = TestArtifact.Uri, Name = "connector_test_artifact", MimeType = "text/plain")]
    [Description("Fixed local-development text artifact. Not an MPP, user data or filesystem resource.")]
    public static TextResourceContents ReadTestArtifact() => new()
    {
        Uri = TestArtifact.Uri, MimeType = "text/plain", Text = TestArtifact.Text
    };
}
