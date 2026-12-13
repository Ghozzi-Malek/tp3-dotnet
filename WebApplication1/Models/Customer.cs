using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models;

public class Customer
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne doit pas dépasser 100 caractères.")]
    public string Name { get; set; } = "";

    [EmailAddress(ErrorMessage = "Adresse électronique invalide.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Le type d'abonnement est obligatoire.")]
    public int MembershipTypeId { get; set; }
    public MembershipType? MembershipType { get; set; }
    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
}