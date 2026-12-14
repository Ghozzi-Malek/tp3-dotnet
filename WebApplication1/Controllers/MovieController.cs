using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

[Route("Movie")]
public class MovieController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly RentalService _rentalService;
    private readonly IReviewRepository _reviews;

    public MovieController(ApplicationDbContext db, RentalService rentalService, IReviewRepository reviews)
    {
        _db = db;
        _rentalService = rentalService;
        _reviews = reviews;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index(string sortOrder = "name_asc", int page = 1, int pageSize = 5)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 5;

        IQueryable<Movie> query = _db.Movies.AsNoTracking().Include(movie => movie.Genre);
        query = sortOrder switch
        {
            "name_desc" => query.OrderByDescending(movie => movie.Name),
            "genre_asc" => query.OrderBy(movie => movie.Genre!.Name),
            "genre_desc" => query.OrderByDescending(movie => movie.Genre!.Name),
            _ => query.OrderBy(movie => movie.Name)
        };

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var movies = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewData["SortOrder"] = sortOrder;
        ViewData["Page"] = page;
        ViewData["PageSize"] = pageSize;
        ViewData["TotalPages"] = totalPages;
        ViewData["NameSort"] = sortOrder == "name_asc" ? "name_desc" : "name_asc";
        ViewData["GenreSort"] = sortOrder == "genre_asc" ? "genre_desc" : "genre_asc";

        return View(movies);
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var movie = await _db.Movies.AsNoTracking()
            .Include(item => item.Genre)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (movie is null) return NotFound();

        var model = new MovieDetailsViewModel { Movie = movie };
        try
        {
            model.Reviews = await _reviews.GetByMovieAsync(id);
            model.AverageRating = await _reviews.GetAverageRatingAsync(id);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            // Le catalogue reste consultable même si MongoDB est arrêté.
            model.ReviewsAvailable = false;
        }
        return View(model);
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create()
    {
        await PopulateGenresAsync();
        return View();
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,GenreId")] Movie movie)
    {
        await ValidateGenreAsync(movie.GenreId);
        if (!ModelState.IsValid)
        {
            await PopulateGenresAsync(movie.GenreId);
            return View(movie);
        }

        movie.IsAvailable = true;
        _db.Movies.Add(movie);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var movie = await _db.Movies.FindAsync(id);
        if (movie is null) return NotFound();
        await PopulateGenresAsync(movie.GenreId);
        return View(movie);
    }

    [HttpPost("Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,GenreId,IsAvailable,RowVersion")] Movie movie)
    {
        if (id != movie.Id) return NotFound();
        await ValidateGenreAsync(movie.GenreId);
        if (!ModelState.IsValid)
        {
            await PopulateGenresAsync(movie.GenreId);
            return View(movie);
        }

        _db.Movies.Update(movie);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "Ce film a été modifié ou supprimé entre-temps. Rechargez la page avant de recommencer.");
            await PopulateGenresAsync(movie.GenreId);
            return View(movie);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Delete/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var movie = await _db.Movies.AsNoTracking()
            .Include(item => item.Genre)
            .FirstOrDefaultAsync(item => item.Id == id);
        return movie is null ? NotFound() : View(movie);
    }

    [HttpPost("Delete/{id:int}")]
    [ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var movie = await _db.Movies.FindAsync(id);
        if (movie is null) return NotFound();
        _db.Movies.Remove(movie);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("released/{year:int:length(4)}/{month:int:range(1,12)}")]
    [HttpGet("released/{year:int:length(4)}")]
    public IActionResult ByRelease(int year, int? month)
        => Content(month.HasValue
            ? $"Movies released in {month:D2}/{year}"
            : $"Movies released in {year}");

    [HttpGet("CustomerDetails/{id:int}")]
    public IActionResult CustomerDetails(int id)
    {
        var customer = GetCustomers().FirstOrDefault(item => item.Id == id);
        return Content(customer?.Name ?? "Client introuvable");
    }

    [HttpGet("ViewModel")]
    public async Task<IActionResult> ViewModelExample()
    {
        var movie = await _db.Movies.AsNoTracking()
            .Include(item => item.Genre)
            .FirstOrDefaultAsync();

        if (movie is null)
        {
            movie = new Movie { Id = 1, Name = "No movie in database" };
        }

        var model = new MovieCustomerViewModel
        {
            Movie = movie,
            Customers = GetCustomers()
        };
        return View(model);
    }

    [HttpPost("Rent/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rent(int id, int customerId)
    {
        var result = await _rentalService.RentAsync(id, customerId);
        if (!result.Success)
        {
            TempData["RentalError"] = result.Error;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("Review/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(int id, int rating, string? comment, string? language, string? tags, bool spoiler)
    {
        // MongoDB n'a pas de clé étrangère vers le catalogue : c'est à l'application de vérifier le film.
        if (!await _db.Movies.AnyAsync(movie => movie.Id == id)) return NotFound();

        if (rating < 1 || rating > 5)
        {
            TempData["ReviewError"] = "La note doit être comprise entre 1 et 5.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var review = new MovieReview
        {
            MovieId = id,
            Rating = rating,
            Comment = comment ?? "",
            Language = language,
            Spoiler = spoiler,
            Tags = (tags ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
        try
        {
            await _reviews.InsertAsync(review);
        }
        catch (Exception exception) when (exception is MongoException or TimeoutException)
        {
            TempData["ReviewError"] = "L'avis n'a pas pu être enregistré : le service des avis est indisponible.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    // [Required] est sans effet sur un Guid non nullable : un genre vide, absent ou inconnu
    // est détecté ici, avant que la clé étrangère ne provoque une erreur 500.
    private async Task ValidateGenreAsync(Guid genreId)
    {
        if (await _db.Genres.AnyAsync(genre => genre.Id == genreId)) return;
        ModelState.Remove(nameof(Movie.GenreId));
        ModelState.AddModelError(nameof(Movie.GenreId), "Veuillez sélectionner un genre valide.");
    }

    private async Task PopulateGenresAsync(Guid selectedGenreId = default)
    {
        var genres = await _db.Genres.AsNoTracking().OrderBy(genre => genre.Name).ToListAsync();
        ViewBag.Genres = new SelectList(genres, "Id", "Name", selectedGenreId);
    }

    private static List<Customer> GetCustomers()
        => new()
        {
            new Customer { Id = 1, Name = "Ahmed" },
            new Customer { Id = 2, Name = "Meriem" },
            new Customer { Id = 3, Name = "Yassine" }
        };
}