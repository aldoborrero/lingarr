using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;

namespace Lingarr.Core.Configuration;

public class ArrInstanceConfiguration : IEntityTypeConfiguration<ArrInstance>
{
    public void Configure(EntityTypeBuilder<ArrInstance> builder)
    {
        // Persist the kind as the lowercase discriminator ("sonarr"/"radarr") so it stays
        // readable and matches the seed/backfill SQL in the M0019 migration.
        builder.Property(a => a.Kind)
            .HasMaxLength(16)
            .HasConversion(
                value => value.ToString().ToLowerInvariant(),
                value => System.Enum.Parse<ArrKind>(value, true));

        builder.Property(a => a.Name).HasMaxLength(255);
    }
}
