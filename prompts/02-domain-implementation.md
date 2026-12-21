# Prompt 02 — Domain Implementation

## Metadati
- **Fase**: Implementazione del modello di dominio (**Domain**)
- **Data**: 2026-12-21
- **Obiettivo**: Realizzare il modulo puro `src/HospitalFlow/Domain/` di **HospitalFlow** secondo i principi **DDD** e **SOLID**, includendo entità, value objects, policy di business, domain events, supporto opzionale alla collaborazione Medico–Infermiere, scala di triage a 5 livelli e organizzazione delle cartelle per sotto-contesto funzionale.
- **Vincoli espliciti**:
  - Nessuna dipendenza infrastrutturale in `Domain` (no `Console`, no `Channel`, no `SemaphoreSlim`, no `Task.Delay`, no `Random.Shared`).
  - Seguire l'architettura, i requisiti e le regole di concorrenza definite in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md`.
  - Proporre e chiedere conferma prima di aggiungere implementazioni utili non esplicitamente elencate.

---

## Prompt originali (sequenza)

### 1. Costruzione iniziale del modulo Domain
> costruisci nella cartella domain , il dominio del programma: si dovranno includere entità e value objects da utlizzare: Infermiere, Medico, Paziente, regole di business: aging promoting, discharge, treatment. Implementare modelli utili alla realizzazione della pipeline asincrona: waiting room, triage, admission. Usa i principi di programmazione elencati nei file e segui l'architettura progetteta. In caso di implementazione utili ma non elencate, mostra la spiegazione e chiedi la conferma

### 2. Conferma delle aggiunte previste dalla documentazione
> Segui le modifche riportate che sono definite nella documentazione

### 3. Scelta scala triage e collaborazione opzionale Medico–Infermiere
> Per il TriageCode utilizza la scala a 5 livelli, e implementa la logica di collaborazione tra medico infermiere come scelta aggiuntiva della simulazione

### 4. Riorganizzazione delle cartelle per sotto-contesto logico
> Oltre la suddivisione per Entities, Value Objects, etc.. Esegui una sidduviosione delle cartelle in modo logico: tutto ciò che riguarda un certo sotto-contesto e rappresenta una funzionalità va condiviso in cartelle differente e significative

---

## Output ottenuto (sintesi)

L'esecuzione sequenziale dei prompt ha prodotto:

1. **Modello di dominio puro (`src/HospitalFlow/Domain/`)** suddiviso per sotto-contesto funzionale (evitando collisioni tra nomi di namespace e tipi) e, internamente, per ruolo tattico DDD:
   - `Shared/`: `IDomainEvent`, `DomainInvariantException`.
   - `Patients/`: `Patient` (macchina a stati esplicita e query pure sui tempi di attesa), `PatientId`, `PatientStatus`, `CareDurations`, `Discharge`, `PatientArrived`, `PatientDischarged`.
   - `Admissions/`: `WaitingRoom` (capienza `N` e rilascio `O(1)` FIFO/mirato), `Admission` (`Admitted`, `Diverted`, `Wait`), `IAdmissionPolicy`, `ImmediateDiversionPolicy`, `BackpressureAdmissionPolicy`, `PatientAdmitted`, `PatientDiverted`.
   - `TriageAndPriority/`: `TriageCode` (scala a 5 livelli: `White`, `Green`, `LightBlue`, `Orange`, `Red`), `Triage`, `AgingPromotion`, `IAgingPolicy`, `ThresholdAgingPolicy`, `TriageCompleted`, `PatientPriorityPromoted`.
   - `Staffing/`: `HealthcareStaff`, `Nurse`, `Doctor`, `ResourceId`, `ResourceStatus`.
   - `Treatments/`: `Treatment` (con `AssistingNurseId` opzionale), `ITreatmentStaffingPolicy`, `DoctorOnlyStaffingPolicy`, `CriticalCaseCollaborationPolicy`, `CollaborativeTreatmentService` (ordine globale fisso `Nurse -> Doctor -> Patient` e rilascio inverso `Doctor -> Nurse`), `TreatmentStarted`.
2. **Struttura progetto .NET 10**: creazione di `src/HospitalFlow/HospitalFlow.csproj` (`net10.0`, `Nullable=enable`, `TreatWarningsAsErrors=true`), placeholder minimo `src/HospitalFlow/Program.cs` e collegamento in `HospitalFlow.slnx`.
3. **Allineamento documentazione**: aggiornamento di `docs/REQUIREMENTS.md` §6 con le decisioni confermate (scala a 5 livelli e collaborazione opzionale Medico–Infermiere).
4. **Verifica**: compilazione pulita della soluzione (`0` warning, `0` errori) e smoke test in scratch su tutte le invarianti di dominio, eventi, backpressure, scala a 5 livelli, aging e collaborazione anti-deadlock.

