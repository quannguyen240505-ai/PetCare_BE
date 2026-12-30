using System.ComponentModel.DataAnnotations;
using PetCare.API.Entities;

namespace PetCare.API.DTOs.Pets;

public class PetDocumentMetadata
{
    [Required, MaxLength(100)] public string Title { get; init; } = "";
    [Required, RegularExpression("VaccinationCertificate|HealthRecord|Other")] public string Kind { get; init; } = "";
    public Guid? VaccinationId { get; init; }
}

public sealed class PetDocumentUpload : PetDocumentMetadata
{
    [Required] public IFormFile File { get; init; } = null!;
}

public sealed record PetDocumentResponse(Guid Id, Guid? VaccinationId, string Title, string Kind,
    string FileName, string ContentType, int SizeBytes, DateTime UploadedAt, DateTime UpdatedAt, string Version)
{
    public static PetDocumentResponse FromEntity(PetDocument document) => new(document.Id, document.VaccinationId,
        document.Title, document.Kind, document.FileName, document.ContentType, document.SizeBytes,
        document.UploadedAt, document.UpdatedAt, Convert.ToBase64String(document.RowVersion));
}

public sealed class PetVaccinationWrite
{
    [Required, MaxLength(100)] public string VaccineName { get; init; } = "";
    [Required] public DateOnly? AdministeredOn { get; init; }
    public DateOnly? NextDueOn { get; init; }
    [MaxLength(150)] public string? Provider { get; init; }
    [MaxLength(1000)] public string? Notes { get; init; }
}

public sealed record PetVaccinationResponse(Guid Id, string VaccineName, DateOnly AdministeredOn,
    DateOnly? NextDueOn, string? Provider, string? Notes, string Version)
{
    public static PetVaccinationResponse FromEntity(PetVaccination vaccination) => new(vaccination.Id,
        vaccination.VaccineName, vaccination.AdministeredOn, vaccination.NextDueOn, vaccination.Provider,
        vaccination.Notes, Convert.ToBase64String(vaccination.RowVersion));
}

public sealed record PetDocumentFile(byte[] Bytes, string ContentType, string FileName);
