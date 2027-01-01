using System.Globalization;

namespace PetCare.API.Enums;

public enum StaffShiftType
{
    Morning = 1,
    Afternoon = 2,
    Night = 3,
    Custom = 4,
    DayOff = 5
}

public static class StaffShiftTypeExtensions
{
    public static string ToCanonicalCode(this StaffShiftType shiftType) => shiftType switch
    {
        StaffShiftType.Morning => "MORNING",
        StaffShiftType.Afternoon => "AFTERNOON",
        StaffShiftType.Night => "NIGHT",
        StaffShiftType.Custom => "CUSTOM",
        StaffShiftType.DayOff => "DAY_OFF",
        _ => ((int)shiftType).ToString(CultureInfo.InvariantCulture)
    };

    public static bool TryParseCanonical(string? value, out StaffShiftType shiftType)
    {
        switch (value?.Trim())
        {
            case "MORNING":
                shiftType = StaffShiftType.Morning;
                return true;
            case "AFTERNOON":
                shiftType = StaffShiftType.Afternoon;
                return true;
            case "NIGHT":
                shiftType = StaffShiftType.Night;
                return true;
            case "CUSTOM":
                shiftType = StaffShiftType.Custom;
                return true;
            case "DAY_OFF":
                shiftType = StaffShiftType.DayOff;
                return true;
            default:
                shiftType = default;
                return false;
        }
    }

    public static StaffShiftType FromDatabaseCode(string value)
    {
        if (TryParseCanonical(value, out var shiftType))
        {
            return shiftType;
        }

        throw new ArgumentException($"Unsupported staff shift type '{value}'.", nameof(value));
    }
}
