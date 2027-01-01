# Prompt 07 — Presentation Layer Implementation

## Metadati
- **Fase**: Implementazione del layer di presentazione (**Presentation**)
- **Data**: 2027-01-01
- **Obiettivo**: Realizzare il modulo `src/HospitalFlow/Presentation/` di **HospitalFlow** per serializzare e presentare su `Console` i dati provenienti dalla telemetria (log eventi in streaming, dashboard live periodica e report finale di fine giornata) in modo chiaro, leggibile e comprensibile a chiunque.
- **Vincoli espliciti**:
  - `Presentation` può dipendere esclusivamente da `Telemetry` e `Domain`.
  - Un solo componente in `Presentation` è autorizzato ad accedere a `System.Console`.
  - I dati devono essere presentati suddivisi in base agli eventi e alle sezioni di metriche definite nella telemetria.
  - Seguire tutti i principi (**DDD**, **SOLID**, non-blocking, thread-safety) definiti in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md` e già utilizzati nel codice esistente.

---

## Prompt originale

> Seguendo i file allegati di architettura e requisiti, costruisci il layer presentazione incaricato di serializzare i dati proveniente dalla telemtria, verso la console. Questo layer è l'unico che possiede accesso alla console. I dati dovranno essere presentati in modo che chiunque possa capire facilmente i log, dashboard e report, che il programma produce. I dati dovranno essere mostrati in base agli eventi suddivisi nella telemetria. Segui tutti i principi elencati nella documentazione e utilizzati nel codice già scritto

---

## Output ottenuto (sintesi)

L'esecuzione del prompt ha prodotto il modulo `src/HospitalFlow/Presentation/` composto da:

1. **Accesso serializzato alla Console (`Console/`)**:
   - `ConsoleLineSegment`: value object immutabile per segmenti di testo colorati.
   - `IConsoleWriter`: astrazione segregata (ISP/DIP) per scrittura atomica su console.
   - `SerializedConsoleWriter`: unico componente del progetto che accede a `System.Console`, serializzato con `System.Threading.Lock` senza `await` e con gestione sicura dei colori (disabilitati automaticamente su output rediretto).
2. **Opzioni (`Models/`)**:
   - `PresentationOptions`: configurazione immutabile e validata (colori, log streaming, dashboard live, intervallo di aggiornamento, dettaglio risorse, larghezza cornice).
3. **Contratti segregati (`Contracts/`) — ISP / OCP / DIP**:
   - `IEventLogFormatter`: strategia estensibile per formattare un `IDomainEvent`.
   - `IEventLogPresenter`: accodamento non bloccante degli eventi di log (`TryPresentEvent`).
   - `IDashboardPresenter`: rendering dello snapshot dashboard.
   - `IReportPresenter`: rendering del report finale di fine giornata.
   - `IPresentationLifecycle`: avvio e *drain* ordinato (`Start`, `CompleteAndDrainAsync`).
4. **Formattazione (`Formatting/`)**:
   - `DomainLabelFormatter`: etichette italiane e colori coerenti col linguaggio ubiquo per `TriageCode`, `StaffRole`, `BottleneckSeverity` e `BottleneckType`.
   - `FormattingHelpers`: helper puri per date/ore (`it-IT`), durate, percentuali, barre testuali e separatori.
   - `TelemetryEventLogFormatter`: formatta tutti i 7 Domain Event raggruppati per categoria (`[ARRIVO]`, `[AMMISSIONE]`, `[DIROTTATO]`, `[TRIAGE]`, `[AGING]`, `[VISITA]`, `[DIMISSIONE]`).
5. **Rendering (`Rendering/`)**:
   - `ConsoleDashboardRenderer`: dashboard live compatta con durata, eventi elaborati, invariante, volumi, flusso, barre di utilizzo/saturazione, indicatori di equità e segnalazioni diagnostiche.
   - `ConsoleDailyReportRenderer`: report finale strutturato nelle 6 sezioni di `DailyReport` (finestra osservata, volumi e invariante di conservazione, statistiche per codice di priorità, equità e starvation, efficienza risorse/sala d'attesa/code con dettaglio per risorsa, analisi diagnostica).
6. **Entry-point (`ConsolePresentationService`)**:
   - Coordina un `Channel<IDomainEvent>` unbounded (`SingleReader = true`, `SingleWriter = false`, `AllowSynchronousContinuations = false`) per lo streaming non bloccante dei log e un loop `PeriodicTimer` per la dashboard live alimentata da `ITelemetryReportProvider`.
7. **Verifica**: compilazione pulita tramite `dotnet build HospitalFlow.slnx --no-restore` (`0` errori, `0` avvisi con `TreatWarningsAsErrors` attivo), verifica dipendenze verso i soli moduli `Domain` e `Telemetry` e verifica che solo `SerializedConsoleWriter` acceda a `System.Console`.

