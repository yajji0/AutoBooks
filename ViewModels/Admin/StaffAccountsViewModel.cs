using AutoBooks.Services;
using MongoDB.Bson;
using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Admin;

public class StaffAccountsViewModel
{
    public List<StaffRowViewModel> Rows { get; set; } = new();

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

    public ObjectId? CurrentUserId { get; set; }

    // Set once after creating an account, then cleared.
    public string? TempPassword { get; set; }
    public string? TempPasswordEmail { get; set; }
}

public class StaffRowViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime LastLoginAt { get; set; }

    public bool IsActive => string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase);
}

public class StaffCreateViewModel
{
    [Required(ErrorMessage = "Enter the staff member's name.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter an email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    public string Role { get; set; } = StaffRoles.Librarian;
}
