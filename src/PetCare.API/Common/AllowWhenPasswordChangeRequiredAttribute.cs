namespace PetCare.API.Common;

[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowWhenPasswordChangeRequiredAttribute : Attribute
{
}
