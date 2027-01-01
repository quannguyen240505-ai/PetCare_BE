using System.ComponentModel.DataAnnotations;

namespace PetCare.API.DTOs.Staff;

public sealed class AssignStaffSkillRequest
{
    [Required]
    [StringLength(30)]
    public string SkillCode { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; init; }
}
