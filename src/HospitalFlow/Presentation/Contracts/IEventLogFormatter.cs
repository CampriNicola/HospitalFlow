using System.Collections.Generic;
using HospitalFlow.Domain.Shared.Events;
using HospitalFlow.Presentation.Console;

namespace HospitalFlow.Presentation.Contracts;

/// <summary>
/// Strategia estensibile (OCP) per trasformare un <see cref="IDomainEvent"/>
/// in una riga leggibile composta da segmenti stilizzati.
/// </summary>
public interface IEventLogFormatter
{
    IReadOnlyList<ConsoleLineSegment> Format(IDomainEvent domainEvent);
}

