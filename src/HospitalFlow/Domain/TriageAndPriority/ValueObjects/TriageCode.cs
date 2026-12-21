namespace HospitalFlow.Domain.TriageAndPriority.ValueObjects;

/// <summary>
/// Codice di priorità del triage ordinato per urgenza crescente (scala a 5 livelli:
/// Bianco, Verde, Azzurro, Arancione, Rosso).
/// </summary>
public enum TriageCode
{
    White = 0,
    Green = 1,
    LightBlue = 2,
    Orange = 3,
    Red = 4
}

/// <summary>
/// Operazioni pure associate ai codici di triage.
/// </summary>
public static class TriageCodeExtensions
{
    /// <summary>
    /// Restituisce il livello di priorità immediatamente superiore, se esiste.
    /// </summary>
    public static bool TryGetNextHigher(this TriageCode code, out TriageCode nextCode)
    {
        if (code < TriageCode.Red)
        {
            nextCode = code + 1;
            return true;
        }

        nextCode = code;
        return false;
    }
}

