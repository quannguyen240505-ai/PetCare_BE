using PetCare.API.Enums;

namespace PetCare.API.Entities;

public sealed class StaffSkill
{
    public Guid Id { get; set; }

    public Guid StaffUserId { get; set; }

    public StaffSkillCode SkillCode { get; set; }

    public bool IsActive { get; set; } = true;

    public string? Notes { get; set; }

    public Guid AssignedByUserId { get; set; }

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    public Guid? DeactivatedByUserId { get; set; }

    public DateTime? DeactivatedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public byte[] RowVersion { get; set; } = [];

    public User StaffUser { get; set; } = null!;

    public User AssignedByUser { get; set; } = null!;

    public User? DeactivatedByUser { get; set; }
}
