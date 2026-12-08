using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Account;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password.")]
    public string? CurrentPassword { get; set; }

    [Required(ErrorMessage = "Enter a new password.")]
    [MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    public string? NewPassword { get; set; }

    [Required(ErrorMessage = "Confirm the new password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    public string? ConfirmPassword { get; set; }
}
