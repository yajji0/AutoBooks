using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Account;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your staff email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Enter your password.")]
    public string? Password { get; set; }

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}
