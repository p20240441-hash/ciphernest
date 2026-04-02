using Microsoft.AspNetCore.Identity;

namespace CipherNest.Web.Models;

public sealed class ApplicationUser : IdentityUser
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}
