using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;

namespace PetCare.API.Data.Configurations;

public sealed class PetDocumentConfiguration : IEntityTypeConfiguration<PetDocument>
{
    public void Configure(EntityTypeBuilder<PetDocument> builder)
    {
        builder.ToTable("PetDocuments", table =>
        {
            table.HasCheckConstraint("CK_PetDocuments_Kind", "[Kind] IN ('VaccinationCertificate','HealthRecord','Other')");
            table.HasCheckConstraint("CK_PetDocuments_ContentType", "[ContentType] IN ('application/pdf','image/webp')");
            table.HasCheckConstraint("CK_PetDocuments_Size", "[SizeBytes] BETWEEN 1 AND 5242880");
            table.HasCheckConstraint("CK_PetDocuments_VaccinationKind", "[VaccinationId] IS NULL OR [Kind] = 'VaccinationCertificate'");
        });
        builder.HasOne(document => document.Pet).WithMany().HasForeignKey(document => document.PetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PetVaccination>().WithMany().HasForeignKey(document => new { document.PetId, document.VaccinationId })
            .HasPrincipalKey(vaccination => new { vaccination.PetId, vaccination.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(document => document.Content).WithOne().HasForeignKey<PetDocumentContent>(content => content.PetDocumentId);
        builder.HasIndex(document => new { document.PetId, document.UploadedAt });
        builder.Property(document => document.Title).HasMaxLength(100);
        builder.Property(document => document.Kind).HasMaxLength(24).IsUnicode(false);
        builder.Property(document => document.FileName).HasMaxLength(120);
        builder.Property(document => document.ContentType).HasMaxLength(24).IsUnicode(false);
        builder.Property(document => document.RowVersion).IsRowVersion();
        builder.Property(document => document.UploadedAt).HasConversion<UtcDateTimeConverter>();
        builder.Property(document => document.UpdatedAt).HasConversion<UtcDateTimeConverter>();
    }
}

public sealed class PetDocumentContentConfiguration : IEntityTypeConfiguration<PetDocumentContent>
{
    public void Configure(EntityTypeBuilder<PetDocumentContent> builder)
    {
        builder.ToTable("PetDocumentContents", table => table.HasCheckConstraint(
            "CK_PetDocumentContents_Size", "DATALENGTH([Bytes]) BETWEEN 1 AND 5242880"));
        builder.HasKey(content => content.PetDocumentId);
        builder.Property(content => content.Bytes).HasColumnType("varbinary(max)");
    }
}

public sealed class PetVaccinationConfiguration : IEntityTypeConfiguration<PetVaccination>
{
    public void Configure(EntityTypeBuilder<PetVaccination> builder)
    {
        builder.ToTable("PetVaccinations", table => table.HasCheckConstraint(
            "CK_PetVaccinations_NextDueOn", "[NextDueOn] IS NULL OR [NextDueOn] > [AdministeredOn]"));
        builder.HasOne(vaccination => vaccination.Pet).WithMany().HasForeignKey(vaccination => vaccination.PetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(vaccination => new { vaccination.PetId, vaccination.AdministeredOn });
        builder.Property(vaccination => vaccination.VaccineName).HasMaxLength(100);
        builder.Property(vaccination => vaccination.Provider).HasMaxLength(150);
        builder.Property(vaccination => vaccination.Notes).HasMaxLength(1000);
        builder.Property(vaccination => vaccination.RowVersion).IsRowVersion();
    }
}
