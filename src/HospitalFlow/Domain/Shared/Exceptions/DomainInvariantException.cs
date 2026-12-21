using System;

namespace HospitalFlow.Domain.Shared.Exceptions;

/// <summary>
/// Eccezione sollevata quando un'operazione viola un'invariante di dominio
/// o una transizione di stato non consentita.
/// </summary>
public sealed class DomainInvariantException : Exception
{
    public DomainInvariantException(string message)
        : base(message)
    {
    }

    public DomainInvariantException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

