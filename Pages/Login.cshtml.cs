using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RazorDemo.Services;
using RazorDemo.Models;

namespace RazorDemo.Pages;

public class LoginModel : PageModel
{
    private readonly UserService _userService;
    private readonly EmailSenderService _emailSenderService;

    public LoginModel(UserService userService, EmailSenderService emailSenderService)
    {
        _userService = userService;
        _emailSenderService = emailSenderService;
    }

    [BindProperty]
    public string LoginEmail { get; set; } = string.Empty;

    [BindProperty]
    public string LoginPassword { get; set; } = string.Empty;

    public bool IsForgotPasswordAvailable { get; private set; }

    public void OnGet()
    {
        LoadFeatureState();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        LoadFeatureState();
        if (string.IsNullOrWhiteSpace(LoginEmail) || string.IsNullOrWhiteSpace(LoginPassword))
        {
            ModelState.AddModelError(string.Empty, "Vui lòng nhập đầy đủ email và mật khẩu.");
            return Page();
        }


        // Cho phép đăng nhập bằng email hoặc username
        var user = await _userService.GetUserByEmailAsync(LoginEmail);
        if (user == null)
        {
            user = await _userService.GetUserByUsernameAsync(LoginEmail);
        }
        if (user == null || user.Password != LoginPassword) // In real app, hash password
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
            return Page();
        }

        // Store user in session
        HttpContext.Session.SetString("UserId", user.Id.ToString());
        HttpContext.Session.SetString("Username", user.Username);
        HttpContext.Session.SetString("Role", user.Role);

        return RedirectToPage("Index");
    }

    public IActionResult OnPostLogout()
    {
        HttpContext.Session.Clear();
        return RedirectToPage("/Login");
    }

    private void LoadFeatureState()
    {
        IsForgotPasswordAvailable = _emailSenderService.CanSendEmails;
    }
}
