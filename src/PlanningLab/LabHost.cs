using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using ScheduleValidation;

namespace PlanningLab;

public static class LabHost
{
    public static WebApplication Create(string[] args, string token, SimulationOptions? options = null, IProjectAdapter? adapter = null)
    {
        if (token.Length < 32) throw new ArgumentException("A random local access token of at least 32 characters is required.", nameof(token));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args, WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
        });
        // No request-body, query-string or bearer-token logging.
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = ScheduleValidator.MaximumBytes);
        options ??= SimulationOptions.Default;
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<IProjectAdapter>(adapter ?? new FakeProjectAdapter(options));
        builder.Services.AddSingleton<SimulationQueue>();
        builder.Services.AddHostedService(s => s.GetRequiredService<SimulationQueue>());
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers.CacheControl = "no-store";
            // An early 413 can leave an unread body that Kestrel cannot drain
            // under its request limit. Do not advertise that HTTP/1 connection
            // as reusable while it is about to close.
            context.Response.OnStarting(() =>
            {
                if (context.Response.StatusCode == StatusCodes.Status413PayloadTooLarge &&
                    context.Request.Protocol is "HTTP/1.1" or "HTTP/1.0")
                    context.Response.Headers.Connection = "close";
                return Task.CompletedTask;
            });
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                var supplied = context.Request.Headers.Authorization.ToString();
                var expected = "Bearer " + token;
                if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(expected)))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                var origin = context.Request.Headers.Origin.ToString();
                if (origin.Length > 0 && origin != $"{context.Request.Scheme}://{context.Request.Host}")
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
            }
            try { await next(context); }
            catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            }
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapGet("/api/examples/{name}", async (string name) =>
        {
            if (name is not ("basic" or "labor-materials" or "multi-phase")) return Results.NotFound();
            using var reader = new StreamReader(typeof(LabHost).Assembly.GetManifestResourceStream(name + ".json")!);
            return Results.Text(await reader.ReadToEndAsync(), "application/json");
        });
        app.MapPost("/api/review", async (HttpRequest request) =>
        {
            var json = await ReadInput(request);
            if (json == null) return Results.StatusCode(413);
            var preview = SchedulePreview.Create(json);
            if (!preview.Validation.IsValid) return Results.Json(new { validation = preview.Validation }, statusCode: 422);
            return Results.Json(new { validation = preview.Validation, review = ReviewChecklist.Build(json), html = preview.Html });
        });
        app.MapPost("/api/inspect", async (HttpRequest request) =>
        {
            var json = await ReadInput(request);
            if (json == null) return Results.StatusCode(413);
            var validation = ScheduleValidator.Validate(json);
            // Keep repairable schema/semantic errors editable, but never let
            // JSON.parse erase duplicate fields or normalize malformed input.
            var malformed = validation.Errors.Any(error =>
                error.Code is "duplicate_property" or "invalid_json" or "input_limit");
            return Results.Json(new { validation }, statusCode: malformed ? 422 : 200);
        });
        app.MapPost("/api/simulations", async (HttpRequest request, SimulationQueue queue) =>
        {
            var scenario = request.Query["scenario"].ToString();
            if (scenario is not ("success" or "failure" or "timeout")) return Results.BadRequest(new { error = "Choose success, failure or timeout." });
            var json = await ReadInput(request);
            if (json == null) return Results.StatusCode(413);
            var validation = ScheduleValidator.Validate(json);
            if (!validation.IsValid) return Results.Json(new { validation }, statusCode: 422);
            var job = queue.Submit(json, scenario);
            return job == null ? Results.Json(new { error = "Queue or history full. Clear finished simulations and retry." }, statusCode: 429)
                : Results.Json(job, statusCode: 202);
        });
        app.MapGet("/api/simulations", (SimulationQueue queue) => queue.List());
        app.MapGet("/api/simulations/{id}", (string id, SimulationQueue queue) =>
            queue.Find(id) is { } job ? Results.Json(job) : Results.NotFound());
        app.MapPost("/api/simulations/{id}/cancel", (string id, SimulationQueue queue) =>
            queue.Cancel(id) is { } job ? Results.Json(job) : Results.NotFound());
        app.MapDelete("/api/simulations", (SimulationQueue queue) => Results.Json(new { cleared = queue.ClearFinished() }));
        return app;
    }

    private static async Task<string?> ReadInput(HttpRequest request)
    {
        if (request.ContentLength > ScheduleValidator.MaximumBytes)
        {
            // Small eager uploads must finish sending before the connection closes,
            // otherwise the client can see a broken pipe instead of the 413.
            // This allowance is discard-only: accepted input remains capped at 1 MiB.
            const long drainCeiling = ScheduleValidator.MaximumBytes + 65536;
            var size = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (request.ContentLength <= drainCeiling && size is { IsReadOnly: false } &&
                !request.Headers.Expect.ToString().Equals("100-continue", StringComparison.OrdinalIgnoreCase))
            {
                size.MaxRequestBodySize = request.ContentLength;
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(request.HttpContext.RequestAborted);
                deadline.CancelAfter(TimeSpan.FromSeconds(2));
                var discard = new byte[8192];
                try
                {
                    while (await request.Body.ReadAsync(discard, deadline.Token) > 0) { }
                }
                catch (OperationCanceledException) when (!request.HttpContext.RequestAborted.IsCancellationRequested) { }
            }
            return null;
        }
        // Also bounds chunked requests and UTF-8 bytes, not only Content-Length.
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(block, request.HttpContext.RequestAborted)) > 0)
        {
            if (buffer.Length + read > ScheduleValidator.MaximumBytes) return null;
            buffer.Write(block, 0, read);
        }
        try { return new UTF8Encoding(false, true).GetString(buffer.ToArray()); }
        catch (DecoderFallbackException) { return ""; }
    }
}
