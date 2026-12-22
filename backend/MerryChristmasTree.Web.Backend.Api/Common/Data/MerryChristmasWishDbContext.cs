using MerryChristmasTree.Web.Backend.Domain;
using Microsoft.EntityFrameworkCore;

namespace MerryChristmasTree.Web.Backend.Api.Common.Data;

public class MerryChristmasWishDbContext : DbContext
{
    public MerryChristmasWishDbContext(DbContextOptions<MerryChristmasWishDbContext> options) : base(options) { }
    
    public DbSet<Wish> Wishes => Set<Wish>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Wish>(entity =>
        {
            entity.ToTable("wishes"); 

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Text)
                .IsRequired()
                .HasMaxLength(2027);

            entity.Property(e => e.AuthorName)
                .IsRequired()
                .HasMaxLength(15);

            entity.Property(e => e.CreatedAt)
                .IsRequired();
            
            entity.HasIndex(e => e.CreatedAt);
        });
    }
}