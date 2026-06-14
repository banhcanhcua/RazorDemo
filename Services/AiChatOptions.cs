namespace RazorDemo.Services;

public sealed class AiChatOptions
{
    public const string SectionName = "AiChat";

    public bool Enabled { get; set; }

    public string Provider { get; set; } = "Gemini";

    public string Model { get; set; } = "gemini-2.0-flash";

    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com";
}