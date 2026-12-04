using MongoDB.Bson;

namespace AutoBooks.ViewModels.Account;

public class RegisterViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;

    public string Street { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;

    public ObjectId HomeBranchId { get; set; }
    public List<BranchOptionViewModel> Branches { get; set; } = new();

    public bool AcceptTerms { get; set; }

    public bool PasswordsMatch => !string.IsNullOrEmpty(Password) && Password == ConfirmPassword;
}
