using Microsoft.AspNetCore.Identity;

namespace ZZApp.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    public string Name { get; set; } = string.Empty;
}