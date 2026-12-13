using MongoDB.Bson;
using MongoDB.Driver;
using WebApplication1.Models;

namespace WebApplication1.Services;

public interface IReviewRepository
{
    Task<List<MovieReview>> GetByMovieAsync(int movieId);
    Task InsertAsync(MovieReview review);
    Task<double> GetAverageRatingAsync(int movieId);
}

public class ReviewRepository : IReviewRepository
{
    private readonly IMongoCollection<MovieReview> _reviews;

    public ReviewRepository(IConfiguration configuration)
    {
        var mongo = configuration.GetSection("MongoDb");
        var client = new MongoClient(mongo["ConnectionString"]);
        var database = client.GetDatabase(mongo["DatabaseName"] ?? "CinemaReviews");
        _reviews = database.GetCollection<MovieReview>("reviews");
    }

    public async Task<List<MovieReview>> GetByMovieAsync(int movieId)
    {
        var reviews = await _reviews.Find(review => review.MovieId == movieId)
            .SortByDescending(review => review.CreatedAt)
            .ToListAsync();
        return reviews;
    }

    public Task InsertAsync(MovieReview review) => _reviews.InsertOneAsync(review);

    public async Task<double> GetAverageRatingAsync(int movieId)
    {
        var averagePipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument("MovieId", movieId)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "average", new BsonDocument("$avg", "$Rating") }
            })
        };
        var result = await _reviews.Aggregate<BsonDocument>(averagePipeline).FirstOrDefaultAsync();
        return result?.GetValue("average", 0).ToDouble() ?? 0;
    }
}
