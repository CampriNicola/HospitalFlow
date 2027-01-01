using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Contracts;

/// <summary>
/// Contratto segregato (ISP) per il rendering del report finale di fine giornata.
/// </summary>
public interface IReportPresenter
{
    void RenderFinalReport(DailyReport report);
}

