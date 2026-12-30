using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;

namespace PetCare.API.Data.Configurations;

public sealed class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> builder)
    {
        builder.ToTable("Pets", table =>
        {
            table.HasCheckConstraint("CK_Pets_Species", "[Species] COLLATE Latin1_General_100_BIN2 IN ('Dog', 'Cat', 'Rabbit', 'Hamster', 'Bird', 'Turtle', 'Fish', 'GuineaPig', 'Ferret', 'Other') AND DATALENGTH([Species]) = DATALENGTH(RTRIM([Species]))");
            table.HasCheckConstraint("CK_Pets_CustomSpecies", "([Species] = 'Other' AND [CustomSpecies] IS NOT NULL AND LEN(LTRIM([CustomSpecies])) > 0) OR ([Species] <> 'Other' AND [CustomSpecies] IS NULL)");
            table.HasCheckConstraint("CK_Pets_Sex", "[Sex] IS NULL OR [Sex] IN ('Male', 'Female', 'Unknown')");
            table.HasCheckConstraint("CK_Pets_WeightKg", "[WeightKg] IS NULL OR ([WeightKg] > 0 AND [WeightKg] <= 250)");
            table.HasCheckConstraint("CK_Pets_EstimatedAgeMonths", "[EstimatedAgeMonths] IS NULL OR ([EstimatedAgeMonths] >= 0 AND [EstimatedAgeMonths] <= 360)");
            table.HasCheckConstraint("CK_Pets_AgeSource", "[DateOfBirth] IS NULL OR [EstimatedAgeMonths] IS NULL");
        });
        builder.HasKey(pet => pet.Id);
        builder.Property(pet => pet.Id).HasColumnType("uniqueidentifier").ValueGeneratedOnAdd();
        builder.HasOne(pet => pet.Owner).WithMany().HasForeignKey(pet => pet.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pet => new { pet.OwnerUserId, pet.DeletedAt, pet.Name });
        builder.Property(pet => pet.Name).HasMaxLength(100).IsRequired();
        builder.Property(pet => pet.Species).HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.Property(pet => pet.CustomSpecies).HasMaxLength(80);
        builder.Property(pet => pet.Breed).HasMaxLength(100);
        builder.Property(pet => pet.Sex).HasMaxLength(10).IsUnicode(false);
        builder.Property(pet => pet.WeightKg).HasColumnType("decimal(7,3)");
        builder.Property(pet => pet.PhotoUrl).HasMaxLength(500);
        builder.Property(pet => pet.Color).HasMaxLength(100);
        builder.Property(pet => pet.IdentifyingMarks).HasMaxLength(500);
        builder.Property(pet => pet.MicrochipNumber).HasMaxLength(100);
        builder.Property(pet => pet.DietaryRequirements).HasMaxLength(1000);
        builder.Property(pet => pet.Allergies).HasMaxLength(1000);
        builder.Property(pet => pet.VaccinationNotes).HasMaxLength(2000);
        builder.Property(pet => pet.DocumentUrl).HasMaxLength(500);
        builder.Property(pet => pet.HealthNotes).HasMaxLength(2000);
        builder.Property(pet => pet.BehaviorNotes).HasMaxLength(1000);
        builder.Property(pet => pet.Medications).HasMaxLength(1000);
        builder.Property(pet => pet.ParasitePrevention).HasMaxLength(1000);
        builder.Property(pet => pet.VeterinaryContact).HasMaxLength(500);
        builder.Property(pet => pet.CareInstructions).HasMaxLength(2000);
        builder.Property(pet => pet.CreatedAt).HasColumnType("datetime2").HasConversion<UtcDateTimeConverter>();
        builder.Property(pet => pet.UpdatedAt).HasColumnType("datetime2").HasConversion<UtcDateTimeConverter>();
        builder.Property(pet => pet.DeletedAt).HasColumnType("datetime2").HasConversion<UtcDateTimeConverter>();
        builder.Property(pet => pet.RowVersion).IsRowVersion();
    }
}
