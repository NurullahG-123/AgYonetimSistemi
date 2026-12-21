namespace AgYonetim.Business.AI;

public enum ChatRole { User, Assistant }

public record ChatMessage(ChatRole Role, string Text);

/// <summary>
/// Yapay zeka sağlayıcısından bağımsız sözleşme. Gemini dışında başka bir servis
/// (OpenAI, Claude, Ollama) eklemek için yalnızca bu arayüzü uygulayan yeni bir sınıf yazmak yeterlidir.
/// </summary>
public interface IAiAssistant
{
    string ProviderName { get; }
    bool IsConfigured { get; }

    Task<string> GenerateAsync(string systemPrompt, IReadOnlyList<ChatMessage> messages, CancellationToken ct = default);
}

public class AiException : BusinessException
{
    public AiException(string message, Exception? inner = null) : base(message, inner ?? new Exception(message)) { }
}
