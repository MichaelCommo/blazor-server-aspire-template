using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Project.Data.Jobs;

/// <summary>When a background job last finished. One row per job, updated each time.</summary>
public class JobRun
{
    public required string Name { get; init; }

    public DateTimeOffset LastRanAt { get; set; }
}

public sealed class JobRunConfiguration : IEntityTypeConfiguration<JobRun>
{
    public void Configure(EntityTypeBuilder<JobRun> builder)
    {
        builder.HasKey(run => run.Name);
        builder.Property(run => run.Name).HasMaxLength(100);
    }
}
