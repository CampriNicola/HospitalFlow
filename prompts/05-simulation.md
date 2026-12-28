# Prompt 05 — Simulation Layer Implementation

## Metadati
- **Fase**: Implementazione del layer di simulazione (**Simulation**)
- **Data**: 2026-12-28
- **Obiettivo**: Realizzare il modulo `src/HospitalFlow/Simulation/` di **HospitalFlow** per eseguire la pipeline asincrona non bloccante (produttori, sala d'attesa limitata, pool infermieri/medici e orchestratore), prevenendo race condition, starvation, livelock, priority inversion, thread pool starvation, console interleaving e deadlock.
- **Vincoli espliciti**:
  - `Simulation` può dipendere esclusivamente da `Domain`, `Scheduling`, `Telemetry` e `Configuration` (mai da `Presentation` né da `Console`).
  - Seguire l'architettura, i requisiti, i principi (**DDD**, **SOLID**) e le regole di concorrenza definiti in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md`.
  - Nessun uso di `Thread.Sleep`, `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, `async void` o `Random.Shared`.

---

## Prompt originale

> Crea secondo l'architettuttura e i requisiti definiti nei file il layer Simulation. Dovrà garantire il running della pipeline seguendo i principi di programazzione asincrona non bloccante. Bisogna gestire i generatori di pazienti, la sala d'attesa, il pool di workers e l'orchestratore della pipeline. Inoltre bisogna evitare i rischi principali di questo tipo di pipeline, evitare quindi race condition, starvation(tramite aging), livelock, priority inversion, thread pool starvation, console interleaving, deadlock. Quindi seguendo i requesiti e l'architettura sviluppa il layer partendo dal progetto attuale, tappando i possibili buchi che porterreberò a rischi nella pipeline. Segui le regole di dipendenza stabilite

---

## Output ottenuto (sintesi)

L'esecuzione del prompt ha prodotto il modulo `src/HospitalFlow/Simulation/` composto da:

1. **Contratti segregati (`Contracts/`) — ISP / DIP / OCP**:
   - `IDomainEventSink`: pubblicazione non bloccante dei `DomainEvent` verso la telemetria (nessun accoppiamento a `Presentation`).
   - `IPatientArrivalGenerator`: strategia astratta per intervalli di arrivo e creazione pazienti.
   - `IWaitingRoomBuffer`, `IStaffPool<TStaff>`, `ISimulationOrchestrator`.
2. **Clock simulato (`Clock/`)**:
   - `ScaledSimulationTimeProvider`: accelera `GetUtcNow()` secondo `TimeScale` in modo monotono e thread-safe (`Interlocked`), mantenendo `CreateTimer(...)` sul clock reale per evitare doppia scalatura con `PeriodicTimer`/`Task.Delay` e garantire il corretto funzionamento dell'*aging* sui tempi simulati.
3. **Buffer sala d'attesa (`Buffers/`)**:
   - `BoundedWaitingRoom`: wrapper thread-safe (`System.Threading.Lock`) attorno a `WaitingRoom` che supporta `ImmediateDiversion` e `Backpressure` con code FIFO per produttori e consumatori (nessun *barging*, nessun retry loop).
4. **Pool risorse sanitarie (`Staffing/`)**:
   - `StaffLease<TStaff>`: lease con rilascio singolo garantito (`Interlocked.Exchange`).
   - `ResourcePool<TStaff>`: pool FIFO asincrono con gestione sicura della cancellazione senza resource leak.
   - `HospitalStaffPools`: acquisizione in ordine globale fisso `Nurse -> Doctor` per i casi collaborativi e rilascio inverso `Doctor -> Nurse` in `Dispose()`.
5. **Produttori e Worker (`Producers/`, `Workers/`)**:
   - `PatientIdGenerator`: generazione ID atomica (`Interlocked.Increment`).
   - `RandomPatientArrivalGenerator`: un `Random` dedicato per produttore con seed deterministico.
   - `ArrivalProducerRunner`: ciclo produttore asincrono che separa cutoff di fine giornata (`stopGeneratingToken`) e cancellazione forzata (`hardCancellationToken`).
   - `NurseTriageWorker`: esegue il triage, accoda nello scheduler e rilascia **immediatamente** l'infermiere (nessun *hold and wait* tra stadi).
   - `DoctorTreatmentWorker`: preleva dallo scheduler, gestisce trattamenti standard e collaborativi (`Nurse -> Doctor`), dimette e rilascia le risorse in ordine inverso.
6. **Eventi, Modelli e Orchestratore (`Events/`, `Models/`, `Orchestration/`)**:
   - `NoOpDomainEventSink`, `PromotionEventSinkAdapter`.
   - `PatientAdmissionResult`, `WaitingRoomSnapshot`, `SimulationRunResult` (con verifica `ConservationInvariantHolds`: `Generated == Discharged + Diverted + Remaining`).
   - `HospitalSimulationOrchestrator`: chiusura topologica ordinata (`produttori -> sala d'attesa -> drain infermieri -> scheduler -> drain medici -> loop aging`) senza inghiottire eccezioni non di cancellazione.
7. **Verifica**: compilazione pulita tramite `dotnet build HospitalFlow.slnx --no-restore` (`0` errori, `0` avvisi con `TreatWarningsAsErrors` attivo) e controllo assenza pattern vietati su tutto `src/HospitalFlow/Simulation/**/*.cs`.

