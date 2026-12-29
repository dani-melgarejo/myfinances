using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZZApp.Infrastructure.Identity;

namespace ZZApp.Infrastructure.Persistence.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder)
    {
        builder.HasData(new IdentityRole<Guid>
        {
            Id = new Guid("7d3c1f0a-5b0e-4c57-9a52-2f6f0b8f4a11"),
            Name = Roles.Admin,
            NormalizedName = Roles.Admin.ToUpperInvariant(),
            ConcurrencyStamp = "c1a9e6d2-3f47-4b8e-8d15-6e0a9b7c2d34"
        });
    }
}
