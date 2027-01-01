using HospitalFlow.Telemetry.Models;

namespace HospitalFlow.Presentation.Contracts;

/// <summary>
/// Contratto segregato (ISP) per il rendering della dashboard riepilogativa live.
/// </summary>
public interface IDashboardPresenter
{
    void RenderDashboard(DailyReport snapshot);
}

