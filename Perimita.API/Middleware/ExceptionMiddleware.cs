using System.Net;
using System.Text.Json;

namespace Perimita.API.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _env;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IWebHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}",
                context.Request.Method, context.Request.Path);

            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json";

            object payload = _env.IsDevelopment()
                ? new
                {
                    error = ex.Message,
                    type = ex.GetType().Name,
                    inner = ex.InnerException?.Message
                }
                : new { error = "An unexpected error occurred." };

            await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
        }
    }
}