using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Recruit_Pro.Business_Logic_Layer;

public sealed class OllamaRequestException(string message, Exception? inner = null, bool stopsRun = true) : Exception(message, inner)
{
    public bool StopsRun { get; } = stopsRun;
}

public sealed class OllamaClient
{
    private readonly HttpClient _http;
    private readonly string _model;
    private readonly Uri? _chatUrl;
    private readonly int _contextLength;

    public bool Enabled { get; }
    public string Model => _model;

    public OllamaClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        Enabled = config.GetValue<bool>("Ollama:Enabled", false);
        _contextLength = Math.Max(2048, config.GetValue<int>("Ollama:ContextLength", 8192));
        _model = (config["Ollama:Model"] ?? "qwen2.5:7b").Trim();
        var baseUrl = (config["Ollama:BaseUrl"] ?? "http://localhost:11434").Trim();
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var address) &&
            address.Scheme is ("http" or "https") && string.IsNullOrEmpty(address.UserInfo))
        {
            var path = address.AbsolutePath.TrimEnd('/');
            if (!path.EndsWith("/api/chat", StringComparison.OrdinalIgnoreCase))
                path += path.EndsWith("/api", StringComparison.OrdinalIgnoreCase) ? "/chat" : "/api/chat";
            _chatUrl = new UriBuilder(address) { Path = path, Fragment = "" }.Uri;
        }

        _http.Timeout = TimeSpan.FromSeconds(Math.Max(1, config.GetValue<int>("Ollama:TimeoutSeconds", 90)));
        var apiKey = config["Ollama:ApiKey"]?.Trim();
        if (!string.IsNullOrEmpty(apiKey))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    // The degree classifier already treats unavailable model suggestions as optional.
    public async Task<string?> ChatJsonAsync(string system, string user)
    {
        try
        {
            return await ChatScreeningAsync(system, user, schema: null, CancellationToken.None);
        }
        catch (OllamaRequestException)
        {
            return null;
        }
    }

    public async Task<string> ChatScreeningAsync(string system, string user, object? schema, CancellationToken cancellationToken)
    {
        if (_chatUrl == null || string.IsNullOrWhiteSpace(_model))
            throw new OllamaRequestException("Check Ollama__BaseUrl and Ollama__Model. The URL must be an HTTP or HTTPS address.");

        // Older Ollama versions and some hosted models reject a JSON schema or the format option.
        object?[] formats = schema == null ? ["json", null] : [schema, "json", null];
        for (int index = 0; index < formats.Length; index++)
        {
            var body = new Dictionary<string, object>
            {
                ["model"] = _model,
                ["stream"] = false,
                ["options"] = new { temperature = 0, num_ctx = _contextLength },
                ["messages"] = new[]
                {
                    new { role = "system", content = system },
                    new { role = "user", content = user }
                }
            };
            if (formats[index] is { } format) body["format"] = format;

            try
            {
                using var response = await _http.PostAsJsonAsync(_chatUrl, body, cancellationToken);
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.IsSuccessStatusCode) return ReadAnswer(json);

                var error = ReadError(json);
                if (index + 1 < formats.Length && RejectsFormat(response.StatusCode, error)) continue;
                throw new OllamaRequestException(ExplainFailure(response.StatusCode, error));
            }
            catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
            {
                throw new OllamaRequestException("The Ollama request timed out. Extend Ollama__TimeoutSeconds or use a smaller model.", error);
            }
            catch (HttpRequestException error)
            {
                throw new OllamaRequestException("The app could not reach Ollama. Check that Ollama is running and Ollama__BaseUrl is reachable from the app.", error);
            }
        }

        throw new OllamaRequestException("Ollama did not accept the screening request.");
    }

    private static bool RejectsFormat(HttpStatusCode status, string error) =>
        status is (HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotImplemented) &&
        (error.Contains("format", StringComparison.OrdinalIgnoreCase) ||
         error.Contains("schema", StringComparison.OrdinalIgnoreCase) ||
         error.Contains("structured output", StringComparison.OrdinalIgnoreCase));

    private static string ExplainFailure(HttpStatusCode status, string error) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "Ollama rejected authentication. Check Ollama__ApiKey and your access to the configured model.",
        HttpStatusCode.NotFound when error.Contains("model", StringComparison.OrdinalIgnoreCase) =>
            "The configured Ollama model was not found. Install it on the Ollama server or update Ollama__Model.",
        HttpStatusCode.NotFound =>
            "The Ollama chat endpoint was not found. Check the address in Ollama__BaseUrl and confirm the server supports /api/chat.",
        HttpStatusCode.TooManyRequests =>
            "Ollama is rate-limiting requests. Wait briefly or check your provider’s usage limits and try again.",
        HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout =>
            $"Ollama is unavailable (HTTP {(int)status}). Check that the service is ready and the model can load.",
        _ => $"Ollama rejected the request (HTTP {(int)status}). Check the model and the Ollama server logs."
    };

    private static string ReadError(string response)
    {
        try
        {
            using var json = JsonDocument.Parse(response);
            return json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String
                ? error.GetString() ?? "" : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static string ReadAnswer(string response)
    {
        try
        {
            using var json = JsonDocument.Parse(response);
            if (json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object &&
                message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(content.GetString()))
                return content.GetString()!;
        }
        catch (JsonException error)
        {
            throw new OllamaRequestException("Ollama returned an invalid chat response. Check the configured chat endpoint.", error);
        }

        throw new OllamaRequestException("Ollama returned an empty chat response. Try a model that supports chat and JSON output.");
    }
}
