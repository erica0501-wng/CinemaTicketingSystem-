using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 2: Admin & Member Maintenance — view models (PIC: Yong Qiyuan)
// ============================================================================

public class UserCreateVM
{
    public string Role { get; set; } = Roles.Member;   // Admin / Member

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

public class UserEditVM
{
    public int Id { get; set; }

    // Display only (repopulated from database on POST)
    public string? Email { get; set; }
    public string? Role { get; set; }
    public string? PhotoURL { get; set; }

    [Required, StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    [RegularExpression(Rule.Name, ErrorMessage = Rule.NameError)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Phone number is required.")]
    [StringLength(15)]
    [RegularExpression(Rule.Phone, ErrorMessage = Rule.PhoneError)]
    public string? Phone { get; set; }

    [Display(Name = "Email Verified")]
    public bool IsEmailVerified { get; set; }   // Member only

    [Display(Name = "Profile Photo")]
    public IFormFile? Photo { get; set; }

    [Display(Name = "Remove current photo")]
    public bool RemovePhoto { get; set; }
}

// Simple server-side paging (search + sort + paging via AJAX)
public class PagedList<T>
{
    public List<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalCount / PageSize));
    public int From => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int To => Math.Min(Page * PageSize, TotalCount);

    public static PagedList<T> Create(IQueryable<T> query, int page, int pageSize)
    {
        int total = query.Count();
        int pages = Math.Max(1, (int)Math.Ceiling((double)total / pageSize));
        page = Math.Clamp(page, 1, pages);

        return new()
        {
            Items = query.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
        };
    }
}
