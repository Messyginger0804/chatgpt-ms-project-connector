# Local MCP development connector

This implements the explicitly authorized **local-only development slice** of
the connectivity work in #9. It does not complete #9's live ChatGPT acceptance,
replace production Streamable HTTP, or waive prerequisites for #10/#2.
No Microsoft Project installation, Windows host, Microsoft account or API key
is needed. An actual MCP SDK client talks to an actual child server process.

## Run the demo now

From the repository root, with Docker:

```sh
make demo-mcp
```

The pinned .NET SDK container restores locked dependencies, builds, launches a
stdio MCP client/server, lists the tools, validates the labor/material fixture,
retrieves the test resource, verifies its size/SHA-256, and saves
`connector-test.txt` in a newly created `.local-artifacts/mcp-demo.*` directory.
The final line prints the actual host file path. Each run gets a fresh directory;
no existing output is overwritten. Build files stay in disposable container tmpfs.
Source is mounted read-only; only the new output directory is writable. No port
is opened or published. Package restore uses the public NuGet feed.

With a local .NET 10 SDK instead:

```sh
dotnet restore src/LocalMcp/LocalMcp.csproj --locked-mode
dotnet build src/LocalMcp/LocalMcp.csproj -c Release --no-restore
dotnet src/LocalMcp/bin/Release/net10.0/LocalMcp.dll --demo fixtures/labor-materials.json ./my-test-output
```

An invalid schedule exits 1 before creating an artifact. Demo usage, I/O,
transport, timeout or existing-output errors exit 2. The demo has a 30-second
protocol deadline and disposes only the server child process it launched.
This child is not a Windows Project process or a production job worker.

## Launch from a local MCP client

Build first, then configure a local stdio-capable client to launch:

```sh
dotnet /absolute/path/to/LocalMcp.dll --stdio
```

Use the compiled DLL, not a build command whose console output could corrupt
the protocol. The server requires the explicit `--stdio` mode; `--http` and
other unsupported modes exit 2. It has no network listener, browser UI,
authentication endpoint or download endpoint. It remains attached to the
launching client's stdin/stdout and is not a background network service.

Server identity: `ims-local-development` version `0.1.0`; the development harness
pins protocol `2025-11-25` for a deterministic initialize handshake. Credentials
are not required for this trusted local-process boundary. This is **not** a safe
authentication substitute for a network deployment; do not bridge it to HTTP.
The demo client does not inherit arbitrary parent credentials/environment values.
Server logging providers are disabled so request payloads are not logged and
stdout contains only MCP messages.

## Exposed contract

| Operation | Input | Output |
|---|---|---|
| `validate_schedule` tool | `scheduleJson`: complete v1 JSON encoded as a string, not a path/URL | Structured `isValid`, field-specific `errors`, and unapproved `assumptions`; invalid schedules set MCP `isError: true` |
| `get_test_artifact` tool | No arguments | Fixed artifact metadata plus an embedded text resource; `isTestArtifact: true`, `nativeMppGenerated: false` |
| `resources/list`, `resources/read` | Only `ims-test://artifact/connector-test.txt` is registered | The same constant UTF-8 plain text, never caller-selected file contents |

Both tools advertise read-only, non-destructive, idempotent, closed-world hints.
Output schemas describe the structured results. Unexpected tool arguments are
explicitly rejected at runtime; missing/wrong argument types fail through the SDK
or validator. Unknown tools/resources fail. No filenames, commands or URLs can be
used to instruct the server to open files, spawn jobs, fetch data or run COM.
Only the operator-local **demo client** reads the chosen fixture/writes the chosen
output directory; those local paths are not forwarded as server capabilities.

Artifact metadata includes fixed filename/MIME type, byte size and SHA-256.
The `ims-test:` URI is an opaque MCP identifier, **not** a clickable HTTPS link
or evidence that ChatGPT can download an attachment. The sample says explicitly
that it is not a Project file. No `.mpp` generation/status tool is exposed.

The validator retains its 1 MiB payload/depth limits. The SDK's stdio transport
reads complete protocol lines before validation; this harness is for trusted
local development, not a hardened hostile-client or multi-user transport.
No production worker, ownership store, OAuth, retention or secure-download
acceptance is claimed by these tests.

## Verification and next boundaries

`make check` runs contract checks, existing semantic tests and new integration
tests with the official SDK, including discovery, generated schemas, valid and
invalid schedules, argument errors, input limits, concurrency, deterministic
artifact retrieval/hash checks, unknown resources/tools, demo output preservation
and rejection of unsupported network mode.

Official SDK references:
- [Server quickstart](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.4.1/samples/QuickstartWeatherServer/Program.cs)
- [Client quickstart](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.4.1/samples/QuickstartClient/Program.cs)
- [Tool attributes and validation responsibilities](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.4.1/src/ModelContextProtocol.Core/Server/McpServerToolAttribute.cs)

Later: select/approve a remote HTTPS route, OAuth provider and ChatGPT workspace
for #9's live harmless-artifact test. None of that requires Project desktop.
Native MPP generation and saved/reopened dates/costs remain separate Windows work
under #5 and its dependents; this local connector does not satisfy those checks.
