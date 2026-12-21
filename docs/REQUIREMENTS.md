# Requisiti di Sistema — HospitalFlow

Questo documento raccoglie i requisiti funzionali, non funzionali, i vincoli di dominio e le invarianti di correttezza di **HospitalFlow** (simulatore concorrente e asincrono di pronto soccorso in C# e **.NET 10**).

## 1. Obiettivo e perimetro

**HospitalFlow** simula il funzionamento di un pronto soccorso nell'arco di una giornata accelerata per analizzare e dimostrare in modo pratico i principali problemi dei sistemi concorrenti e asincroni:

- pattern **Produttore–Consumatore** con buffer limitato;
- gestione di **code a priorità** con ordinamento FIFO interno;
- coordinamento di **risorse limitate** (infermieri e medici);
- prevenzione della **starvation** mediante meccanismi di *aging*;
- raccolta thread-safe di **metriche e statistiche** di fine giornata;
- esecuzione **asincrona non bloccante** e chiusura ordinata (*graceful shutdown*).

Il perimetro riguarda un'applicazione **Console** single-process (senza database o servizi esterni di rete).

---

## 2. Requisiti Funzionali (RF)

### RF-01 — Generazione pazienti
- **RF-01.1**: Generare pazienti in modo asincrono durante la durata configurata della giornata simulata, con intervalli variabili.
- **RF-01.2**: Assegnare a ogni paziente un identificativo univoco (`PatientId`), l'istante di arrivo, il codice di priorità iniziale (`TriageCode`), e le durate stimate di triage e di visita/trattamento.
- **RF-01.3**: Supportare una distribuzione configurabile delle probabilità dei codici di priorità.
- **RF-01.4** *(estensione prevista)*: Supportare più canali di arrivo indipendenti (es. accessi spontanei e ambulanze con priorità o frequenze differenziate).

### RF-02 — Sala d'attesa a capacità limitata
- **RF-02.1**: Limitare la capienza della sala d'attesa a un valore configurabile `N > 0`.
- **RF-02.2**: Applicare una politica esplicita di overflow quando la sala è piena:
  - *dirottamento immediato*: il paziente viene indirizzato verso un altro ospedale, marcato come dirottato e conteggiato nelle statistiche;
  - *backpressure/attesa* *(opzione configurabile)*: il produttore attende che si liberi un posto.
- **RF-02.3**: Verificare capienza e ammissione in modo atomico per impedire il superamento di `N` in caso di arrivi simultanei.

### RF-03 — Code in base alla priorità e anti-starvation
- **RF-03.1**: Organizzare i pazienti in attesa di visita in base al livello di urgenza effettivo.
- **RF-03.2**: Garantire rigoroso ordine **FIFO** tra pazienti con la stessa priorità effettiva.
- **RF-03.3**: Applicare una politica di **aging** (invecchiamento): se un paziente supera la soglia massima di attesa per il proprio codice, la sua priorità viene promossa al livello superiore.
- **RF-03.4**: Tracciare sia il codice originale sia il codice effettivo corrente, oltre al numero e all'istante delle promozioni subite.

### RF-04 — Gestione di medici e infermieri limitati
- **RF-04.1**: Gestire un pool configurabile di `I` infermieri (dedicati al triage e alla stabilizzazione iniziale).
- **RF-04.2**: Gestire un pool configurabile di `M` medici (dedicati alla visita e al trattamento).
- **RF-04.3**: Tracciare lo stato di ogni risorsa (libera/occupata), il paziente assegnato e il tempo cumulativo di lavoro e inattività.
- **RF-04.4** *(estensione prevista)*: Modellare casi critici che richiedono la collaborazione congiunta di medico e infermiere, utilizzando un protocollo privo di deadlock.

### RF-05 — Ciclo di vita della simulazione
- **RF-05.1**: Rendere configurabili i parametri principali senza modificare la logica: durata giornata, scala temporale, capacità sala `N`, numero infermieri `I`, numero medici `M`, probabilità codici, soglie di aging e `seed` casuale.
- **RF-05.2**: Avviare ed eseguire gli stadi in modo asincrono e non bloccante.
- **RF-05.3**: Al termine della giornata simulata, fermare i nuovi arrivi ed eseguire il *drain* ordinato dei pazienti già ammessi prima di chiudere il sistema.
- **RF-05.4**: Supportare l'arresto anticipato pulito su richiesta utente (`Ctrl+C`), rilasciando tutte le risorse e stampando lo stato raggiunto.

### RF-06 — Statistiche e analisi di fine giornata
Al termine della simulazione il sistema deve produrre un report contenente:
- **Volumi**: pazienti generati, ammessi, dimessi/trattati, dirottati e rimasti in attesa o in corso.
- **Tempi per codice di priorità**: attesa minima, media e massima (ed eventualmente percentili come p95) e tempo medio di permanenza totale.
- **Indicatori di starvation**: numero di promozioni da *aging*, pazienti che hanno superato la soglia critica di attesa, pazienti non ancora serviti a fine giornata.
- **Efficienza risorse**: percentuale di utilizzo di medici e infermieri, tempo medio di inattività, lunghezza massima delle code, saturazione della sala d'attesa.
- **Sintesi diagnostica**: segnalazione sintetica di eventuali colli di bottiglia o squilibri tra domanda e capacità (es. triage saturo vs pool medici saturo).

---

## 3. Ciclo di vita del paziente (transizioni ammesse)

Le transizioni di stato sono esplicite e vincolate secondo le regole di dominio:

```mermaid
stateDiagram-v2
    [*] --> Arrivato
    Arrivato --> InSalaAttesa : "Posto disponibile"
    Arrivato --> Dirottato : "Sala piena (overflow)"
    InSalaAttesa --> InTriage : "Infermiere assegnato"
    InTriage --> InCodaMedica : "Triage completato"
    InCodaMedica --> InTrattamento : "Medico assegnato"
    InTrattamento --> Dimesso : "Trattamento completato"
    Dirottato --> [*]
    Dimesso --> [*]
```

*(Nota: un paziente in `InCodaMedica` può subire una o più promozioni di priorità per **aging** senza cambiare stato.)*

---

## 4. Requisiti Non Funzionali (RNF)

| ID | Categoria | Descrizione |
| --- | --- | --- |
| **RNF-01** | **Correttezza concorrente** | Thread-safety garantita su sala d'attesa, code, pool risorse e statistiche: nessuna race condition, perdita, duplicazione o doppia assegnazione. |
| **RNF-02** | **Assenza di deadlock e livelock** | Progresso garantito finché esistono pazienti in attesa e risorse libere; nessun ciclo di attesa circolare né riassegnazione sterile continua. |
| **RNF-03** | **Equità (Fairness)** | Sotto carico sostenuto i codici a bassa priorità non devono restare bloccati indefinitamente. |
| **RNF-04** | **Efficienza asincrona** | Utilizzo esclusivo di operazioni asincrone non bloccanti (`async/await`); vietati `Thread.Sleep` e attese sincrone nei task asincroni. |
| **RNF-05** | **Riproducibilità** | Supporto a un `seed` configurabile per riprodurre identicamente gli scenari e confrontare configurazioni diverse. |
| **RNF-06** | **Osservabilità** | Output console ordinato, leggibile e thread-safe, gestito da un unico componente di presentazione. |
| **RNF-07** | **Manutenibilità ed estensibilità** | Architettura modulare coerente con principi **DDD** e **SOLID**, con chiara separazione tra dominio, scheduling, simulazione, telemetria e UI. |
| **RNF-08** | **Resilienza e shutdown pulito** | Nessuna eccezione silenziosa nei task in background; propagazione sistematica del `CancellationToken` e rilascio garantito delle risorse. |

---

## 5. Invarianti e criteri di verifica

Al termine di ogni esecuzione (sia completa sia interrotta) devono essere rispettate le seguenti invarianti:

1. **Conservazione dei pazienti**:
   `Generati == Dimessi + Dirottati + Rimasti (in attesa o in corso)`
2. **Rispetto della capienza**: il numero di pazienti presenti contemporaneamente nella sala d'attesa non deve mai superare `N`.
3. **Mutua esclusione sulle risorse**: uno stesso infermiere o medico non può seguire più di un paziente nello stesso istante.
4. **Unicità dell'elaborazione**: ogni paziente ammesso attraversa al massimo una volta lo stadio di triage e al massimo una volta quello di trattamento.
5. **Ordine FIFO locale**: a parità di priorità effettiva, un paziente arrivato prima in coda viene servito prima di uno arrivato dopo.
6. **Validità delle metriche**: nessuna attesa o durata negativa; `min <= media <= max` per ogni codice di priorità con almeno un campione.

---

## 6. Decisioni di dominio

1. **Scala dei codici di triage** *(confermata)*: scala a **5 livelli** (`White`, `Green`, `LightBlue`, `Orange`, `Red` — Bianco, Verde, Azzurro, Arancione, Rosso).
2. **Politica di overflow della sala d'attesa**: dirottamento immediato come comportamento predefinito oppure attesa esterna (*backpressure*, entrambi supportati tramite `IAdmissionPolicy`).
3. **Collaborazione Medico–Infermiere** *(confermata)*: stadi disaccoppiati come modalità predefinita (`DoctorOnlyStaffingPolicy`), con modalità **opzionale** di collaborazione congiunta Medico–Infermiere (`CriticalCaseCollaborationPolicy` + `CollaborativeTreatmentService`) per i codici critici, acquisendo le risorse sempre nell'ordine globale `Nurse -> Doctor`.
4. **Modalità di visualizzazione console** *(da confermare)*: log cronologico degli eventi in streaming oppure dashboard riepilogativa aggiornata periodicamente, seguita dal report finale dettagliato.
