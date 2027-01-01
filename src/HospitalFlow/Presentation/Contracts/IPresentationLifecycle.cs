using System.Threading;
using System.Threading.Tasks;

namespace HospitalFlow.Presentation.Contracts;

/// <summary>
/// Contratto per il ciclo di vita asincrono dei presenter di console (avvio e drenaggio finale).
/// </summary>
public interface IPresentationLifecycle
{
    void Start(CancellationToken cancellationToken = default);

    Task CompleteAndDrainAsync(CancellationToken cancellationToken = default);
}

