namespace RazorDemo.Models;

public class HeaderMainWrapperViewModel
{
    public bool IsAuthenticated { get; init; }

    public string? Username { get; init; }

    public string? Role { get; init; }

    public string? AvatarUrl { get; init; }

    public string UserInitial => string.IsNullOrWhiteSpace(Username)
        ? "U"
        : Username.Substring(0, 1).ToUpperInvariant();
}