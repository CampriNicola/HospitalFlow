# Prompt 01 — Initial Project Analysis

## Metadati
- **Fase**: Analisi preliminare del problema (pre-progettazione)
- **Data**: 2026-12-20
- **Obiettivo**: Ottenere un'analisi generale di **HospitalFlow** senza scrivere codice, coprendo requisiti funzionali e non funzionali, architettura ideale, problematiche di concorrenza e possibili deadlock.
- **Vincolo esplicito**: Nessuna generazione di codice.

---

## Prompt originale

> HospitalFlow l'obbiettivo è simulare un pronto soccorso in cui si presentano diversi pazienti, con priorità diverse Si dovra gestire: generazione di pazienti, sala d'attesa con capacità limitata, code in base alla prorità, medici e infermieri limitati, statistiche e analisi a fine giornata (starvation, produttori/consumatori, async) Non scrivere il codice Fai un analisi generale del problema includendo: requesiti funzionali e non, architettura ideale, problematiche di concorrenza e possibili deadlock

---

## Output ottenuto (sintesi)
L'analisi ha prodotto:
1. Inquadramento del pronto soccorso come pipeline **Produttore–Consumatore** con buffer limitato e risorse scarse.
2. Elenco dei **Requisiti Funzionali (RF)** e **Non Funzionali (RNF)** poi consolidati in `docs/REQUIREMENTS.md`.
3. Proposta di **architettura a pipeline a stadi disaccoppiati** (produttori → sala d'attesa → triage infermieri → scheduler priorità/FIFO/aging → medici → dimessi + telemetria e presenter console), poi approfondita in `docs/ARCHITECTURE.md`.
4. Analisi delle **problematiche di concorrenza** (race condition, starvation, livelock, priority inversion, thread pool starvation, console interleaving).
5. Analisi dei **possibili deadlock** tramite le condizioni di Coffman e relative strategie di prevenzione.
6. Elenco di 4 decisioni progettuali da confermare prima dell'implementazione (scala codici triage, politica sala piena, collaborazione medico-infermiere, modalità output console).

