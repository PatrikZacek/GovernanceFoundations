namespace PriceDesk.Shared.Ai;

public sealed class OllamaSettings
{
    public string? Model { get; }
    public Uri Endpoint { get; }
    public bool Enabled => !string.IsNullOrWhiteSpace(Model);

    public OllamaSettings(string? model, string? url)
    {
        Model = model;
        var baseUri = new Uri(url ?? "http://127.0.0.1:11434", UriKind.Absolute);
        if (!baseUri.IsLoopback || baseUri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(baseUri.UserInfo))
        {
            throw new ArgumentException("This sample only connects to a local Ollama endpoint.", nameof(url));
        }
        Endpoint = new Uri(baseUri, "/api/chat");
    }
}
