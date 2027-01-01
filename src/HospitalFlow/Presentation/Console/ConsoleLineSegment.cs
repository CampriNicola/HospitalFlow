using System;

namespace HospitalFlow.Presentation.Console;

/// <summary>
/// Segmento di testo immutabile con colore opzionale per la scrittura atomica su console.
/// </summary>
public readonly record struct ConsoleLineSegment(
    string Text,
    ConsoleColor? Color = null);

