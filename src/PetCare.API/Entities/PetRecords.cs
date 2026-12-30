namespace PetCare.API.Entities;

public sealed class PetDocument
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public Guid? VaccinationId { get; set; }
    public string Title { get; set; } = "";
    public string Kind { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public int SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public PetDocumentContent Content { get; set; } = null!;
}

public sealed class PetDocumentContent
{
    public Guid PetDocumentId { get; set; }
    public byte[] Bytes { get; set; } = [];
}

public sealed class PetVaccination
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public string VaccineName { get; set; } = "";
    public DateOnly AdministeredOn { get; set; }
    public DateOnly? NextDueOn { get; set; }
    public string? Provider { get; set; }
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
