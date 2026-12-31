# Prompt 06 — Telemetry Layer Implementation

## Metadati
- **Fase**: Implementazione del layer di telemetria (**Telemetry**)
- **Data**: 2026-12-31
- **Obiettivo**: Realizzare il modulo `src/HospitalFlow/Telemetry/` di **HospitalFlow** per raccogliere in modo non bloccante tutti i `DomainEvent` generati dalla simulazione, aggregare metriche e invarianti in background e produrre il `DailyReport` finale immutabile e privo di formattazione o logica di output.
- **Vincoli espliciti**:
  - `Telemetry` può dipendere esclusivamente da `Domain` (nessun accoppiamento a `Configuration`, `Scheduling`, `Simulation` o `Presentation`).
  - Il report finale non deve essere formattato né presentato su `Console`.
  - Seguire l'architettura, i requisiti e i principi (**DDD**, **SOLID**) definiti in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md`.
  - Nessun blocco sui worker sanitari: acquisizione eventi tramite `Channel<IDomainEvent>` e operazioni non bloccanti.

---

## Prompt originale

> Seguendo i file allegati di architettura e requisiti crea il layer Telemetry che dovrà: raccogliere tutti i domain events e ,tramite azioni non bloccanti, analizza i dati arrivati dal programma e li unifichi in un report finale di fine giornata. Il report finale non dovrà essere nè formattato nè presentato in output, rispettare soltanto le responsabilità definite dall'architettura. Unica dipendenza a cui punterà sarà il Domain. Segui la logica di cartelle analizzando il programma già scritto

---

## Output ottenuto (sintesi)

L'esecuzione del prompt ha prodotto il modulo `src/HospitalFlow/Telemetry/` composto da:

1. **Contratti segregati (`Contracts/`) — ISP / DIP**:
   - `ITelemetryEventPublisher`: pubblicazione non bloccante degli `IDomainEvent` (`TryPublish`).
   - `ITelemetryLifecycle`: avvio e *drain* ordinato del canale eventi (`Start`, `CompleteAndDrainAsync`).
   - `ITelemetryReportProvider`: lettura immutabile del report (`GetReport`).
2. **Modelli dati immutabili (`Models/`) — nessuna formattazione**:
   - `DailyReport`: report finale unificato di fine giornata (finestra osservata, contatore eventi, volumi, metriche per codice, starvation, efficienza risorse, diagnostica).
   - `VolumeMetrics`: generati, ammessi, dimessi, dirottati, rimasti con verifica `IsConservationInvariantSatisfied`.
   - `WaitTimeStatistics`: `Min`, `Mean`, `Max`, `P95`, `SampleCount`.
   - `TriageCodeMetrics`: metriche per ciascun `TriageCode`.
   - `StarvationMetrics`: promozioni da *aging*, pazienti distinti promossi, superamenti soglia critica e non serviti.
   - `ResourceUsageMetrics`, `ResourceEfficiencyMetrics`: utilizzo/inattività infermieri e medici, saturazione sala d'attesa e lunghezza massima coda medica.
   - `BottleneckFinding`: segnalazioni diagnostiche strutturate (`BottleneckType`, `BottleneckSeverity`, valore osservato e soglia).
3. **Aggregazione e analisi (`Aggregation/`)**:
   - `PatientLifecycleTracker`, `CodeMetricsAccumulator`, `ResourceMetricsAccumulator`, `DiagnosticAnalyzer`.
   - `TelemetryAggregator`: elabora tutti i 7 Domain Event (`PatientArrived`, `PatientAdmitted`, `PatientDiverted`, `TriageCompleted`, `PatientPriorityPromoted`, `TreatmentStarted`, `PatientDischarged`) con sezioni critiche minime protette da `System.Threading.Lock`.
4. **Entry-point non bloccante (`TelemetryService`)**:
   - Usa un `Channel<IDomainEvent>` unbounded (`SingleReader = true`, `SingleWriter = false`, `AllowSynchronousContinuations = false`) con `TryWrite` per i worker e drenaggio completo in `CompleteAndDrainAsync`.
5. **Verifica**: compilazione pulita tramite `dotnet build HospitalFlow.slnx --no-restore` (`0` errori, `0` avvisi con `TreatWarningsAsErrors` attivo) e verifica che gli unici `using` esterni al modulo puntino a `HospitalFlow.Domain.*`.

