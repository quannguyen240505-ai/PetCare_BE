using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class PetService(IPetRepository pets)
{
    public async Task<IReadOnlyList<PetResponse>> ListAsync(Guid ownerId, CancellationToken cancellationToken) =>
        (await pets.ListOwnedAsync(ownerId, cancellationToken)).Select(PetResponse.FromEntity).ToArray();

    public async Task<PetResponse> GetAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken) =>
        PetResponse.FromEntity(await RequiredAsync(ownerId, petId, cancellationToken));

    public async Task<PetResponse> CreateAsync(Guid ownerId, PetWriteRequest request, CancellationToken cancellationToken)
    {
        Validate(request);
        var now = DateTime.UtcNow;
        var pet = new Pet
        {
            Id = Guid.NewGuid(), OwnerUserId = ownerId, Name = request.Name.Trim(),
            Species = request.Species, CreatedAt = now, UpdatedAt = now
        };
        Apply(pet, request);
        await pets.AddAsync(pet, cancellationToken);
        await pets.SaveAsync(cancellationToken);
        return PetResponse.FromEntity(pet);
    }

    public async Task<PetResponse> UpdateAsync(Guid ownerId, Guid petId, PetWriteRequest request,
        CancellationToken cancellationToken)
    {
        Validate(request);
        var pet = await RequiredAsync(ownerId, petId, cancellationToken);
        Apply(pet, request);
        pet.UpdatedAt = DateTime.UtcNow;
        await pets.SaveAsync(cancellationToken);
        return PetResponse.FromEntity(pet);
    }

    public async Task DeleteAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken)
    {
        var pet = await RequiredAsync(ownerId, petId, cancellationToken);
        pet.DeletedAt = pet.UpdatedAt = DateTime.UtcNow;
        await pets.SaveAsync(cancellationToken);
    }

    private async Task<Pet> RequiredAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken) =>
        await pets.GetOwnedAsync(ownerId, petId, cancellationToken) ??
        throw new AppException("Pet not found.", "PET_NOT_FOUND", StatusCodes.Status404NotFound);

    private static void Validate(PetWriteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) BadInput("Pet name is required.");
        if (request.Species == "Other" && string.IsNullOrWhiteSpace(request.CustomSpecies))
            BadInput("A species name is required when selecting Other.");
        if (request.Species != "Other" && request.CustomSpecies is not null)
            BadInput("A custom species name is only allowed when selecting Other.");
        if (request.CustomSpecies?.Any(char.IsControl) == true)
            BadInput("Custom species names cannot contain control characters.");
        // A birth date is a calendar date in the facility's Vietnam time zone.
        if (request.DateOfBirth is { } date && date > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)))
            BadInput("Date of birth cannot be in the future.");
        if (request.DateOfBirth.HasValue && request.EstimatedAgeMonths.HasValue)
            BadInput("Provide either date of birth or estimated age.");
        if (request.WeightKg is { } weight && decimal.Round(weight, 3) != weight)
            BadInput("Weight may have at most three decimal places.");
        ValidateUrl(request.PhotoUrl);
        ValidateUrl(request.DocumentUrl);
    }

    private static void ValidateUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var value) || value.Scheme != Uri.UriSchemeHttps ||
            value.UserInfo.Length != 0)
            BadInput("Photo and document links must be HTTPS URLs.");
    }

    private static void BadInput(string message) =>
        throw new AppException(message, "INVALID_PET", StatusCodes.Status400BadRequest);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Apply(Pet pet, PetWriteRequest request)
    {
        pet.Name = request.Name.Trim();
        pet.Species = request.Species;
        pet.CustomSpecies = Clean(request.CustomSpecies);
        pet.Breed = Clean(request.Breed);
        pet.Sex = request.Sex;
        pet.DateOfBirth = request.DateOfBirth;
        pet.EstimatedAgeMonths = request.EstimatedAgeMonths;
        pet.WeightKg = request.WeightKg;
        pet.PhotoUrl = Clean(request.PhotoUrl);
        pet.Color = Clean(request.Color);
        pet.IdentifyingMarks = Clean(request.IdentifyingMarks);
        pet.MicrochipNumber = Clean(request.MicrochipNumber);
        pet.IsNeutered = request.IsNeutered;
        pet.DietaryRequirements = Clean(request.DietaryRequirements);
        pet.Allergies = Clean(request.Allergies);
        pet.VaccinationNotes = Clean(request.VaccinationNotes);
        pet.DocumentUrl = Clean(request.DocumentUrl);
        pet.HealthNotes = Clean(request.HealthNotes);
        pet.BehaviorNotes = Clean(request.BehaviorNotes);
        pet.Medications = Clean(request.Medications);
        pet.ParasitePrevention = Clean(request.ParasitePrevention);
        pet.VeterinaryContact = Clean(request.VeterinaryContact);
        pet.CareInstructions = Clean(request.CareInstructions);
    }
}
