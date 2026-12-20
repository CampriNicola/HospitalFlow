# AGENTS.md — Linee guida e vincoli per HospitalFlow

Questo documento definisce requisiti, architettura, principi di design (**DDD**, **SOLID**) e regole di concorrenza che ogni sviluppatore o agente AI deve rispettare lavorando su **HospitalFlow**.

## 1. Contesto e stack tecnologico

- **Obiettivo**: simulare un pronto soccorso come sistema concorrente e asincrono (produttori/consumatori, code a priorità, risorse limitate, prevenzione starvation, statistiche di fine giornata).
- **Tecnologia**: C# e **.NET 10** (`net10.0`), applicazione Console.
- **Soluzione**: `HospitalFlow.slnx`.
- **Stile progettuale**: Monolite modulare a pipeline asincrona dentro un singolo progetto Console (evitare sia un unico file `Program.cs` sia over-engineering multi-progetto non richiesto).

## 2. Struttura del repository e regola delle dipendenze

```text
HospitalFlow/
├── src/
│   └── HospitalFlow/
│       ├── Configuration/   # Parametri di simulazione (durata, capacità, pool, seed, soglie aging)
│       ├── Domain/          # Modello di dominio puro (DDD: Entity, Value Object, Event, Policy)
│       ├── Scheduling/      # Code a priorità, ordinamento FIFO interno, anti-starvation (aging)
│       ├── Simulation/      # Pipeline asincrona (produttori, triage, medici, orchestratore)
│       ├── Telemetry/       # Raccolta thread-safe degli eventi e calcolo statistiche finali
│       ├── Presentation/    # Rendering console serializzato (log, dashboard, report)
│       └── Program.cs       # Composition Root (Pure DI, configurazione, gestione Ctrl+C)
├── docs/
│   ├── ARCHITECTURE.md
│   ├── REQUIREMENTS.md
│   ├── EXPERIMENTS.md
│   └── AI_USAGE.md
├── prompts/                 # Prompt tracciati nelle varie fasi di progetto
├── AGENTS.md
├── README.md
├── .gitignore
└── HospitalFlow.slnx
```

### Regola delle dipendenze
- `Domain` **non dipende da nessun altro modulo** e non contiene codice infrastrutturale (no `Console`, no `Channel`, no `SemaphoreSlim`, no `Task.Delay`, no `Random.Shared` diretto).
- `Configuration` può dipendere solo da `Domain`.
- `Scheduling` dipende da `Domain` e `Configuration`.
- `Telemetry` dipende da `Domain`.
- `Simulation` dipende da `Domain`, `Scheduling`, `Telemetry` e `Configuration` (mai da `Presentation`).
- `Presentation` dipende da `Telemetry` e `Domain` (consuma snapshot in sola lettura e/o eventi).
- `Program.cs` è l'unico punto autorizzato a comporre e collegare tutte le implementazioni concrete.

---

## 3. Requisiti Funzionali (RF)

1. **Generazione pazienti**: produzione asincrona di pazienti durante la giornata simulata con intervalli variabili, identificativo univoco, istante di arrivo, codice di priorità e durate stimate di triage e visita (supportare eventualmente più canali di arrivo, es. spontanei e ambulanze).
2. **Sala d'attesa a capacità limitata**: capienza massima `N` con politica esplicita di overflow in caso di sala piena (dirottamento immediato e conteggio, oppure backpressure/attesa configurabile).
3. **Code in base alla priorità**: gestione di code distinte per urgenza, ordine rigoroso **FIFO** a parità di priorità e meccanismo **anti-starvation (aging)** che promuove la priorità dopo una soglia massima di attesa.
4. **Medici e infermieri limitati**: pool configurabili di `I` infermieri (triage/stabilizzazione) e `M` medici (visita/trattamento), con tracciamento di stato (libero/occupato), assegnazioni e tempi di lavoro.
5. **Ciclo di vita della simulazione**: parametri configurabili (durata, scala temporale, capacità, risorse, probabilità codici, soglie aging, seed), esecuzione asincrona, *drain* ordinato dei pazienti già ammessi a fine giornata e arresto pulito su richiesta (es. `Ctrl+C`).
6. **Statistiche e analisi di fine giornata**:
   - volumi: generati, ammessi, trattati, dirottati, ancora in attesa/in corso a fine giornata;
   - tempi per codice: attesa minima, media, massima (ed eventualmente percentili) e tempo medio di permanenza;
   - indicatori di starvation: promozioni da *aging*, superamenti soglia critica, pazienti non serviti;
   - efficienza risorse: utilizzo di medici e infermieri, tempo medio di inattività, lunghezza massima delle code, saturazione della sala d'attesa;
   - sintesi diagnostica finale (es. identificazione colli di bottiglia).

