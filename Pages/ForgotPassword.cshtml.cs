using System.Security.Cryptography;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RazorDemo.Services;

namespace RazorDemo.Pages;

public class ForgotPasswordModel : PageModel
{
    private const string PendingPasswordResetSessionKey = "PendingPasswordReset";
    private readonly UserService _userService;
    private readonly EmailSenderService _emailSenderService;

    public ForgotPasswordModel(UserService userService, EmailSenderService emailSenderService)
    {
        _userService = userService;
        _emailSenderService = emailSenderService;
    }

    public ForgotPasswordRequestInputModel RequestInput { get; set; } = new();

    public ForgotPasswordResetInputModel ResetInput { get; set; } = new();

    [BindProperty]
    public string? VerificationCode { get; set; }

    public string StatusMessage { get; private set; } = string.Empty;

    public bool IsSuccess { get; private set; }

    public bool IsVerificationStep { get; private set; }

    public string PendingEmail { get; private set; } = string.Empty;

    public bool IsFeatureAvailable { get; private set; }

    public IActionResult OnGet()
    {
        if (HttpContext.Session.GetString("UserId") != null)
        {
            return RedirectToPage("/Index");
        }

        LoadFeatureState();
        LoadPendingResetState();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(ForgotPasswordRequestInputModel RequestInput)
    {
        LoadFeatureState();
        if (!IsFeatureAvailable)
        {
            StatusMessage = "Tinh nang quen mat khau hien chua kha dung vi he thong chua duoc cau hinh SMTP.";
            IsSuccess = false;
            return Page();
        }

        this.RequestInput = RequestInput;
        if (!TryValidateModel(this.RequestInput, nameof(RequestInput)))
        {
            return Page();
        }

        ClearPendingReset();

        var identity = this.RequestInput.UsernameOrEmail.Trim();
        var email = this.RequestInput.Email.Trim();
        var user = await _userService.GetUserByUsernameOrEmailAsync(identity);
        if (user == null || !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            StatusMessage = "Khong tim thay tai khoan khop voi thong tin ban da nhap.";
            IsSuccess = false;
            return Page();
        }

        var verificationCode = GenerateVerificationCode();
        var pendingReset = new PendingPasswordResetState
        {
            UserId = user.Id,
            Username = user.Username,
            Email = user.Email,
            VerificationCode = verificationCode,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
        };

        try
        {
            await _emailSenderService.SendPasswordResetCodeAsync(user.Email, user.Username, verificationCode);
        }
        catch (InvalidOperationException exception)
        {
            StatusMessage = exception.Message;
            IsSuccess = false;
            return Page();
        }
        catch
        {
            StatusMessage = "Email khong ton tai hoac khong the nhan ma xac minh. Vui long kiem tra lai.";
            IsSuccess = false;
            return Page();
        }

        SavePendingReset(pendingReset);
        IsVerificationStep = true;
        PendingEmail = pendingReset.Email;
        StatusMessage = "Ma xac minh dat lai mat khau da duoc gui. Vui long nhap ma va mat khau moi.";
        IsSuccess = true;
        return Page();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(ForgotPasswordResetInputModel ResetInput)
    {
        LoadFeatureState();
        if (!IsFeatureAvailable)
        {
            StatusMessage = "Tinh nang quen mat khau hien chua kha dung vi he thong chua duoc cau hinh SMTP.";
            IsSuccess = false;
            IsVerificationStep = false;
            return Page();
        }

        this.ResetInput = ResetInput;
        if (!TryValidateModel(this.ResetInput, nameof(ResetInput)))
        {
            LoadPendingResetState();
            IsVerificationStep = true;
            return Page();
        }

        var pendingReset = GetPendingReset();
        if (pendingReset == null)
        {
            StatusMessage = "Phien dat lai mat khau da het han. Vui long yeu cau ma moi.";
            IsSuccess = false;
            return Page();
        }

        IsVerificationStep = true;
        PendingEmail = pendingReset.Email;

        if (pendingReset.ExpiresAtUtc < DateTime.UtcNow)
        {
            ClearPendingReset();
            StatusMessage = "Ma xac minh da het han. Vui long yeu cau ma moi.";
            IsSuccess = false;
            IsVerificationStep = false;
            return Page();
        }

        if (string.IsNullOrWhiteSpace(VerificationCode) || !string.Equals(VerificationCode.Trim(), pendingReset.VerificationCode, StringComparison.Ordinal))
        {
            StatusMessage = "Ma xac minh khong dung.";
            IsSuccess = false;
            return Page();
        }

        var resetSuccess = await _userService.UpdatePasswordAsync(pendingReset.UserId, this.ResetInput.NewPassword);
        if (!resetSuccess)
        {
            ClearPendingReset();
            StatusMessage = "Khong tim thay tai khoan de cap nhat mat khau.";
            IsSuccess = false;
            IsVerificationStep = false;
            return Page();
        }

        ClearPendingReset();
        StatusMessage = "Dat lai mat khau thanh cong. Ban co the dang nhap ngay bay gio.";
        IsSuccess = true;
        ModelState.Clear();
        RequestInput = new ForgotPasswordRequestInputModel();
        ResetInput = new ForgotPasswordResetInputModel();
        VerificationCode = null;
        IsVerificationStep = false;
        return Page();
    }

    public class ForgotPasswordRequestInputModel
    {
        [Required(ErrorMessage = "Vui lòng nhập username hoặc email.")]
        [Display(Name = "Username hoặc email")]
        public string UsernameOrEmail { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email đã đăng ký.")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [RegularExpression(@"^[A-Za-z0-9._%+-]+@gmail\.com$", ErrorMessage = "Vui lòng sử dụng địa chỉ Gmail hợp lệ.")]
        [Display(Name = "Email đã đăng ký")]
        public string Email { get; set; } = string.Empty;
    }

    public class ForgotPasswordResetInputModel
    {

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
        [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự.")]
        [Display(Name = "Mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
        [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
        [Display(Name = "Nhập lại mật khẩu mới")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    private void LoadPendingResetState()
    {
        var pendingReset = GetPendingReset();
        if (pendingReset == null)
        {
            return;
        }

        if (pendingReset.ExpiresAtUtc < DateTime.UtcNow)
        {
            ClearPendingReset();
            return;
        }

        IsVerificationStep = true;
        PendingEmail = pendingReset.Email;
    }

    private void LoadFeatureState()
    {
        IsFeatureAvailable = _emailSenderService.CanSendEmails;
    }

    private PendingPasswordResetState? GetPendingReset()
    {
        var json = HttpContext.Session.GetString(PendingPasswordResetSessionKey);
        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<PendingPasswordResetState>(json);
    }

    private void SavePendingReset(PendingPasswordResetState pendingReset)
    {
        HttpContext.Session.SetString(PendingPasswordResetSessionKey, JsonSerializer.Serialize(pendingReset));
    }

    private void ClearPendingReset()
    {
        HttpContext.Session.Remove(PendingPasswordResetSessionKey);
    }

    private static string GenerateVerificationCode()
    {
        return RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    }

    private sealed class PendingPasswordResetState
    {
        public int UserId { get; init; }

        public string Username { get; init; } = string.Empty;

        public string Email { get; init; } = string.Empty;

        public string VerificationCode { get; init; } = string.Empty;

        public DateTime ExpiresAtUtc { get; init; }
    }
}