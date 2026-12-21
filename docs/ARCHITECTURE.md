# Architettura - HospitalFlow

Questo documento descrive l'architettura software, la struttura modulare, le scelte di design (**DDD**, **SOLID**) e le garanzie di concorrenza di **HospitalFlow**.

## 1. Stile architetturale

L'architettura adottata é un **Monolite Modulare a Pipeline Asincrona (Layered + Producer/Consumer)** contenuto in un singolo progetto Console **.NET 10** (`net10.0`).

Questa scelta bilancia chiarezza progettuale e semplicità:
- evita un unico file `Program.cs` difficile da comprendere, mantenere e testare;
- evita la complessità non necessaria di una soluzione multi-progetto con eccessivo boilerplate;
- rende espliciti i concetti chiave di TPSIT (produttori/consumatori, buffer limitati, code a priorità, *aging*, gestione risorse concorrenti, *graceful shutdown*).

---

## 2. Flusso della pipeline asincrona

La simulazione é suddivisa in stadi disaccoppiati comunicanti tramite code asincrone e strutture protette in memoria:

```mermaid
flowchart LR
    P["Produttori (Arrivi pazienti)"] --> W["Sala d'attesa limitata (Capacità N)"]
    W -- "Sala piena" --> D["Dirottati"]
    W --> T["Pool Infermieri (Triage - I worker)"]
    T --> Q["Scheduler a priorità (Code + FIFO + Aging)"]
    Q --> M["Pool Medici (Trattamento - M worker)"]
    M --> O["Dimessi"]
    P -. "Domain Events" .-> S["Aggregatore Telemetria"]
    W -. "Domain Events" .-> S
    T -. "Domain Events" .-> S
    Q -. "Domain Events" .-> S
    M -. "Domain Events" .-> S
    D -. "Domain Events" .-> S
    S --> R["Console Presenter (Log e Report finale)"]
```

- I **produttori** emettono pazienti secondo il ritmo configurato.
- La **sala d'attesa** agisce da buffer limitato a capienza `N` e applica in modo atomico la politica di ammissione/overflow.
- Gli **infermieri** completano il triage, consegnano il paziente allo scheduler medico e si rilasciano **immediatamente** (nessun *hold and wait* tra stadi).
- Lo **scheduler** mantiene le code per urgenza in ordine FIFO e applica le promozioni *anti-starvation (aging)*.
- I **medici** prelevano il paziente con priorità effettiva piú alta, simulano il trattamento e rilasciano sempre la risorsa al termine.
- La **telemetria** raccoglie eventi immutabili in modo non bloccante per costruire le statistiche finali e gli snapshot periodici.

---

## 3. Moduli e regola delle dipendenze

```text
src/HospitalFlow/
+-- Configuration/   # Parametri immutabili della simulazione
+-- Domain/          # Modello di dominio puro (DDD)
+-- Scheduling/      # Code a priorità, FIFO interno e aging
+-- Simulation/      # Pipeline asincrona, worker e orchestratore
+-- Telemetry/       # Raccolta eventi thread-safe e calcolo KPI
+-- Presentation/    # Rendering console serializzato
+-- Program.cs       # Composition Root (Pure DI, avvio, Ctrl+C)
```

```mermaid
flowchart TD
    Program["Program.cs (Composition Root)"] --> Simulation
    Program --> Presentation
    Program --> Telemetry
    Program --> Configuration
    Simulation["Simulation"] --> Scheduling
    Simulation --> Domain
    Simulation --> Telemetry
    Simulation --> Configuration
    Scheduling["Scheduling"] --> Domain
    Scheduling --> Configuration
    Telemetry["Telemetry"] --> Domain
    Presentation["Presentation"] --> Telemetry
    Presentation --> Domain
    Configuration["Configuration"] --> Domain
```

