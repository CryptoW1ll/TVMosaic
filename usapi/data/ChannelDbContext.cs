using Microsoft.EntityFrameworkCore;

public class ChannelDbContext : DbContext
{
    public ChannelDbContext(DbContextOptions<ChannelDbContext> options) : base(options)
    {
    }

    // tables in the database
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<ChannelModeration> ChannelModerations => Set<ChannelModeration>();
    public DbSet<ChannelReport> ChannelReports => Set<ChannelReport>();
    public DbSet<ChannelCategoryOverride> ChannelCategoryOverrides => Set<ChannelCategoryOverride>();
    public DbSet<ChannelCategoryAssignment> ChannelCategoryAssignments => Set<ChannelCategoryAssignment>();
    public DbSet<ChannelMetadata> ChannelMetadata => Set<ChannelMetadata>();

    // dotnet ef migrations remove
    // protected override void OnModelCreating(ModelBuilder modelBuilder)
    // {
    //     base.OnModelCreating(modelBuilder); 
    // }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Channel>()
            .HasIndex(channel => channel.TvgId)
            .IsUnique();
        modelBuilder.Entity<ChannelModeration>()
            .HasIndex(moderation => moderation.TvgId)
            .IsUnique();
        modelBuilder.Entity<ChannelReport>()
            .HasIndex(report => new { report.TvgId, report.CreatedAt });
        modelBuilder.Entity<ChannelCategoryOverride>()
            .HasIndex(categoryOverride => categoryOverride.TvgId)
            .IsUnique();
        modelBuilder.Entity<ChannelCategoryAssignment>()
            .HasIndex(assignment => new { assignment.TvgId, assignment.Category })
            .IsUnique();
        modelBuilder.Entity<ChannelCategoryAssignment>()
            .HasIndex(assignment => assignment.TvgId);
    }
}
