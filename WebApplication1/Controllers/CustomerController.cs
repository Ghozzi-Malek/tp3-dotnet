using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public class CustomerController : Controller
{
    private readonly RentalDbContext _db;
    private readonly ILogger<CustomerController> _logger;

    public CustomerController(RentalDbContext db, ILogger<CustomerController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // Méthode 1 : Include charge les entités complètes (toutes les colonnes des deux tables).
    public async Task<IActionResult> Index()
    {
        var query = _db.Customers
            .AsNoTracking()
            .Include(customer => customer.MembershipType)
            .OrderBy(customer => customer.Name);
        _logger.LogInformation("SQL avec Include :\n{Sql}", query.ToQueryString());
        return View(await query.ToListAsync());
    }

    // Méthode 2 : Select ne charge que les colonnes affichées. Aucune entité n'est matérialisée,
    // donc rien n'est suivi par le contexte et AsNoTracking() est inutile ici.
    public async Task<IActionResult> IndexSelect()
    {
        var query = _db.Customers
            .OrderBy(customer => customer.Name)
            .Select(customer => new CustomerListItemViewModel
            {
                Name = customer.Name,
                Email = customer.Email,
                MembershipName = customer.MembershipType!.Name,
                DiscountPercent = customer.MembershipType.DiscountPercent
            });
        _logger.LogInformation("SQL avec Select :\n{Sql}", query.ToQueryString());
        return View(await query.ToListAsync());
    }

    public IActionResult Create()
    {
        LoadMemberships();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Email,MembershipTypeId")] Customer customer)
    {
        // [Required] est sans effet sur un int non nullable : un abonnement vide, absent ou inconnu
        // est détecté ici, avant que la clé étrangère ne provoque une erreur 500.
        if (!await _db.MembershipTypes.AnyAsync(membership => membership.Id == customer.MembershipTypeId))
        {
            ModelState.Remove(nameof(Customer.MembershipTypeId));
            ModelState.AddModelError(nameof(Customer.MembershipTypeId), "Veuillez sélectionner un type d'abonnement valide.");
        }

        if (!ModelState.IsValid)
        {
            LoadMemberships();
            ViewBag.Errors = ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage)
                .ToList();
            return View(customer);
        }

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private void LoadMemberships()
    {
        ViewBag.Memberships = _db.MembershipTypes
            .AsNoTracking()
            .Select(membership => new SelectListItem
            {
                Text = membership.Name,
                Value = membership.Id.ToString()
            })
            .ToList();
    }
}
