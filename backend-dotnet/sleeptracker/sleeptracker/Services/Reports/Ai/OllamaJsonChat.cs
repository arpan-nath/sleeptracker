// Services/Reports/Ai/OllamaJsonChat.cs — appel commun à l'API chat d'Ollama (#46) avec une sortie JSON imposée par
// schéma, partagé par les rapports (LocalAiReportWriter) et les liens habitudes → score (#55, LocalAiHabitInsightWriter).
// Aucune exception externe n'est conservée : elle pourrait contenir du texte sensible de la réponse.
using System.Net.Http.Json;
using System.Text.Json;

namespace sleeptracker.Services.Reports.Ai;

internal static class OllamaJsonChat
{
    private const int MaxResponseBytes = 64 * 1024;

    /// <summary>
    /// Exécute <paramref name="work"/> avec le délai configuré, et ramène toute erreur externe à un message neutre :
    /// <see cref="TimeoutException"/> pour le délai, <see cref="InvalidOperationException"/> pour le reste.
    /// Une annulation demandée par l'appelant reste une <see cref="OperationCanceledException"/>.
    /// </summary>
    public static async Task<T> RunAsync<T>(int timeoutSeconds, CancellationToken cancellationToken, Func<CancellationToken, Task<T>> work)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            return await work(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Délai de rédaction IA dépassé.");
        }
        catch (HttpRequestException) { throw new InvalidOperationException("API IA inaccessible."); }
        catch (IOException) { throw new InvalidOperationException("Lecture de la réponse IA interrompue."); }
        catch (JsonException) { throw new InvalidOperationException("Réponse IA JSON invalide."); }
        catch (InvalidOperationException) { throw new InvalidOperationException("La réponse de l'API IA est inexploitable."); }
    }

    /// <summary>Envoie le message système et les données, puis renvoie le contenu JSON produit par le modèle.</summary>
    public static async Task<string> SendAsync(HttpClient client, LocalAiOptions settings, string system, string userJson,
        JsonElement schema, int maxTokens, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(settings.BaseUrl), "api/chat"))
        {
            Content = JsonContent.Create(new
            {
                model = settings.Model, stream = false, think = false, format = schema,
                options = new { temperature = 0, num_predict = maxTokens, num_ctx = 4096 },
                messages = new[]
                {
                    new { role = "system", content = system },
                    new { role = "user", content = userJson }
                }
            })
        };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"L'API IA a retourné HTTP {(int)response.StatusCode}.");
        // La limite porte aussi sur les réponses sans Content-Length (transfert chunked).
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var bytes = new byte[4096];
        int count;
        while ((count = await stream.ReadAsync(bytes, cancellationToken)) != 0)
        {
            if (buffer.Length + count > MaxResponseBytes)
                throw new InvalidOperationException("Réponse IA trop volumineuse.");
            buffer.Write(bytes, 0, count);
        }
        using var envelope = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        var root = envelope.RootElement;
        if (!root.TryGetProperty("done", out var done) || done.ValueKind != JsonValueKind.True
            || !root.TryGetProperty("done_reason", out var reason) || reason.GetString() != "stop"
            || !root.TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException("Réponse IA incomplète.");
        return content.GetString()!;
    }

    /// <summary>Langue de rédaction demandée au modèle, d'après la culture de l'interface.</summary>
    public static string Language() => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    {
        "en" => "English", "es" => "español", _ => "français"
    };
}
