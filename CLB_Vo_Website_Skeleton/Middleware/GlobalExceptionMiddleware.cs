using System.Text.Json;

namespace CLBVo.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            var referenceId = context.TraceIdentifier;
            _logger.LogError(exception,
                "Unhandled exception. ReferenceId={ReferenceId} Method={Method} Path={Path}",
                referenceId, context.Request.Method, context.Request.Path);

            if (context.Response.HasStarted)
            {
                context.Abort();
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["X-Reference-Id"] = referenceId;

            if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                var message = _environment.IsDevelopment()
                    ? exception.Message
                    : "Đã xảy ra lỗi. Vui lòng thử lại sau.";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = message, referenceId }));
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            var detail = _environment.IsDevelopment()
                ? $"<p>{System.Net.WebUtility.HtmlEncode(exception.Message)}</p>"
                : "";
            var html = "<!doctype html><html lang=\"vi\"><head>"
                + "<meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
                + "<title>Có lỗi xảy ra</title></head><body>"
                + "<main><h1>Rất tiếc, đã có lỗi xảy ra</h1>"
                + "<p>Hệ thống chưa thể xử lý yêu cầu. Vui lòng thử lại sau.</p>"
                + $"<p>Mã tham chiếu: <code>{System.Net.WebUtility.HtmlEncode(referenceId)}</code></p>"
                + detail
                + "<a href=\"/\">Về trang chủ</a></main></body></html>";
            await context.Response.WriteAsync(html);
        }
    }
}
