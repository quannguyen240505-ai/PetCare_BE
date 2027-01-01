using System.Globalization;

namespace PetCare.API.Enums;

public enum StaffSkillCode
{
    Reception = 1,
    Bathing = 2,
    Grooming = 3,
    Hygiene = 4,
    DogCare = 5,
    CatCare = 6,
    Cashier = 7
}

public static class StaffSkillCodeExtensions
{
    public static string ToCanonicalCode(this StaffSkillCode code) => code switch
    {
        StaffSkillCode.Reception => "RECEPTION",
        StaffSkillCode.Bathing => "BATHING",
        StaffSkillCode.Grooming => "GROOMING",
        StaffSkillCode.Hygiene => "HYGIENE",
        StaffSkillCode.DogCare => "DOG_CARE",
        StaffSkillCode.CatCare => "CAT_CARE",
        StaffSkillCode.Cashier => "CASHIER",
        _ => ((int)code).ToString(CultureInfo.InvariantCulture)
    };

    public static bool TryParseCanonical(string? value, out StaffSkillCode code)
    {
        switch (value?.Trim())
        {
            case "RECEPTION":
                code = StaffSkillCode.Reception;
                return true;
            case "BATHING":
                code = StaffSkillCode.Bathing;
                return true;
            case "GROOMING":
                code = StaffSkillCode.Grooming;
                return true;
            case "HYGIENE":
                code = StaffSkillCode.Hygiene;
                return true;
            case "DOG_CARE":
                code = StaffSkillCode.DogCare;
                return true;
            case "CAT_CARE":
                code = StaffSkillCode.CatCare;
                return true;
            case "CASHIER":
                code = StaffSkillCode.Cashier;
                return true;
            default:
                code = default;
                return false;
        }
    }

    public static StaffSkillCode FromDatabaseCode(string value)
    {
        if (TryParseCanonical(value, out var code))
        {
            return code;
        }

        throw new ArgumentException($"Unsupported staff skill code '{value}'.", nameof(value));
    }
}
