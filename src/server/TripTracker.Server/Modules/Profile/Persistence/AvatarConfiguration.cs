using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TripTracker.Profile.Domain;

namespace TripTracker.Profile.Persistence;

internal sealed class AvatarConfiguration : IEntityTypeConfiguration<Avatar>
{
    public void Configure(EntityTypeBuilder<Avatar> builder)
    {
        builder.ToTable("avatars");

        // One avatar per user: the user id is the key.
        builder.HasKey(a => a.UserId);

        builder.Property(a => a.UserId).ValueGeneratedNever();
        builder.Property(a => a.Content).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(Avatar.ContentTypeMaxLength).IsRequired();
        builder.Property(a => a.UpdatedAt).IsRequired();
    }
}
