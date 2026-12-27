# Prompt 04 — Scheduling Layer Implementation

## Metadati
- **Fase**: Implementazione del layer di scheduling (**Scheduling**)
- **Data**: 2026-12-27
- **Obiettivo**: Realizzare il modulo `src/HospitalFlow/Scheduling/` di **HospitalFlow** per gestire le code mediche a priorità per `TriageCode`, ordinamento interno FIFO, promozione anti-starvation tramite *aging*, estrazione asincrona non bloccante, gestione esplicita degli errori della pipeline e chiusura ordinata (*drain*).
- **Vincoli espliciti**:
  - `Scheduling` può dipendere esclusivamente da `Domain` e `Configuration` (nessun accoppiamento a `Telemetry`, `Simulation` o `Presentation`).
  - Seguire l'architettura, i requisiti e i principi di programmazione (**DDD**, **SOLID**) e le regole di concorrenza definiti in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md`.
  - Evitare attese sincrone bloccanti, deadlock, starvation e race condition.

---

## Prompt originale

> Aggiungi alla struttura il layer Scheduling definito nell'architettura. Quest'ultimo dovra gestire le code all'interno della sala d'attesa, in particolare definendo le code per ordinamento FIFO, con una successiva analisi di priorità in base ai codici definiti nel Domain e inoltre la promozione di priorità con l'aging, in modo da evitare starvation e attesse sincrone bloccanti. Perciò segeundo i docs e l'architettura, definisce queste regole e gestisci tutti possibili casi di errori della pipeline(indicati nel ARCHITETCURE.md). Segui tutte le regole di programazzione indicate, isolando dipendenze non stabilite

---

## Output ottenuto (sintesi)

L'esecuzione del prompt ha prodotto il modulo `src/HospitalFlow/Scheduling/` composto da:

1. **Diagnostica ed errori (`Diagnostics/`, `Exceptions/`)**:
   - `SchedulingErrorReason`: enum esplicito per i casi di errore della pipeline (`InvalidPatientState`, `DuplicatePatient`, `SchedulerCompleted`, `InvalidTimestamp`, `AgingInvariantViolation`).
   - `SchedulingException`: eccezione tipizzata con causa e `PatientId`.
2. **Modelli e snapshot immutabili (`Models/`)**:
   - `QueuedPatient`: voce di coda con numero di sequenza FIFO monotono.
   - `EnqueueResult`: esito esplicito per `TryEnqueue` senza eccezioni sui percorsi attesi di chiusura/contesa.
   - `QueuePriorityMetrics` e `SchedulingSnapshot`: snapshot read-only thread-safe consumabili da `Telemetry` e `Presentation`.
3. **Contratti segregati (`Contracts/`) — ISP / DIP**:
   - `IPatientQueueEnqueuer`, `IPatientQueueDequeuer`, `IAgingScheduler`, `ISchedulingLifecycle`, `ISchedulingSnapshotProvider`.
   - `IPriorityPromotionSink`: dipendenza opzionale per inoltrare eventi `PatientPriorityPromoted` sempre fuori dal lock.
4. **Strategia di priorità (`Policies/`) — OCP**:
   - `IPriorityOrderStrategy` e `EffectiveCodeFifoStrategy` (estrazione da `Red` a `White` con ordine FIFO interno).
5. **Implementazione concorrente (`PriorityPatientScheduler`)**:
   - Code `LinkedList<QueuedPatient>` distinte per ciascun `TriageCode` (`White`..`Red`) per pazienti in stato `InMedicalQueue`.
   - Aging applicato sia *on-demand* prima di ogni `TryDequeue`/`DequeueAsync` sia tramite `RunAgingLoopAsync` con `PeriodicTimer` scalato su `TimeConfiguration.TimeScale` e `TimeProvider` iniettabile.
   - Scansione aging dall'alto verso il basso (`Orange` → `White`) per evitare doppie promozioni nello stesso ciclo e preservare l'ordine FIFO relativo.
   - Sincronizzazione con `System.Threading.Lock` solo su sezioni critiche in memoria, attesa consumatori asincrona via `TaskCompletionSource<Patient?>` (`RunContinuationsAsynchronously`), gestione `CancellationToken` senza perdita di pazienti e `Complete()` idempotente per il *drain*.
6. **Verifica**: compilazione pulita tramite `dotnet build HospitalFlow.slnx --no-restore` (`0` errori, `0` avvisi con `TreatWarningsAsErrors` attivo).

