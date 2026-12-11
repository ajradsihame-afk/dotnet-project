using System.ComponentModel.DataAnnotations;

namespace Hotel.Web.Models;

// Les attributs [Required], [EmailAddress]... valident le formulaire côté client ET côté serveur.

public class RegisterViewModel
{
    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [Display(Name = "Prénom")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [Display(Name = "Nom")]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "L'e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "E-mail invalide.")]
    [Display(Name = "E-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [MinLength(6, ErrorMessage = "6 caractères minimum.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "Les deux mots de passe sont différents.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmer le mot de passe")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required(ErrorMessage = "L'e-mail est obligatoire.")]
    [EmailAddress(ErrorMessage = "E-mail invalide.")]
    [Display(Name = "E-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le mot de passe est obligatoire.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Display(Name = "E-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Le prénom est obligatoire.")]
    [Display(Name = "Prénom")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [Display(Name = "Nom")]
    public string LastName { get; set; } = "";

    [Phone(ErrorMessage = "Téléphone invalide.")]
    [Display(Name = "Téléphone")]
    public string? Phone { get; set; }

    [Display(Name = "Adresse")]
    public string? Address { get; set; }

    [Display(Name = "Ville")]
    public string? City { get; set; }

    [Display(Name = "Pays")]
    public string? Country { get; set; }
}
