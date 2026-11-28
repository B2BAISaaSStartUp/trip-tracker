using Microsoft.EntityFrameworkCore;
using TripTracker.Profile.Domain;

namespace TripTracker.Profile.Persistence;

/// <summary>EF Core context for the "profile" schema.</summary>
internal sealed class ProfileDbContext : DbContext
{
    public const string SchemaName = "profile";

    public ProfileDbContext(DbContextOptions<ProfileDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserProfile> Profiles => Set<UserProfile>();

    public DbSet<Avatar> Avatars => Set<Avatar>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfiguration(new UserProfileConfiguration());
        modelBuilder.ApplyConfiguration(new AvatarConfiguration());
    }
}
