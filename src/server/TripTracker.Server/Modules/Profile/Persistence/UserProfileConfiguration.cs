using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripTracker.Profile.Domain;

namespace TripTracker.Profile.Persistence;

internal sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("profiles");

        // One profile per user: the user id is the key.
        builder.HasKey(p => p.UserId);

        builder.Property(p => p.UserId).ValueGeneratedNever();
        builder.Property(p => p.Bio).HasMaxLength(UserProfile.BioMaxLength);
        builder.Property(p => p.UpdatedAt).IsRequired();
    }
}
