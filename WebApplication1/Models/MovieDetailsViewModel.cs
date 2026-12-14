namespace WebApplication1.Models;

public class MovieDetailsViewModel
{
    public Movie Movie { get; set; } = new();
    public List<MovieReview> Reviews { get; set; } = [];
    public double AverageRating { get; set; }
    public bool ReviewsAvailable { get; set; } = true;
}
