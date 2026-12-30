using System.ComponentModel.DataAnnotations;
using PetCare.API.Entities;

namespace PetCare.API.DTOs.Pets;

public sealed class PetWriteRequest
{
    [Required, MaxLength(100)] public string Name { get; init; } = string.Empty;
    [Required, RegularExpression("^(Dog|Cat|Rabbit|Hamster|Bird|Turtle|Fish|GuineaPig|Ferret|Other)$")]
    public string Species { get; init; } = string.Empty;
    [MaxLength(80)] public string? CustomSpecies { get; init; }
    [MaxLength(100)] public string? Breed { get; init; }
    [RegularExpression("^(Male|Female|Unknown)$")] public string? Sex { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    [Range(0, 360)] public int? EstimatedAgeMonths { get; init; }
    [Range(typeof(decimal), "0.001", "250", ParseLimitsInInvariantCulture = true)]
    public decimal? WeightKg { get; init; }
    [MaxLength(500)] public string? PhotoUrl { get; init; }
    [MaxLength(100)] public string? Color { get; init; }
    [MaxLength(500)] public string? IdentifyingMarks { get; init; }
    [MaxLength(100)] public string? MicrochipNumber { get; init; }
    public bool? IsNeutered { get; init; }
    [MaxLength(1000)] public string? DietaryRequirements { get; init; }
    [MaxLength(1000)] public string? Allergies { get; init; }
    [MaxLength(2000)] public string? VaccinationNotes { get; init; }
    [MaxLength(500)] public string? DocumentUrl { get; init; }
    [MaxLength(2000)] public string? HealthNotes { get; init; }
    [MaxLength(1000)] public string? BehaviorNotes { get; init; }
    [MaxLength(1000)] public string? Medications { get; init; }
    [MaxLength(1000)] public string? ParasitePrevention { get; init; }
    [MaxLength(500)] public string? VeterinaryContact { get; init; }
    [MaxLength(2000)] public string? CareInstructions { get; init; }
}

public sealed record PetResponse(
    Guid Id, Guid OwnerUserId, string Name, string Species, string? CustomSpecies, string? Breed, string? Sex,
    DateOnly? DateOfBirth, int? EstimatedAgeMonths, decimal? WeightKg, string? PhotoUrl,
    string? Color, string? IdentifyingMarks, string? MicrochipNumber, bool? IsNeutered,
    string? DietaryRequirements, string? Allergies, string? VaccinationNotes, string? DocumentUrl,
    string? HealthNotes, string? BehaviorNotes, string? Medications, string? ParasitePrevention,
    string? VeterinaryContact, string? CareInstructions, DateTime CreatedAt, DateTime UpdatedAt, bool HasUploadedPhoto = false)
{
    public static PetResponse FromEntity(Pet pet) => new(
        pet.Id, pet.OwnerUserId, pet.Name, pet.Species, pet.CustomSpecies, pet.Breed, pet.Sex,
        pet.DateOfBirth, pet.EstimatedAgeMonths, pet.WeightKg, pet.PhotoUrl,
        pet.Color, pet.IdentifyingMarks, pet.MicrochipNumber, pet.IsNeutered,
        pet.DietaryRequirements, pet.Allergies, pet.VaccinationNotes, pet.DocumentUrl,
        pet.HealthNotes, pet.BehaviorNotes, pet.Medications, pet.ParasitePrevention,
        pet.VeterinaryContact, pet.CareInstructions, pet.CreatedAt, pet.UpdatedAt, pet.PhotoStorageId.HasValue);
}
