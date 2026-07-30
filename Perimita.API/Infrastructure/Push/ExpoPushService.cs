using System.Text;
using System.Text.Json;

namespace Perimita.API.Infrastructure.Push;

public interface IPushService
{
    Task SendAsync(IEnumerable<string> pushTokens, string title, string body,
                   object? data = null, bool critical = false);
}

public class ExpoPushService : IPushService
{
    private readonly HttpClient _http;
    private readonly ILogger<ExpoPushService> _logger;

    public ExpoPushService(HttpClient http, ILogger<ExpoPushService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task SendAsync(IEnumerable<string> pushTokens, string title, string body,
                                object? data = null, bool critical = false)
    {
        var messages = pushTokens
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(token => new
            {
                to = token,
                title,
                body,
                data,
                sound = critical ? "panic_alarm.wav" : "default",
                priority = critical ? "high" : "default",
                channelId = critical ? "panic-alerts" : "default"
            })
            .ToList();

        if (messages.Count == 0) return;

        // Expo accepts up to 100 messages per request
        foreach (var chunk in messages.Chunk(100))
        {
            try
            {
                var response = await _http.PostAsync(
                    "https://exp.host/--/api/v2/push/send",
                    new StringContent(JsonSerializer.Serialize(chunk), Encoding.UTF8, "application/json"));

                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Expo push failed: {Status} {Body}",
                        response.StatusCode, await response.Content.ReadAsStringAsync());
            }
            catch (Exception ex)
            {
                // Push failure must NEVER break the calling operation
                _logger.LogError(ex, "Expo push send threw");
            }
        }
    }
}