| Modulo | Responsabilità principale | Dipendenze consentite |
| --- | --- | --- |
| `Domain` | Entità, Value Objects, Domain Events, invarianti, policy pure di dominio | *Nessuna* |
| `Configuration` | Parametri di simulazione validati e immutabili | `Domain` |
| `Scheduling` | Coda di priorità, ordinamento FIFO, promozione *aging*, estrazione asincrona | `Domain`, `Configuration` |
| `Simulation` | Generatori arrivi, gestione sala d'attesa, worker infermieri/medici, orchestratore | `Domain`, `Scheduling`, `Telemetry`, `Configuration` |
| `Telemetry` | Ricezione eventi non bloccante, aggregazione metriche, snapshot in sola lettura | `Domain` |
| `Presentation` | Unico modulo autorizzato a scrivere su `Console` (log, dashboard, report) | `Telemetry`, `Domain` |
| `Program.cs` | Assemblaggio delle dipendenze (*Pure DI*), lettura config e gestione `Ctrl+C` | Tutti |

**Vincolo chiave**: `Domain` non dipende da alcuna infrastruttura (`Console`, `Channel`, `SemaphoreSlim`, `Task.Delay`, `Random.Shared` diretto). `Simulation` e `Scheduling` non conoscono `Presentation`.

---

## 4. Applicazione di DDD e SOLID

### Domain-Driven Design (DDD) pragmatico
- **Linguaggio Ubiquo**: terminologia sanitaria coerente tra codice, eventi, log e documentazione (`Patient`, `PatientId`, `TriageCode`, `WaitingRoom`, `Nurse`, `Doctor`, `Triage`, `Treatment`, `Admission`, `Diversion`, `AgingPromotion`, `Discharge`).
- **Bounded Context**: separazione netta tra *Operazioni di Pronto Soccorso* (`Domain`, `Scheduling`, `Simulation`), *Analisi e Telemetria* (`Telemetry`) e *Presentazione* (`Presentation`).
- **Value Objects**: tipi immutabili con validazione alla creazione (identificativi, durate, statistiche, parametri di configurazione).
- **Entità e invarianti**: lo stato del paziente cambia esclusivamente attraverso metodi di dominio espliciti che validano la transizione consentita.
- **Domain Events**: fatti immutabili emessi al passato (`PatientArrived`, `PatientAdmitted`, `PatientDiverted`, `PatientPriorityPromoted`, `TriageCompleted`, `TreatmentStarted`, `PatientDischarged`).
- **Domain Services / Policy**: incapsulamento di regole pure trasversali (es. calcolo priorità effettiva, criterio di promozione *aging*, decisione di overflow).


## 5. Primitive e scelte consigliate in .NET 10

| Aspetto | Primitiva / Pattern consigliato | Motivazione |
| --- | --- | --- |
| **Buffer sala d'attesa** | `Channel` a capacit� limitata (*bounded*) | Pattern Produttore/Consumatore nativo, asincrono e thread-safe; gestisce in modo atomico sia dirottamento immediato sia *backpressure*. |
| **Pool Infermieri / Medici** | Worker task asincroni dedicati (eventualmente `SemaphoreSlim` per risorse aggiuntive) | Modella naturalmente capacità limitata senza bloccare i thread del ThreadPool. |
| **Scheduler priorità + Aging** | Coda/struttura per priorità con chiave `(priorit� effettiva, sequenza FIFO)`, protetta da `System.Threading.Lock` | Sezioni critiche minime e veloci, mai mantenute attraverso un `await`. |
| **Tempo simulato** | `Task.Delay` / `PeriodicTimer` + `CancellationToken` (con astrazione `TimeProvider`) | Nessun `Thread.Sleep`; scala temporale configurabile e test deterministici. |
| **Telemetria** | `Channel` dedicato con singolo aggregatore (o contatori atomici `Interlocked`) | Rimuove la contesa sui lock tra i worker sanitari durante il calcolo delle statistiche. |
| **Output console** | Unico *presenter* serializzato | Previene righe sovrapposte, colori incoerenti e rallentamenti dei worker causati dall'I/O console. |
| **Composizione** | *Pure DI* manuale in `Program.cs` | Zero framework superflui; dipendenze esplicite e facilmente leggibili. |

---

## 6. Concorrenza, starvation e prevenzione deadlock

### Rischi principali e mitigazioni

