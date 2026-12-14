using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Models;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Movie>()
            .HasOne(movie => movie.Genre)
            .WithMany(genre => genre.Movies)
            .HasForeignKey(movie => movie.GenreId)
            .OnDelete(DeleteBehavior.Restrict);

        var seedPath = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "genres.json");
        var genres = File.Exists(seedPath)
            ? JsonSerializer.Deserialize<List<Genre>>(File.ReadAllText(seedPath),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []
            : [];
        modelBuilder.Entity<Genre>().HasData(genres);

        var action = Guid.Parse("84ca0bcd-082c-49cb-aa77-ea2f1f5f8285");
        var scienceFiction = Guid.Parse("3f2b8c4e-5a1d-4e7b-9c60-1d2e3f4a5b6c");
        modelBuilder.Entity<Movie>().HasData(
            new Movie { Id = 1, Name = "Inception", GenreId = scienceFiction, IsAvailable = true },
            new Movie { Id = 2, Name = "Gladiator", GenreId = action, IsAvailable = true },
            new Movie { Id = 3, Name = "Interstellar", GenreId = scienceFiction, IsAvailable = true });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RenewMovieVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        RenewMovieVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    // L'ancienne version reste dans le WHERE de l'UPDATE : si un autre utilisateur a modifié
    // le film entre-temps, aucune ligne ne correspond et EF lève DbUpdateConcurrencyException.
    private void RenewMovieVersions()
    {
        var entries = ChangeTracker.Entries<Movie>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified);
        foreach (var entry in entries)
        {
            entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
        }
    }

    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Genre> Genres => Set<Genre>();
}