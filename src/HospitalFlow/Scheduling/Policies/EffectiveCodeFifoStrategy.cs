using System;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;

namespace HospitalFlow.Scheduling.Policies;

/// <summary>
/// Strategia predefinita: seleziona sempre il codice di urgenza effettiva più alto
/// (<c>Red</c> -&gt; <c>Orange</c> -&gt; <c>LightBlue</c> -&gt; <c>Green</c> -&gt; <c>White</c>);
/// all'interno dello stesso codice lo scheduler garantisce rigoroso ordine FIFO.
/// </summary>
public sealed class EffectiveCodeFifoStrategy : IPriorityOrderStrategy
{
    public bool TrySelectNextCode(ReadOnlySpan<int> countsByCode, out TriageCode selectedCode)
    {
        for (var i = countsByCode.Length - 1; i >= 0; i--)
        {
            if (countsByCode[i] > 0)
            {
                selectedCode = (TriageCode)i;
                return true;
            }
        }

        selectedCode = default;
        return false;
    }
}

