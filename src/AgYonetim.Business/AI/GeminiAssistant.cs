using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace AgYonetim.Business.AI;

/// <summary>Google Gemini REST API'sini HttpClient ile çağıran asistan.</summary>
public class GeminiAssistant : IAiAssistant
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/";

    // HttpClient tek örnek olarak paylaşılır (her istekte yeni soket açılmasın).
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(60) };

    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly string _model;

    public GeminiAssistant(string? apiKey, string model) : this(apiKey, model, SharedHttp) { }

    /// <summary>Testlerde sahte HTTP yanıtı vermek için.</summary>
    internal GeminiAssistant(string? apiKey, string model, HttpClient http)
    {
        _apiKey = apiKey;
        _model = model;
        _http = http;
    }

    public string ProviderName => $"Google Gemini ({_model})";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<string> GenerateAsync(string systemPrompt, IReadOnlyList<ChatMessage> messages, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new AiException("Gemini API anahtarı tanımlı değil. README'deki 'Yapay zeka ayarı' adımlarını uygulayın.");

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray(new JsonObject { ["text"] = systemPrompt })
            },
            ["contents"] = new JsonArray(messages.Select(m => (JsonNode)new JsonObject
            {
                ["role"] = m.Role == ChatRole.User ? "user" : "model",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = m.Text })
            }).ToArray()),
            ["generationConfig"] = new JsonObject { ["temperature"] = 0.4 }
        };

        // Model adı URL'ye eklendiği için yalnızca güvenli karakterlere izin verilir (yol enjeksiyonuna karşı).
        if (!_model.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_'))
            throw new AiException($"Geçersiz model adı: '{_model}'.");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}{_model}:generateContent")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("x-goog-api-key", _apiKey);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new AiException("Yapay zeka servisine ulaşılamadı. İnternet bağlantınızı kontrol edin.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new AiException("Yapay zeka servisi zamanında yanıt vermedi.", ex);
        }

        using (response)
        {
            var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));

            if (!response.IsSuccessStatusCode)
            {
                var apiMessage = json?["error"]?["message"]?.GetValue<string>() ?? response.ReasonPhrase;
                throw response.StatusCode switch
                {
                    HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
                        => new AiException($"API anahtarı veya istek geçersiz: {apiMessage}"),
                    HttpStatusCode.NotFound => new AiException($"'{_model}' modeli bulunamadı. appsettings.json'daki Gemini:Model değerini kontrol edin."),
                    HttpStatusCode.TooManyRequests => new AiException("Ücretsiz kullanım kotası doldu, biraz sonra tekrar deneyin."),
                    _ => new AiException($"Yapay zeka servisi hata döndü ({(int)response.StatusCode}): {apiMessage}")
                };
            }

            var parts = json?["candidates"]?[0]?["content"]?["parts"]?.AsArray();
            var text = parts == null
                ? null
                : string.Concat(parts.Select(p => p?["text"]?.GetValue<string>()));

            if (string.IsNullOrWhiteSpace(text))
            {
                var reason = json?["candidates"]?[0]?["finishReason"]?.GetValue<string>() ?? "bilinmiyor";
                throw new AiException($"Yapay zeka boş yanıt döndü (neden: {reason}).");
            }
            return text.Trim();
        }
    }
}
