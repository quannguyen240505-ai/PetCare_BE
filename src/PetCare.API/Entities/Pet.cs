namespace PetCare.API.Entities;

public sealed class Pet
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public User Owner { get; set; } = null!;
    public required string Name { get; set; }
    public required string Species { get; set; }
    public string? CustomSpecies { get; set; }
    public string? Breed { get; set; }
    public string? Sex { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public int? EstimatedAgeMonths { get; set; }
    public decimal? WeightKg { get; set; }
    public string? PhotoUrl { get; set; }
    public Guid? PhotoStorageId { get; set; }
    public string? Color { get; set; }
    public string? IdentifyingMarks { get; set; }
    public string? MicrochipNumber { get; set; }
    public bool? IsNeutered { get; set; }
    public string? DietaryRequirements { get; set; }
    public string? Allergies { get; set; }
    public string? VaccinationNotes { get; set; }
    public string? DocumentUrl { get; set; }
    public string? HealthNotes { get; set; }
    public string? BehaviorNotes { get; set; }
    public string? Medications { get; set; }
    public string? ParasitePrevention { get; set; }
    public string? VeterinaryContact { get; set; }
    public string? CareInstructions { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
