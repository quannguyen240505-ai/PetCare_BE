namespace PetCare.API.Exceptions;

public sealed class AccountEmailException(string message, string errorCode) : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
}
