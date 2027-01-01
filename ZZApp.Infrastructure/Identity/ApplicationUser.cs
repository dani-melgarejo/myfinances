using Microsoft.AspNetCore.Identity;

namespace ZZApp.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public string Name { get; set; } = string.Empty;
}