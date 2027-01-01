using PetCare.API.Enums;

namespace PetCare.API.Entities;

public sealed class User
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string FullName { get; set; }

    public required string Email { get; set; }

    public required string PhoneNumber { get; set; }

    public string? Address { get; set; }

    // Tài khoản chỉ đăng nhập Google có thể để trống hash mật khẩu.
    public string? PasswordHash { get; set; }

    public string? GoogleSubject { get; set; }

    public string? AvatarUrl { get; set; }

    public DateTime? EmailVerifiedAt { get; set; }

    // Áp dụng quyền tối thiểu cho tài khoản mới.
    public UserRole Role { get; set; } = UserRole.Customer;

    public UserStatus Status { get; set; } = UserStatus.Active;

    public int TokenVersion { get; set; } = 0;

    public bool MustChangePassword { get; set; } = false;

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginAt { get; set; }

    public User? CreatedByUser { get; set; }

    public ICollection<User> CreatedUsers { get; set; } = new List<User>();

    public ICollection<AccountToken> AccountTokens { get; set; } = new List<AccountToken>();

    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    public ICollection<StaffSkill> StaffSkills { get; set; } = new List<StaffSkill>();

    public ICollection<StaffSchedule> StaffSchedules { get; set; } = new List<StaffSchedule>();
}
