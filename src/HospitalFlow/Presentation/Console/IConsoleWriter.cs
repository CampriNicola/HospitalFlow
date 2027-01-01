using System;
using System.Collections.Generic;

namespace HospitalFlow.Presentation.Console;

/// <summary>
/// Astrazione segregata (ISP/DIP) per la scrittura serializzata verso la console.
/// Nessun componente fuori da <c>Presentation.Console</c> deve accedere direttamente a <see cref="System.Console"/>.
/// </summary>
public interface IConsoleWriter
{
    /// <summary>
    /// Scrive una riga completa in modo atomico (senza interleaving con altri task).
    /// </summary>
    void WriteLine(string text, ConsoleColor? color = null);

    /// <summary>
    /// Scrive una riga composta da più segmenti stilizzati in modo atomico.
    /// </summary>
    void WriteLine(IReadOnlyList<ConsoleLineSegment> segments);

    /// <summary>
    /// Scrive una riga vuota in modo atomico.
    /// </summary>
    void WriteBlankLine();
}

