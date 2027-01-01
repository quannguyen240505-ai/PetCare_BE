using System.Globalization;

namespace PetCare.API.Enums;

public enum StaffScheduleStatus
{
    Scheduled = 1,
    Cancelled = 2
}

public static class StaffScheduleStatusExtensions
{
    public static string ToCanonicalCode(this StaffScheduleStatus status) => status switch
    {
        StaffScheduleStatus.Scheduled => "SCHEDULED",
        StaffScheduleStatus.Cancelled => "CANCELLED",
        _ => ((int)status).ToString(CultureInfo.InvariantCulture)
    };

    public static bool TryParseCanonical(string? value, out StaffScheduleStatus status)
    {
        switch (value?.Trim())
        {
            case "SCHEDULED":
                status = StaffScheduleStatus.Scheduled;
                return true;
            case "CANCELLED":
                status = StaffScheduleStatus.Cancelled;
                return true;
            default:
                status = default;
                return false;
        }
    }

    public static StaffScheduleStatus FromDatabaseCode(string value)
    {
        if (TryParseCanonical(value, out var status))
        {
            return status;
        }

        throw new ArgumentException($"Unsupported staff schedule status '{value}'.", nameof(value));
    }
}
