using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models;

public class Genre
{
    public Guid Id { get; set; }
    [Required, StringLength(100, MinimumLength = 2, ErrorMessage = "Le nom du genre doit contenir entre 2 et 100 caractères.")]
    public string Name { get; set; } = "";
    public ICollection<Movie> Movies { get; set; } = new List<Movie>();
}