| Rischio | Causa tipica nel dominio | Strategia di mitigazione |
| --- | --- | --- |
| **Race condition** | Controllo e inserimento non atomici in sala d'attesa; doppia assegnazione risorse; contatori statistici non sincronizzati | Ammissione atomica tramite buffer bounded, lock minimi solo in memoria su scheduling, telemetria serializzata o atomica. |
| **Starvation** | Flusso elevato di codici urgenti che blocca indefinitamente i codici lievi | Meccanismo di **aging** (promozione automatica dopo soglia) e monitoraggio esplicito delle attese massime. |
| **Livelock** | Worker che rilasciano e ritentano continuamente risorse in contesa senza avanzare | Ordinamento deterministico e breve *backoff* casuale in caso di retry. |
| **Priority inversion** | Risorse o sezioni critiche trattenute a lungo da casi a bassa priorità mentre un urgente attende | Sezioni critiche brevissime e rilascio immediato dopo ogni stadio. |
| **Thread Pool starvation** | Attese sincrone bloccanti dentro task asincroni | Divieto di `Thread.Sleep`, `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`. |
| **Console interleaving** | Scrittura concorrente da pi� task verso `Console` | Un solo componente proprietario della console in `Presentation`. |

### Condizioni di Coffman e prevenzione deadlock
Un deadlock richiede la presenza simultanea di *mutua esclusione*, *hold and wait*, *no preemption* e *attesa circolare*. Gli scenari tipici in **HospitalFlow** sono:
1. **Ordine invertito di acquisizione risorse**: un flusso acquisisce *Infermiere ? Medico* e un altro *Medico ? Infermiere*.
2. **Acquisizione parziale multi-risorsa**: due pazienti critici acquisiscono una sola delle due risorse necessarie e attendono l'altra senza rilasciare quella già presa.
3. **Stallo da backpressure circolare**: la postazione di triage non viene liberata finch� il medico non é pronto, ma i medici dipendono dagli infermieri per avanzare.
4. **Lock sincrono attraverso `await`**: trattenere una sezione critica esclusiva in attesa di un'operazione asincrona che richiede lo stesso lock.

**Regole architetturali anti-deadlock**:
- **Disaccoppiamento degli stadi**: l'infermiere rilascia sempre la propria risorsa prima che un medico prenda in carico il paziente.
- **Ordinamento globale fisso**: qualora un caso richieda piú risorse contemporaneamente, acquisirle sempre nello stesso ordine globale (oppure tramite *try-acquire* atomico con timeout e rilascio).
- **Sezioni critiche minime**: mai eseguire `await` o I/O dentro un lock sincrono.
- **Rilascio garantito**: restituire sempre la risorsa anche in caso di eccezione o cancellazione.

---

## 7. Protocollo di chiusura ordinata (Graceful Shutdown)

Per rispettare l'invariante di conservazione dei pazienti ed evitare task orfani o deadlock in chiusura, la terminazione segue rigorosamente l'ordine topologico da monte verso valle:

1. **Interruzione dei produttori**: stop alla generazione di nuovi pazienti.
2. **Chiusura della sala d'attesa**: segnalazione che non entreranno nuovi pazienti nel buffer.
3. **Drain dei consumatori**: attesa dello smaltimento dei pazienti già ammessi da parte di infermieri, scheduler e medici (o interruzione immediata controllata in caso di `Ctrl+C`).
4. **Chiusura della telemetria**: completamento del canale eventi e attesa che l'aggregatore elabori tutti i messaggi residui.
5. **Report finale**: generazione dello snapshot definitivo e stampa ordinata tramite `Presentation`.

---

## 8. Punti di estensione futuri

La separazione modulare consente di evolvere il progetto senza riscrivere il motore di simulazione:
- aggiunta di nuovi profili di arrivo (es. ondate/picchi, ambulanze dedicate);
- introduzione di politiche di scheduling alternative (es. *aging* non lineare, quote riservate ai codici bassi);
- supporto a casi critici multi-risorsa (coordinatore di acquisizione atomica in `Scheduling`);
- esportazione dei risultati su file CSV/JSON in `Presentation` o `Telemetry`;
- aggiunta di una suite di test automatici (`tests/HospitalFlow.Tests`) per verificare invarianti di conservazione, concorrenza e assenza di starvation con `TimeProvider` e `seed` controllati.
