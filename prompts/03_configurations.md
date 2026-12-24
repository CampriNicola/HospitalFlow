# Prompt 03 — Configuration Layer Implementation

## Metadati
- **Fase**: Implementazione del layer di configurazione (**Configuration**)
- **Data**: 2026-12-24
- **Obiettivo**: Realizzare il modulo immutabile `src/HospitalFlow/Configuration/` di **HospitalFlow** con parametri modificabili per tempi di simulazione, capacità dei buffer/pool concorrenti, distribuzione dei codici di triage e opzioni operative della pipeline.
- **Vincoli espliciti**:
  - `Configuration` può dipendere esclusivamente da `Domain`.
  - Seguire l'architettura, i requisiti e i principi di programmazione (**DDD** e **SOLID**) definiti in `AGENTS.md`, `docs/ARCHITECTURE.md` e `docs/REQUIREMENTS.md`.
  - Validazione *fail-fast* delle invarianti di configurazione (incluso l'uso di espressioni `with`).

---

## Prompt originale

> Con la base delle documentazione di architettura e requisiti, aggiungi il layer Configuration implementando valori modificabili: tempi configurati (emissione dei pazienti, tempo di aging, tempo del triage e della terapia), dimensione dei buffer e dei semaphore(dimensione sala d'attesa, numero infermieri, dottori e produttori). Inoltre implementa opzioni che modificano il working della pipeline, come la collaborazione tra medici e infermieri, il dirottamento immediato dei pazienti in caso di sala piena. Segui le specifiche dai file allegati e attieniti ai principi di programmazione definiti per seguire questa architettura del codice

---

## Output ottenuto (sintesi)

L'esecuzione del prompt ha prodotto il modulo `src/HospitalFlow/Configuration/` composto da:

1. **`DurationRange`**: Value Object immutabile `(Min, Max)` non negativo con validazione di coerenza (`Min <= Max`) e factory `Fixed(...)`.
2. **`WaitingRoomOverflowMode`**: enum con le modalità `ImmediateDiversion` (dirottamento immediato) e `Backpressure` (attesa).
3. **`TimeConfiguration`**: durata simulata della giornata, `TimeScale` (con helper `ToRealDuration`), intervalli configurabili di emissione pazienti (`ArrivalInterval`), triage (`TriageDuration`) e terapia/trattamento (`TreatmentDuration`).
4. **`AgingConfiguration`**: abilitazione (`IsEnabled`), soglie `Thresholds` per tutti i codici tranne `Red`, intervallo di controllo `CheckInterval` e metodo `CreatePolicy()` → `IAgingPolicy?` (`ThresholdAgingPolicy` o `null`).
5. **`CapacityConfiguration`**: dimensioni strettamente positive di sala d'attesa (`WaitingRoomCapacity`), pool infermieri (`NurseCount`), pool medici (`DoctorCount`) e produttori (`ProducerCount`).
6. **`TriageCodeDistribution`**: distribuzione probabilistica validata per tutti i 5 livelli di `TriageCode` (valori in `[0, 1]`, somma pari a `1.0`).
7. **`PipelineOptions`**: opzioni operative della pipeline (`OverflowMode`, `EnableDoctorNurseCollaboration`, `MinimumCollaborativeCode`, `DrainAdmittedOnShutdown`) con factory verso `IAdmissionPolicy` e `ITreatmentStaffingPolicy`.
8. **`SimulationConfiguration`**: radice immutabile che aggrega tutte le sezioni e `RandomSeed` opzionale, completa di preset `Default`, metodo `Validate()` e factory verso le policy pure di `Domain`.
9. **Verifica**: compilazione pulita tramite `dotnet build HospitalFlow.slnx` (`0` errori, `0` avvisi con `TreatWarningsAsErrors` attivo).

