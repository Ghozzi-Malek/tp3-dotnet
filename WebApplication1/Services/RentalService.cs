using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Services;

public class RentalService
{
    private readonly ApplicationDbContext _catalogDb;
    private readonly RentalDbContext _rentalDb;

    public RentalService(ApplicationDbContext catalogDb, RentalDbContext rentalDb)
    {
        _catalogDb = catalogDb;
        _rentalDb = rentalDb;
    }

    public async Task<(bool Success, string? Error)> RentAsync(int movieId, int customerId)
    {
        var customer = await _rentalDb.Customers.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == customerId);
        if (customer is null) return (false, "Client introuvable.");

        var movie = await _catalogDb.Movies.FirstOrDefaultAsync(item => item.Id == movieId);
        if (movie is null) return (false, "Film introuvable.");
        if (!movie.IsAvailable) return (false, "Ce film n'est plus disponible.");

        movie.IsAvailable = false;
        try
        {
            await _catalogDb.SaveChangesAsync();
            _rentalDb.Rentals.Add(new Rental
            {
                MovieId = movieId,
                CustomerId = customerId,
                RentedAt = DateTime.UtcNow
            });
            await _rentalDb.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Rien n'a été enregistré : pas de compensation, sinon on libérerait le film loué par l'autre client.
            return (false, "Le film a été modifié simultanément. Veuillez réessayer.");
        }
        catch (DbUpdateException)
        {
            return await CompensateAsync(movie, "La location n'a pas pu être enregistrée.");
        }
    }

    private async Task<(bool Success, string? Error)> CompensateAsync(Movie movie, string error)
    {
        var trackedMovie = await _catalogDb.Movies.FindAsync(movie.Id);
        if (trackedMovie is not null)
        {
            trackedMovie.IsAvailable = true;
            await _catalogDb.SaveChangesAsync();
        }
        return (false, error);
    }
}
