using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models;

public class Movie
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom du film est obligatoire.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Le nom du film doit contenir entre 2 et 100 caractères.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Le genre est obligatoire.")]
    public Guid GenreId { get; set; }
    public Genre? Genre { get; set; }
    public bool IsAvailable { get; set; } = true;

    // Jeton de concurrence optimiste. [Timestamp] n'est rempli automatiquement que par SQL Server :
    // avec SQLite, c'est ApplicationDbContext qui renouvelle cette valeur à chaque enregistrement.
    [ConcurrencyCheck]
    public byte[]? RowVersion { get; set; }
}