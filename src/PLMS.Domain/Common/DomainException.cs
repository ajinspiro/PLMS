namespace PLMS.Domain.Common;

public sealed class DomainException(string message) : Exception(message);
