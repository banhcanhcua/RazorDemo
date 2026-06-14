using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RazorDemo.Models;
using RazorDemo.Services;

namespace RazorDemo.Pages;

public class ProfileModel : PageModel
{
    private readonly UserService _userService;
    private readonly UserAvatarStorageService _userAvatarStorageService;

    public ProfileModel(UserService userService, UserAvatarStorageService userAvatarStorageService)
    {
        _userService = userService;
        _userAvatarStorageService = userAvatarStorageService;
    }

    [BindProperty]
    public IFormFile? AvatarFile { get; set; }

    public User CurrentUser { get; private set; } = new();

    public string? AvatarUrl { get; private set; }

    public string StatusMessage { get; private set; } = string.Empty;

    public bool IsSuccess { get; private set; }

    public string Initial => string.IsNullOrWhiteSpace(CurrentUser.Username)
        ? "U"
        : CurrentUser.Username.Substring(0, 1).ToUpperInvariant();

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await LoadCurrentUserAsync();
        if (user == null)
        {
            return RedirectToPage("/Login");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostUploadAvatarAsync()
    {
        var user = await LoadCurrentUserAsync();
        if (user == null)
        {
            return RedirectToPage("/Login");
        }

        if (AvatarFile == null || AvatarFile.Length == 0)
        {
            StatusMessage = "Vui lòng chọn một ảnh đại diện để tải lên.";
            IsSuccess = false;
            return Page();
        }

        try
        {
            AvatarUrl = await _userAvatarStorageService.SaveAvatarAsync(user.Id, AvatarFile, HttpContext.RequestAborted);
            StatusMessage = "Cập nhật ảnh đại diện thành công.";
            IsSuccess = true;
        }
        catch (InvalidOperationException exception)
        {
            AvatarUrl = _userAvatarStorageService.GetAvatarUrl(user.Id);
            StatusMessage = exception.Message;
            IsSuccess = false;
        }

        return Page();
    }

    private async Task<User?> LoadCurrentUserAsync()
    {
        var userIdValue = HttpContext.Session.GetString("UserId");
        if (!int.TryParse(userIdValue, out var userId))
        {
            return null;
        }

        var user = await _userService.GetUserByIdAsync(userId);
        if (user == null)
        {
            HttpContext.Session.Clear();
            return null;
        }

        CurrentUser = user;
        AvatarUrl = _userAvatarStorageService.GetAvatarUrl(user.Id);
        return user;
    }
}