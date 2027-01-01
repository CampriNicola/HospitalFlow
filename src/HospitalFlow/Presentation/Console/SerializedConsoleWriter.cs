using System;
using System.Collections.Generic;
using System.Threading;
using SysConsole = System.Console;

namespace HospitalFlow.Presentation.Console;

/// <summary>
/// Unico componente dell'intera applicazione autorizzato ad accedere a <see cref="System.Console"/>.
/// Serializza ogni riga con una sezione critica minima (<see cref="Lock"/>) mai mantenuta attraverso <c>await</c>,
/// garantendo assenza di righe sovrapposte e ripristino costante dei colori.
/// </summary>
public sealed class SerializedConsoleWriter : IConsoleWriter
{
    private readonly Lock _syncRoot = new();
    private readonly bool _useColors;

    public SerializedConsoleWriter(bool useColors = true)
    {
        _useColors = useColors && !SysConsole.IsOutputRedirected;
    }

    /// <inheritdoc />
    public void WriteLine(string text, ConsoleColor? color = null)
    {
        lock (_syncRoot)
        {
            if (!_useColors || color is null)
            {
                SysConsole.WriteLine(text);
                return;
            }

            var previousColor = SysConsole.ForegroundColor;
            try
            {
                SysConsole.ForegroundColor = color.Value;
                SysConsole.WriteLine(text);
            }
            finally
            {
                SysConsole.ForegroundColor = previousColor;
            }
        }
    }

    /// <inheritdoc />
    public void WriteLine(IReadOnlyList<ConsoleLineSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);

        lock (_syncRoot)
        {
            if (!_useColors)
            {
                for (var i = 0; i < segments.Count; i++)
                {
                    SysConsole.Write(segments[i].Text);
                }

                SysConsole.WriteLine();
                return;
            }

            var previousColor = SysConsole.ForegroundColor;
            try
            {
                for (var i = 0; i < segments.Count; i++)
                {
                    var segment = segments[i];
                    if (segment.Color.HasValue)
                    {
                        SysConsole.ForegroundColor = segment.Color.Value;
                    }
                    else
                    {
                        SysConsole.ForegroundColor = previousColor;
                    }

                    SysConsole.Write(segment.Text);
                }

                SysConsole.WriteLine();
            }
            finally
            {
                SysConsole.ForegroundColor = previousColor;
            }
        }
    }

    /// <inheritdoc />
    public void WriteBlankLine()
    {
        lock (_syncRoot)
        {
            SysConsole.WriteLine();
        }
    }
}

