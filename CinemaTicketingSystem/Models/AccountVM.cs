using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 1: Security — view models (PIC: Yong Qiyuan)
// ============================================================================

// Shared validation rules
public static class Rule
{
    // At least 8 chars with uppercase, lowercase, digit and symbol.
    // Only printable ASCII is allowed (no emoji, spaces or non-English characters).
    public const string Password = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[!-/:-@\[-`{-~])[!-~]{8,100}$";
    public const string PasswordError = "Password must be at least 8 characters with uppercase, lowercase, digit and symbol.";

    // Malaysian mobile number e.g. 0123456789
    public const string Phone = @"^01\d{8,9}$";
    public const string PhoneError = "Invalid phone number (e.g. 0123456789).";

    // Letters (A-Z, accented Latin, Chinese), spaces, apostrophe, hyphen, dot; must start with a letter.
    // Uses explicit \u ranges (not \p{L}) so the same pattern works in the browser's jQuery validation.
    public const string Name = @"^[A-Za-zÀ-ɏ一-鿿][A-Za-zÀ-ɏ一-鿿 '.\-]*$";
    public const string NameError = "Name may only contain letters, spaces and ' - . characters.";
}

public class LoginVM
{
    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember Me")]
    public bool RememberMe { get; set; }

    [Required(ErrorMessage = "Please enter the code shown in the image.")]
    [StringLength(5)]
    public string Captcha { get; set; } = "";
}

public class RegisterVM
{
    [Required, StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    [RegularExpression(Rule.Name, ErrorMessage = Rule.NameError)]
    public string Name { get; set; } = "";

    [Required, EmailAddress, StringLength(100)]
    [Remote("CheckEmail", "Account", ErrorMessage = "Email already registered.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Phone number is required.")]
    [StringLength(15)]
    [RegularExpression(Rule.Phone, ErrorMessage = Rule.PhoneError)]
    public string? Phone { get; set; }

    [Required, DataType(DataType.Password)]
    [RegularExpression(Rule.Password, ErrorMessage = Rule.PasswordError)]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; } = "";

    [Display(Name = "Profile Photo")]
    public IFormFile? Photo { get; set; }
}

public class VerifyEmailVM
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Please enter the OTP.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must be 6 digits.")]
    [Display(Name = "OTP")]
    public string Otp { get; set; } = "";
}

public class ForgotPasswordVM
{
    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";
}

public class ResetPasswordVM
{
    [Required]
    public string Token { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [RegularExpression(Rule.Password, ErrorMessage = Rule.PasswordError)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; } = "";
}

public class ChangePasswordVM
{
    [Required, DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string Current { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [RegularExpression(Rule.Password, ErrorMessage = Rule.PasswordError)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string Confirm { get; set; } = "";
}

public class ProfileVM
{
    // Display only (not posted back)
    public string? Email { get; set; }
    public string? PhotoURL { get; set; }

    [Required, StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    [RegularExpression(Rule.Name, ErrorMessage = Rule.NameError)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Phone number is required.")]
    [StringLength(15)]
    [RegularExpression(Rule.Phone, ErrorMessage = Rule.PhoneError)]
    public string? Phone { get; set; }

    [Display(Name = "Profile Photo")]
    public IFormFile? Photo { get; set; }

    [Display(Name = "Remove current photo")]
    public bool RemovePhoto { get; set; }
}
