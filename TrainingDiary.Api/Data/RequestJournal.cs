using Microsoft.AspNetCore.Diagnostics;
using System.Text.Json;

namespace TrainingDiary.Api.Data;

internal sealed class RequestJournal(RequestDelegate next, ILogger<RequestJournal> logger, IConfiguration configuration)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly string _directory = configuration["JournalDirectory"] ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrainingDiary", "Logs");

    public async Task InvokeAsync(HttpContext context)
    {
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        try { await next(context); }
        finally
        {
            var now = DateTimeOffset.UtcNow;
            var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            var entry = JsonSerializer.Serialize(new
            {
                time = now, method = context.Request.Method, route, status = context.Response.StatusCode,
                traceId = context.TraceIdentifier, error = exception?.GetType().FullName
            });
            await Gate.WaitAsync();
            try
            {
                Directory.CreateDirectory(_directory);
                await File.AppendAllTextAsync(Path.Combine(_directory, $"{now:yyyy-MM-dd}.jsonl"),
                    entry + Environment.NewLine);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogError(error, "Не удалось записать журнал запросов.");
            }
            finally { Gate.Release(); }
        }
    }
}
