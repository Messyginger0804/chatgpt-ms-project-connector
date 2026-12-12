using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using PlanningLab;
using ScheduleValidation;
using Xunit;

public sealed class LabTests : IAsyncLifetime
{
    private const string Token = "test-only-random-access-key-with-more-than-32-characters";
    private WebApplication app = null!;
    private HttpClient client = null!;
    private static string Fixture(string name = "labor-materials") =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name + ".json"));

    public async Task InitializeAsync()
    {
        app = LabHost.Create([], Token, new(TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(500), 8, 32));
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await app.StopAsync();
        await app.DisposeAsync();
    }

    private Task<HttpResponseMessage> Post(string url, string json) =>
        client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    [Fact]
    public async Task UiAssetsLoadWithoutExposingSchedulesOrTokens()
    {
        client.DefaultRequestHeaders.Authorization = null;
        var page = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("JC's Planning Lab", html);
        Assert.DoesNotContain(Token, html);
        Assert.Contains("script-src 'self'", page.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/lab.js")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/contracts/schedule-v1.schema.json")).StatusCode);
    }

    [Theory]
    [InlineData("/api/examples/basic")]
    [InlineData("/api/simulations")]
    public async Task ApiReadsRequireAccess(string url)
    {
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task WritesRejectMissingOrWrongAccessAndForeignOrigin()
    {
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/review", Fixture())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/inspect", Fixture())).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/simulations?scenario=success", Fixture())).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        client.DefaultRequestHeaders.Add("Origin", "https://unrelated.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/api/review", Fixture())).StatusCode);
        Assert.False((await client.GetAsync("/")).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("basic")]
    [InlineData("labor-materials")]
    [InlineData("multi-phase")]
    public async Task ExamplesReviewAndRoundTripThroughTheSharedValidator(string name)
    {
        var json = await client.GetStringAsync("/api/examples/" + name);
        Assert.True(ScheduleValidator.Validate(json).IsValid);
        var response = await Post("/api/review", json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("validation").GetProperty("isValid").GetBoolean());
        Assert.Contains("not a Microsoft Project schedule", body.RootElement.GetProperty("html").GetString()!);
        Assert.Contains(body.RootElement.GetProperty("review").GetProperty("items").EnumerateArray(),
            item => item.GetProperty("code").GetString() == "project_pending");
    }

    [Fact]
    public async Task ReviewComputesSeparateCostsWithoutSummaryOrAllocationDoubleCounting()
    {
        var input = JsonNode.Parse(Fixture())!;
        input["assignments"]![0]!["units"] = "0.5";
        var response = await Post("/api/review", input.ToJsonString());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var estimate = body.RootElement.GetProperty("review").GetProperty("estimate");
        Assert.Equal(500m, estimate.GetProperty("labor").GetDecimal());
        Assert.Equal(75m, estimate.GetProperty("materials").GetDecimal());
        Assert.Equal("USD 575.00", estimate.GetProperty("totalDisplay").GetString());
    }

    [Fact]
    public void ChecklistFindsUnassignedAndUnlinkedTasksAndPreservesDecimalRounding()
    {
        var input = JsonNode.Parse(Fixture("basic"))!;
        input["dependencies"] = new JsonArray();
        var details = ReviewChecklist.Build(input.ToJsonString());
        Assert.Contains(details.Items, i => i.Code == "unassigned_task" && i.Path == "/tasks/1");
        Assert.Contains(details.Items, i => i.Code == "unlinked_task" && i.Path == "/tasks/2");
        input = JsonNode.Parse(Fixture())!;
        input["assignments"]![0]!["workHours"] = "0.5";
        input["resources"]![0]!["hourlyRate"] = "0.01";
        Assert.Equal("USD 0.01", ReviewChecklist.Build(input.ToJsonString()).Estimate.LaborDisplay);
    }

    [Fact]
    public async Task MalformedSemanticAndOversizedInputsNeverQueueOrRender()
    {
        foreach (var json in new[] { "{", "{}", Fixture().Replace("\"parentId\": \"installation\"", "\"parentId\": \"missing\"") })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/review", json)).StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/simulations?scenario=success", json)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Post("/api/review", new string('x', ScheduleValidator.MaximumBytes + 1))).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<SimulationJob[]>("/api/simulations"))!);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("/api/simulations?scenario=run-command", Fixture())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/examples/unknown")).StatusCode);
    }

    [Fact]
    public async Task WorkerSnapshotsAreIsolatedSerializedAndNotNativeArtifacts()
    {
        var first = await Submit("success", Fixture("basic"));
        var second = await Submit("success", Fixture());
        var a = await Terminal(first.Id);
        var b = await Terminal(second.Id);
        Assert.Equal("succeeded", a.State);
        Assert.Equal("succeeded", b.State);
        Assert.True(b.StartedAt >= a.FinishedAt);
        Assert.Equal("Basic delivery", a.Result!.ScheduleName);
        Assert.Equal("Ten labor hours plus materials", b.Result!.ScheduleName);
        Assert.NotEqual(a.Result.InputSha256, b.Result.InputSha256);
        Assert.False(a.Result.IsNativeMpp);
        Assert.False(b.Result.IsNativeMpp);
    }

    [Theory]
    [InlineData("failure", "failed")]
    [InlineData("timeout", "timedOut")]
    public async Task FailureAndTimeoutDoNotPreventTheNextJob(string scenario, string expected)
    {
        var job = await Submit(scenario, Fixture());
        var next = await Submit("success", Fixture());
        var finished = await Terminal(job.Id);
        Assert.Equal(expected, finished.State);
        Assert.Null(finished.Result);
        Assert.Contains("no native MPP", finished.Error!);
        Assert.Equal("succeeded", (await Terminal(next.Id)).State);
    }

    [Fact]
    public async Task QueuedAndRunningCancellationAndUnknownIdsAreSafe()
    {
        var running = await Submit("timeout", Fixture());
        await Running(running.Id);
        var queued = await Submit("success", Fixture());
        var clear = await client.DeleteAsync("/api/simulations");
        Assert.Contains("\"cleared\":0", await clear.Content.ReadAsStringAsync());
        await client.PostAsync($"/api/simulations/{queued.Id}/cancel", null);
        await client.PostAsync($"/api/simulations/{running.Id}/cancel", null);
        Assert.Equal("canceled", (await Terminal(queued.Id)).State);
        Assert.Equal("canceled", (await Terminal(running.Id)).State);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/simulations/not-mine/cancel", null)).StatusCode);
        await client.DeleteAsync("/api/simulations");
        Assert.Empty((await client.GetFromJsonAsync<SimulationJob[]>("/api/simulations"))!);
    }

    [Fact]
    public async Task BoundedQueueRejectsOverflowAndClearingRetainsActiveJobs()
    {
        var queue = new SimulationQueue(new FakeProjectAdapter(SimulationOptions.Default),
            new(TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1), 1, 2));
        using (queue)
        {
            var first = queue.Submit(Fixture(), "success");
            Assert.NotNull(first);
            Assert.Null(queue.Submit(Fixture(), "success"));
            Assert.Equal(0, queue.ClearFinished());
            Assert.Single(queue.List());
            Assert.Equal("canceled", queue.Cancel(first.Id)!.State);
            Assert.Equal(1, queue.ClearFinished());
        }
        // HTTP queue is independently scoped and continues working.
        Assert.Equal("succeeded", (await Terminal((await Submit("success", Fixture())).Id)).State);
    }

    [Fact]
    public void HistoryLimitRequiresExplicitClearingEvenWhenQueueHasRoom()
    {
        var options = new SimulationOptions(TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1), 8, 1);
        using var queue = new SimulationQueue(new FakeProjectAdapter(options), options);
        var first = queue.Submit(Fixture(), "success")!;
        queue.Cancel(first.Id);
        Assert.Null(queue.Submit(Fixture(), "success"));
        Assert.Equal(1, queue.ClearFinished());
        Assert.NotNull(queue.Submit(Fixture(), "success"));
    }

    [Fact]
    public async Task ChunkedOversizeAndInvalidUtf8AreRejectedWithoutRendering()
    {
        using var chunked = new HttpRequestMessage(HttpMethod.Post, "/api/review")
        {
            Content = new StreamContent(new MemoryStream(new byte[ScheduleValidator.MaximumBytes + 1]))
        };
        chunked.Headers.TransferEncodingChunked = true;
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.SendAsync(chunked)).StatusCode);
        var utf8 = await client.PostAsync("/api/review", new ByteArrayContent([0xff, 0xfe, 0xfd]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, utf8.StatusCode);
        Assert.DoesNotContain("<!doctype", await utf8.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OversizeResponsesExplicitlyCloseHttp1ConnectionsBeforeTheNextRequest()
    {
        var response = await Post("/api/review", new string('x', ScheduleValidator.MaximumBytes + 1));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.True(response.Headers.ConnectionClose);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/simulations")).StatusCode);
    }

    [Theory]
    [InlineData("/api/inspect", false)]
    [InlineData("/api/review", false)]
    [InlineData("/api/simulations?scenario=success", false)]
    [InlineData("/api/inspect", true)]
    [InlineData("/api/review", true)]
    [InlineData("/api/simulations?scenario=success", true)]
    public async Task PacedOversizedUploadsReceiveRejectionWithoutBreakingTheNextRequest(string url, bool chunked)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new PacedOversizeContent(ScheduleValidator.MaximumBytes + 8192, chunked)
            };
            if (chunked) request.Headers.TransferEncodingChunked = true;
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
            Assert.True(response.Headers.ConnectionClose);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/simulations")).StatusCode);
        }
        Assert.Empty((await client.GetFromJsonAsync<SimulationJob[]>("/api/simulations"))!);
    }

    private sealed class PacedOversizeContent(int length, bool chunked) : HttpContent
    {
        protected override bool TryComputeLength(out long computedLength)
        {
            computedLength = length;
            return !chunked;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            var block = new byte[8192];
            await stream.WriteAsync(block);
            // Force headers and an incomplete body to arrive before the rest.
            await Task.Delay(50);
            for (var sent = block.Length; sent < length; sent += block.Length)
                await stream.WriteAsync(block.AsMemory(0, Math.Min(block.Length, length - sent)));
        }
    }

    [Theory]
    [InlineData("/api/inspect", 1)]
    [InlineData("/api/review", 1)]
    [InlineData("/api/simulations?scenario=success", 1)]
    [InlineData("/api/inspect", 131072)]
    [InlineData("/api/review", 131072)]
    [InlineData("/api/simulations?scenario=success", 131072)]
    public async Task NegotiatedUploadsAreRejectedBeforeTheirBodyIsSent(string url, int excess)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new HeadersOnlyOversizeContent(ScheduleValidator.MaximumBytes + excess)
        };
        request.Headers.ExpectContinue = true;
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.True(response.Headers.ConnectionClose);
        Assert.Empty((await client.GetFromJsonAsync<SimulationJob[]>("/api/simulations"))!);
    }

    private sealed class HeadersOnlyOversizeContent(long declaredLength) : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = declaredLength;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new InvalidOperationException("An oversized negotiated body must not be requested.");
    }

    [Fact]
    public async Task StalledRejectedBodyCannotDelayTheResponseIndefinitely()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        using var socket = new TcpClient();
        await socket.ConnectAsync(client.BaseAddress!.Host, client.BaseAddress.Port, deadline.Token);
        await using var stream = socket.GetStream();
        var headers = $"POST /api/inspect HTTP/1.1\r\nHost: {client.BaseAddress.Authority}\r\n" +
            $"Authorization: Bearer {Token}\r\nContent-Length: {ScheduleValidator.MaximumBytes + 1}\r\n\r\npartial";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), deadline.Token);
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        var status = await reader.ReadLineAsync(deadline.Token);
        Assert.StartsWith("HTTP/1.1 413", status);
    }

    [Fact]
    public async Task AcceptedInputLimitIsNotRaisedByDiscardOnlyDraining()
    {
        var json = Fixture();
        var accepted = json + new string(' ', ScheduleValidator.MaximumBytes - Encoding.UTF8.GetByteCount(json));
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/review", accepted)).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Post("/api/review", accepted + " ")).StatusCode);
    }

    [Fact]
    public async Task InspectionRejectsDuplicateFieldsButAllowsRepairableDrafts()
    {
        var ambiguous = Fixture().Replace("\"hourlyRate\": \"50.00\"",
            "\"hourlyRate\": \"50.00\", \"hourlyRate\": \"0.00\"");
        var rejected = await Post("/api/inspect", ambiguous);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Contains("duplicate_property", await rejected.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/inspect", "{")).StatusCode);
        var repairable = JsonNode.Parse(Fixture())!;
        repairable["dependencies"]![0]!["to"] = "missing";
        var accepted = await Post("/api/inspect", repairable.ToJsonString());
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Contains("missing_reference", await accepted.Content.ReadAsStringAsync());
        // Schema errors remain editable too; inspection is not acceptance.
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/inspect", "{}")).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await Post("/api/inspect", new string('x', ScheduleValidator.MaximumBytes + 1))).StatusCode);
    }

    [Fact]
    public async Task StoppingTheLabCancelsRunningAndQueuedFakeWork()
    {
        var running = await Submit("timeout", Fixture());
        await Running(running.Id);
        var queued = await Submit("success", Fixture());
        var queue = app.Services.GetRequiredService<SimulationQueue>();
        await app.StopAsync();
        Assert.Equal("canceled", queue.Find(running.Id)!.State);
        Assert.Equal("canceled", queue.Find(queued.Id)!.State);
    }

    private async Task Running(string id)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var job = (await client.GetFromJsonAsync<SimulationJob>("/api/simulations/" + id, deadline.Token))!;
            if (job.State == "running") return;
            Assert.Equal("queued", job.State);
            await Task.Delay(5, deadline.Token);
        }
    }

    private async Task<SimulationJob> Submit(string scenario, string json)
    {
        var response = await Post("/api/simulations?scenario=" + scenario, json);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SimulationJob>())!;
    }

    private async Task<SimulationJob> Terminal(string id)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var job = (await client.GetFromJsonAsync<SimulationJob>("/api/simulations/" + id, deadline.Token))!;
            if (job.State is not ("queued" or "running")) return job;
            await Task.Delay(10, deadline.Token);
        }
    }
}
