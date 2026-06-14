using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RazorDemo.Models;
using RazorDemo.Services;

namespace RazorDemo.Pages;

public class RegisterModel : PageModel
{
    private readonly UserService _userService;

    public RegisterModel(UserService userService)
    {
        _userService = userService;
    }

    [BindProperty]
    public RegisterInputModel Input { get; set; } = new();

    public IActionResult OnGet()
    {
        if (HttpContext.Session.GetString("UserId") != null)
        {
            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var normalizedUsername = Input.Username.Trim();
        var normalizedEmail = Input.Email.Trim();
        if (await _userService.GetUserByUsernameAsync(normalizedUsername) != null || await _userService.GetUserByEmailAsync(normalizedEmail) != null)
        {
            ModelState.AddModelError(string.Empty, "Username hoặc email đã tồn tại.");
            return Page();
        }

        var user = new User
        {
            Username = normalizedUsername,
            Email = normalizedEmail,
            Password = Input.Password,
            Role = "customer"
        };

        var created = await _userService.CreateUserAsync(user);
        if (!created)
        {
            ModelState.AddModelError(string.Empty, "Username hoặc email đã tồn tại.");
            return Page();
        }

        HttpContext.Session.SetString("UserId", user.Id.ToString());
        HttpContext.Session.SetString("Username", user.Username);
        HttpContext.Session.SetString("Role", user.Role);

        return RedirectToPage("/Index");
    }

    public class RegisterInputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập username.")]
        [Display(Name = "Username")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email.")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [RegularExpression(@"^[A-Za-z0-9._%+-]+@gmail\.com$", ErrorMessage = "Vui lòng sử dụng địa chỉ Gmail hợp lệ.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
        [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự.")]
        [Display(Name = "Mật khẩu")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu.")]
        [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
        [Display(Name = "Nhập lại mật khẩu")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}