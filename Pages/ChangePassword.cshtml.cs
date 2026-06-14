using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RazorDemo.Services;

namespace RazorDemo.Pages;

public class ChangePasswordModel : PageModel
{
    private readonly UserService _userService;

    public ChangePasswordModel(UserService userService)
    {
        _userService = userService;
    }

    [BindProperty]
    public ChangePasswordInputModel Input { get; set; } = new();

    public string StatusMessage { get; private set; } = string.Empty;

    public bool IsSuccess { get; private set; }

    public IActionResult OnGet()
    {
        if (HttpContext.Session.GetString("UserId") == null)
        {
            return RedirectToPage("/Login");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (HttpContext.Session.GetString("UserId") == null)
        {
            return RedirectToPage("/Login");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!int.TryParse(HttpContext.Session.GetString("UserId"), out var userId))
        {
            HttpContext.Session.Clear();
            return RedirectToPage("/Login");
        }

        var changed = await _userService.ChangePasswordAsync(userId, Input.CurrentPassword, Input.NewPassword);
        if (!changed)
        {
            StatusMessage = "Mật khẩu hiện tại không đúng.";
            IsSuccess = false;
            return Page();
        }

        StatusMessage = "Đổi mật khẩu thành công.";
        IsSuccess = true;
        ModelState.Clear();
        Input = new ChangePasswordInputModel();
        return Page();
    }

    public class ChangePasswordInputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
        [Display(Name = "Mật khẩu hiện tại")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
        [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự.")]
        [Display(Name = "Mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
        [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
        [Display(Name = "Nhập lại mật khẩu mới")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}