## 4. Requisiti Non Funzionali (RNF)

- **Correttezza concorrente (Thread-safety)**: nessuna race condition, nessuna perdita o duplicazione di pazienti, nessuna doppia assegnazione dello stesso medico/infermiere.
- **Assenza di deadlock e livelock**: progresso garantito del sistema finché ci sono risorse libere e pazienti in attesa.
- **Equità (Fairness)**: i pazienti a bassa priorità non devono subire starvation indefinita sotto carico sostenuto.
- **Efficienza asincrona**: usare `async/await` non bloccante (vietati `Thread.Sleep` e attese sincrone nei task asincroni).
- **Determinismo e riproducibilità**: supportare un `seed` configurabile per ripetere esattamente uno scenario e confrontare configurazioni diverse.
- **Osservabilità**: output console leggibile, ordinato e thread-safe (un solo punto scrive su `Console`).
- **Manutenibilità ed estensibilità**: moduli ben separati, codice pulito e testabile.
- **Resilienza e graceful shutdown**: nessuna eccezione silenziosa nei task in background; rilascio garantito di tutte le risorse.

### Invariante fondamentale di correttezza
Al termine di ogni simulazione deve sempre valere:

`Generati == Dimessi/Trattati + Dirottati + Rimasti (in attesa o in corso)`

---

## 5. Principi Domain-Driven Design (DDD)

Applicare il DDD in modo **pragmatico** al dominio del Pronto Soccorso, senza introdurre complessità artificiale:

1. **Linguaggio Ubiquo (Ubiquitous Language)**
   - Usare in codice, commenti, log e documentazione gli stessi termini del dominio sanitario (es. `Patient`, `PatientId`, `TriageCode`, `WaitingRoom`, `Nurse`, `Doctor`, `Triage`, `Treatment`, `Admission`, `Diversion`, `AgingPromotion`, `Discharge`).
   - Evitare nomi vaghi o puramente tecnici come `Item`, `Data`, `Manager`, `Helper`, `Processor`, `Service2`.
2. **Bounded Context separati logicamente**
   - **Operazioni di Pronto Soccorso** (`Domain`, `Scheduling`, `Simulation`): regole di ammissione, triage, priorità, aging e trattamento.
   - **Analisi e Telemetria** (`Telemetry`): aggregazione eventi e calcolo KPI di fine giornata.
   - **Presentazione** (`Presentation`): visualizzazione console e formattazione report.
3. **Value Objects**
   - Preferire tipi immutabili con semantica di valore per identità e grandezze di dominio (es. `PatientId`, `ResourceId`, durate simulate, metriche di attesa, configurazioni non mutabili).
   - Validare le invarianti alla creazione (es. capacità > 0, durate non negative, probabilità valide).
4. **Entità (Entities) e Aggregate Roots**
   - Le entità hanno identità stabile (`Patient`, risorse sanitarie) e proteggono il proprio stato: **nessuno stato mutabile esposto con setter pubblici incontrollati**.
   - Le transizioni di stato del paziente devono essere esplicite e valide secondo il ciclo di vita:
     `Arrivato -> InSalaAttesa -> InTriage -> InCodaMedica -> InTrattamento -> Dimesso`
     (oppure `Arrivato -> Dirottato` in caso di sala piena).
   - Ogni modifica di stato deve avvenire tramite metodi espressivi di dominio che verificano la validità della transizione.
5. **Domain Events**
   - Rappresentare ogni fatto rilevante del dominio come evento immutabile al passato (es. `PatientArrived`, `PatientAdmitted`, `PatientDiverted`, `PatientPriorityPromoted`, `TriageCompleted`, `TreatmentStarted`, `PatientDischarged`).
   - La Telemetria e la UI reagiscono agli eventi o leggono snapshot immutabili; il `Domain` non conosce chi ascolta.
6. **Domain Services / Policy**
   - Incapsulare in servizi/policy di dominio puri la logica che coinvolge più concetti o criteri variabili (es. calcolo della priorità effettiva, regola di aging, decisione di ammissione/overflow).
7. **Purezza del Domain**
   - Il modulo `Domain` non deve dipendere da primitive di concorrenza, timer, console o filesystem. Il tempo va passato esplicitamente come valore o tramite astrazione (`TimeProvider`).

---

## 6. Principi SOLID (Domain e resto del codice)

Ogni modulo del progetto deve applicare rigorosamente i principi SOLID:

- **S — Single Responsibility Principle**
  - Ogni classe/record deve avere una sola responsabilità chiara.
  - Non mescolare nella stessa classe generazione pazienti, logica di priorità, esecuzione delle visite, calcolo delle medie e scrittura su `Console`.
- **O — Open/Closed Principle**
  - Progettare i punti di variazione per essere estesi tramite nuove implementazioni senza dover riscrivere il motore di simulazione:
    - strategie di generazione arrivi (es. costante, casuale, picchi, ambulanze);
    - strategie di overflow della sala d'attesa (es. dirottamento vs backpressure);
    - strategie di scheduling/aging (es. solo priorità+FIFO, aging lineare, quote);
    - output e formattazione report (es. console streaming, dashboard, eventuale export CSV/JSON).
- **L — Liskov Substitution Principle**
  - Ogni implementazione alternativa di un'interfaccia o strategia deve rispettare pienamente il contratto atteso: thread-safety, rispetto del `CancellationToken`, assenza di blocchi nascosti e preservazione delle invarianti di dominio.
- **I — Interface Segregation Principle**
  - Preferire interfacce piccole, coese e orientate al consumer (es. separare il contratto per *pubblicare eventi* da quello per *leggere snapshot statistici*; separare chi accoda un paziente da chi lo estrae).
  - Non creare interfacce "tuttofare" (`IHospitalManager`).
- **D — Dependency Inversion Principle**
  - I moduli di alto livello (`Simulation`, `Scheduling`) dipendono da astrazioni coerenti con il dominio e non da dettagli infrastrutturali concreti (`Console`, file, clock di sistema, `Random.Shared`).
  - L'iniezione delle dipendenze avviene via costruttore e il cablaggio concreto risiede esclusivamente in `Program.cs` (Pure DI).

---

## 7. Regole di concorrenza, async e prevenzione deadlock

1. **Pipeline a stadi disaccoppiati**: gli infermieri completano il triage, consegnano il paziente allo scheduler medico e si rilasciano **immediatamente** (evitare *hold and wait* tra stadi).
2. **Ordinamento globale delle risorse**: se in uno scenario avanzato una procedura richiede simultaneamente più risorse (es. medico + infermiere), acquisirle **sempre nello stesso ordine globale** oppure con acquisizione atomica / *try-acquire* con timeout e rilascio in caso di fallimento.
3. **Sezioni critiche minime e mai asincrone**: proteggere solo brevi operazioni in memoria (es. `enqueue`, `dequeue`, promozione aging). È **vietato** mantenere lock sincroni attraverso un `await` o durante operazioni di I/O.
4. **Rilascio garantito**: ogni risorsa acquisita deve essere restituita sempre, anche in caso di eccezione o cancellazione.
5. **Async pulito**:
   - vietato `async void`;
   - vietati `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` e `Thread.Sleep`;
   - propagare sempre il `CancellationToken`.
6. **Telemetria non bloccante**: il calcolo delle statistiche non deve bloccare né rallentare i worker sanitari; preferire un aggregatore dedicato via canale o operazioni atomiche (`Interlocked`).
7. **Output console serializzato**: un unico componente in `Presentation` è autorizzato a scrivere su `Console`.
8. **Chiusura topologica ordinata**:
   1. interrompere i produttori di nuovi arrivi;
   2. segnalare il completamento della sala d'attesa;
   3. attendere lo smaltimento (*drain*) dei pazienti ammessi da parte di infermieri e medici;
   4. completare il canale di telemetria e attendere l'aggregatore;
   5. stampare il report finale.

---

## 8. Convenzioni operative per gli agenti AI

- **Rispettare l'ambito richiesto**: non scrivere codice quando l'utente chiede analisi, documentazione o sola struttura; procedere per passi piccoli e verificabili.
- **Target e linguaggio**: usare sempre `net10.0`, abilitare nullable reference types ed evitare warning evitabili.
- **Coerenza architetturale**: ogni nuovo file va inserito nel modulo corretto; nessuna logica di dominio in `Program.cs` o `Presentation`.
- **Qualità e testabilità**: favorire codice puro in `Domain` e `Scheduling`, iniettabile con seed/clock controllati per poter verificare invarianti, race condition e starvation.
- **Documentazione tracciabile**: quando cambiano requisiti, architettura o risultati sperimentali, mantenere allineati `docs/REQUIREMENTS.md`, `docs/ARCHITECTURE.md`, `docs/EXPERIMENTS.md` e `docs/AI_USAGE.md`.
- **Riferimento ai file**: non modificare `README.md` finché non viene richiesto esplicitamente.

