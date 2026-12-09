# Ricerca - Valutazione automatica della pronuncia catanese

Data: 26 novembre 2026. Scopo: capire se e come Siculingo può offrire una **valutazione automatica reale** della pronuncia catanese (non solo "registra e riascolta"), senza modificare l'app, scaricare modelli, inviare audio o rilasciare nulla. Nessun modello è stato scaricato e nessun audio è stato inviato: sono state lette solo pagine di documentazione ed elenchi pubblici.

Legenda delle prove:
- **[V]** = pagina/elenco aperto e controllato da me il 26/11/2026 (con grep sull'elenco quando si afferma un'assenza).
- **[S]** = da risultato di ricerca/abstract; pagina non letta per intero.
- **[NV]** = non verificato / conoscenza generale da controllare.

## 1. Conclusione in breve

1. **Nessun servizio commerciale verificato documenta la valutazione della pronuncia del siciliano/catanese.** Le tabelle di Azure, Google e AWS includono `it-IT` ma non `scn` per il riconoscimento; Azure non elenca `scn` neanche per Pronunciation Assessment. Un risultato `it-IT` non è una misura validata della pronuncia catanese.
2. **Esiste una base open per il riconoscimento/allineamento di siciliano**, ma debole: MMS ha `scn` solo come *identificazione della lingua* (LID), non come ASR né TTS; Whisper non ha `scn`; Common Voice non risulta avere `scn` nei metadati letti. I corpora accademici siciliani esistono (archivio ALS/CSFLS) ma sono per consultazione, senza licenza di riuso verificata.
3. **Riconoscimento/allineamento del dialetto ≠ valutazione della pronuncia ≠ validità sul catanese reale.** Sono tre problemi distinti (sez. 3). Un ASR può trascrivere bene e non dire nulla su "come" si è pronunciato; un forced aligner funziona anche su parlato sbagliato; e un punteggio può essere ben calibrato sull'italiano e arbitrario sul catanese.
4. **Percorso realistico:** MVP *a frasi chiuse* (script noto, 20-40 enunciati), con un punteggio di tipo GOP/allineamento su un modello fonetico multilingue **calibrato su registrazioni di parlanti catanesi valutate da revisori umani**. Vale solo se i cancelli di accettazione (sez. 8) sono superati; altrimenti la funzione resta nascosta. Non esiste una scorciatoia "chiavi in mano".
5. Il requisito "valutazione automatica reale" è **fattibile solo come ricerca+dati propri**, non come integrazione di un'API. Questo è il messaggio principale per il committente.

## 2. Servizi cloud: lingue e funzioni (fonti prime)

| Servizio | Cosa ho controllato | Esito | Prova |
|---|---|---|---|
| Azure Speech | Elenco lingue: https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support?tabs=pronunciation-assessment (pagina datata 18/11/2026) | La scheda *Pronunciation assessment* elenca 30+ locali, tra cui `it-IT`. Cerca "scn" e "Sicil" nella pagina: **0 occorrenze**. | **[V]** |
| Azure - dettaglio funzioni | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/how-to-pronunciation-assessment | Il testo di riferimento è obbligatorio per i punteggi; granularità fino al fonema; **prosodia solo `en-US`**; nome del fonema (IPA/SAPI) solo `en-US` (IPA) e `en-US`/`zh-CN` (SAPI); fonemi pronunciati effettivi (`NBestPhonemes`) solo `en-US`. Per le altre lingue, compreso `it-IT`, si ottiene solo il **punteggio** per fonema, senza dire quale suono è stato prodotto. | **[V]** |
| Google Cloud Speech-to-Text v2 | https://docs.cloud.google.com/speech-to-text/docs/speech-to-text-supported-languages | `scn`/Sicil: **0**; `it-IT` presente (23 occorrenze). La parola "pronunciation": **0** nella pagina: nessuna funzione di pronunciation assessment elencata *in quella pagina*. Non ho cercato altri prodotti Google. | **[V]** per l'elenco; assenza della funzione **[S]** |
| AWS Transcribe | https://docs.aws.amazon.com/transcribe/latest/dg/supported-languages.html | `scn`/Sicil: **0**; `it-IT` presente (batch e streaming). Nessun cenno di valutazione della pronuncia nei risultati letti. | **[V]** per l'elenco; assenza della funzione **[S]** |

Note critiche:
- "Non elencato" significa solo che il fornitore non dichiara supporto. Non dimostra che il servizio funzioni male né bene sul catanese; ma **non esiste alcuna dichiarazione di qualità** da citare.
- Azure ha *Custom Speech* (addestramento di modelli di riconoscimento per una lingua base supportata): potrebbe adattare `it-IT` con vocabolario catanese. **[NV]** non ho verificato che sia compatibile con Pronunciation Assessment né con audio dialettale; e richiederebbe comunque audio etichettato e trasmesso al cloud. Non va presentato come soluzione.
- Qualsiasi invio di audio a un cloud è trattamento di dati personali (voce): vedi sez. 7.

## 3. Tre problemi diversi (da non confondere)

| Problema | Cosa produce | Cosa NON dimostra |
|---|---|---|
| **ASR dialettale** (audio → testo) | Una trascrizione, di solito con grafia incerta (il siciliano non ha ortografia unica; vedi `RICERCA_PERCORSI_RIPASSO.md`) | Che il suono sia "corretto": un ASR è addestrato per tollerare la variazione e *normalizza* verso la parola attesa |
| **Forced alignment** (audio + testo noto → tempi per parola/fonema) | Confini temporali, punteggi di verosimiglianza | Che la pronuncia sia giusta: l'allineatore allinea anche parlato scorretto; i confini sono meno affidabili proprio dove c'è un errore (vedi Pasi et al. sul GOP senza segmentazione, https://arxiv.org/abs/2507.16838 **[S]**) |
| **Pronunciation assessment** (punteggio sul "quanto vicino al target") | Un punteggio o una diagnosi per fonema/parola | Che il **target** sia catanese: il riferimento è la pronuncia canonica del modello; serve un lessico fonetico catanese e giudizi di parlanti nativi |
| **Validazione su catanese reale** | Correlazione tra punteggio automatico e giudizi umani di catanesi, su parlanti reali (nativi e apprendenti) | È il solo modo di sapere se il punteggio ha senso. Nessuna fonte aperta la fornisce per il catanese |

Corollario: finché il passo 4 non è fatto, qualunque numero mostrato all'utente è un indicatore non validato.

## 4. Candidati open: stato verificato

| Candidato | Cosa copre per il siciliano | Licenza / note | Prova |
|---|---|---|---|
| **Meta MMS** `facebook/mms-1b-all` https://huggingface.co/facebook/mms-1b-all | Checkpoint con adapter per 1162 lingue (testo della scheda). Il `vocab.json` grezzo, letto come tabella, ha **1198 voci**; `ita` presente, `scn` **assente**. Tra i file adapter ho trovato `adapter.ita.*` ma nessun `adapter.scn.*`. | Licenza **CC-BY-NC 4.0** (metadati API): **uso non commerciale**; incompatibile con un prodotto monetizzato senza chiarimenti. | **[V]** |
| MMS - copertura lingue https://dl.fbaipublicfiles.com/mms/misc/language_coverage_mms.html | Tabella con colonne ASR / TTS / LID: `scn` Sicilian ha **solo LID** (✔ nella terza colonna, ASR e TTS vuote); `nap` Napoletano-Calabrese idem; `ita` ha ASR+LID. | Solo identificazione della lingua: dice "questo è siciliano", non trascrive. | **[V]** |
| **Whisper** https://github.com/openai/whisper | Il file `whisper/tokenizer.py` elenca `it`, non `scn`/siciliano. | Whisper non fornisce punteggi di pronuncia; l'eventuale normalizzazione verso l'italiano resta da misurare. | **[V]** |
| **eSpeak NG** (sintesi e conversione fonetica) | Nessun `scn` nell'[elenco ufficiale](https://github.com/espeak-ng/espeak-ng/blob/master/docs/languages.md). | Per le frasi pilota serve un lessico fonetico verificato da un revisore. | **[V]** |
| **Mozilla Common Voice** https://github.com/common-voice/cv-dataset (metadati), https://commonvoice.mozilla.org/en/languages | Nei metadati della pagina del repository: `"scn"` **0** occorrenze; **`"sic"` 0**. Nota: `sic` **non è** il codice del siciliano. Nel registro ISO 639-3 https://iso639-3.sil.org/code/sic `sic` è *Malinguat*, **deprecato**. Il codice del siciliano è `scn`. Non ho potuto leggere l'elenco completo delle lingue (pagina dinamica, 404 sul JSON dei locali), quindi l'assenza è **non conclusiva**. | I dati sono CC0 **[NV]** (verificare per ogni release); repo dei metadati MPL-2.0. Se `scn` esistesse, sarebbe comunque parlato letto e non etichettato per area (Catania) | assenza **[S]**; `sic`≠siciliano **[V]** |
| **TrinacrIA-HITL** https://trinacria-ai.com/info/ | Progetto di ricerca su modelli testo-voce multidialettali siciliani con supervisione umana. La sezione *Data acquisition* dichiara come obiettivo circa 50 ore annotate. | L'obiettivo non conferma disponibilità di dati o modelli, licenza o esistenza di un valutatore di pronuncia catanese. | **[V]** |
| **Archivio delle parlate siciliane (ALS/CSFLS)** https://www.csfls.it/res/edizioni/catalogo/als/archivio-delle-parlate-siciliane/00aps-presentazione/ | La presentazione include **Catania** tra le località e descrive registrazioni dialettali e di italiano regionale. | Consultabilità non equivale a licenza di riuso o di addestramento: va verificata con il CSFLS. | **[V]** |
| Corpora italiani generici (es. survey IEEE https://ieeexplore.ieee.org/document/10872911, iniziativa Phoné https://riviste.fupress.net/index.php/oarj/article/view/3340) | Italiano standard, non siciliano | Utile solo per modelli di base | **[S]** |
| **Metodi di punteggio**: GOP e varianti CTC | Goodness of Pronunciation classico (Witt & Young) e GOP senza segmentazione per modelli CTC/wav2vec2: https://arxiv.org/abs/2507.16838 ; valutati su CMU Kids e speechocean762 (5000 enunciati L2 inglese, 250 parlanti, etichette fonemiche 0/1/2) | Sono metodi, **non** modelli per il catanese. Dimostrano la fattibilità tecnica solo per l'inglese L2. Licenza di speechocean762 **[NV]** | **[S]** |
| Duolingo English Test, ricerca 2025 https://blog.englishtest.duolingo.com/new-research-in-language-learning-a-pronunciation-scoring-model-built-around-intelligibility-not-imitation/ | Gli autori descrivono un modello inglese addestrato su risposte valutate da persone e orientato all'intelligibilità, non alla sola confidenza del riconoscitore. | È un riferimento metodologico, non una validazione del catanese. | **[V]** |

## 5. Cosa significa per il catanese

- **Mancano le tre risorse base**: (a) un lessico fonemico catanese con IPA concordata (varietà, geminazione/raddoppiamento, ḍḍ retroflesso, vocali finali, metafonesi); (b) audio di parlanti catanesi con trascrizione/etichette fonetiche; (c) giudizi di nativi sul "buono/accettabile/da correggere" per apprendenti.
- **Variazione interna**: anche a Catania esistono registri e differenze generazionali; "pronuncia corretta" non è unica. Il target deve essere scelto dal comitato linguistico (come già per le grafie) e dichiarato nell'interfaccia.
- **Italiano regionale**: molti catanesi giovani parlano italiano regionale; mischiare i riferimenti falserebbe il modello.
- **Apprendenti italofoni**: hanno errori sistematici (p.es. raddoppiamenti, vocali), diversi da quelli dei corpus L2 inglesi su cui i metodi GOP sono provati.

## 6. Architetture possibili (e loro limiti onesti)

| Opzione | Cosa fa | Pro | Contro | Giudizio |
|---|---|---|---|---|
| A. Azure `it-IT` PA sul catanese | Punteggio italiano sul parlato catanese | Zero training | Misura l'italianità, penalizza il catanese corretto; senza fonemi (solo punteggio); invio audio a terzi | **Scartata**: indicatore falso |
| B. ASR + confronto testo | Trascrive e confronta con la frase | Semplice | MMS/Whisper non hanno `scn`; ortografia instabile; un ASR perdona gli errori | **Scartata** come "punteggio di pronuncia" |
| C. Modello fonetico multilingue + allineamento al lessico catanese + GOP | Punteggio per fonema vs target IPA | Misura vicina al problema; funziona su frasi chiuse; esegue anche in locale | Serve lessico fonemico e **calibrazione umana**; modelli MMS sono non commerciali (verificare modelli alternativi con licenza permissiva) | **Candidata MVP**, a cancelli |
| D. Fine-tuning di un modello su dati catanesi propri | Riconoscitore fonemico catanese | Qualità potenzialmente migliore | Servono molte ore di audio etichettato e consensi; costo alto | Fase 2, dopo i cancelli |
| E. Confronto con registrazioni di riferimento (DTW/embedding) | Distanza da una voce modello | Nessuna etichetta fonemica | Sensibile a voce/sesso/microfono; non è "pronuncia" | Solo come segnale secondario |

## 7. Dati, licenze e privacy

- **La voce è dato personale** (e può permettere l'identificazione); se usata per identificare univocamente può rientrare nei dati biometrici (art. 9 GDPR) **[NV]**: va chiesto un parere legale. L'app ha già un'informativa privacy e la cancellazione dell'account (README); l'audio richiede **consenso specifico e separato**, mai incluso nei termini beta.
- **Principio MVP**: elaborazione **sul dispositivo o in un servizio sotto controllo del progetto**; nessun invio a Azure/Google/AWS in fase di ricerca; audio **non conservato** per default; conservazione solo di punteggi e metadati minimi. Per costruire il dataset di calibrazione: consenso esplicito, opzione di revoca, cancellazione a richiesta, pseudonimizzazione, minori esclusi (o consenso dei genitori, parere legale).
- **Licenze**: MMS = CC-BY-NC 4.0 **[V]** (non commerciale); Common Voice CC0 **[NV]**; archivio ALS/CSFLS = nessuna licenza di riuso verificata, serve accordo; TrinacrIA = nessuna licenza trovata. Nessun dato siciliano di terzi va copiato nel repository.
- **Compenso e proprietà delle registrazioni** dei parlanti reclutati: da definire per iscritto.
- **Affermazioni commerciali**: non scrivere nell'app o nel sito che la funzione "valuta la tua pronuncia catanese" o "è validata" finché i cancelli non sono superati. Niente confronti con Duolingo o altri.

## 8. MVP realistico con cancelli di accettazione

Obiettivo MVP: **valutazione automatica a frasi chiuse** su un insieme piccolo di enunciati già approvati nelle lezioni (target dichiarato: catanese di Catania città, registro colloquiale), con feedback a tre livelli (*ok / quasi / riprova*) per parola e, se affidabile, per fonema-chiave (p.es. ḍḍ, geminate, vocali finali).

### Fasi

| Fase | Contenuto | Uscita |
|---|---|---|
| 0. Accordo linguistico | Comitato (almeno 2 parlanti catanesi + 1 linguista) fissa varietà, IPA per ~30 enunciati e per i fonemi-chiave | Lessico fonemico firmato |
| 1. Dataset di calibrazione | Registrare **≥ 20 parlanti catanesi** (varia età/sesso) e **≥ 20 apprendenti** non catanesi sugli stessi enunciati, con consenso; 3 valutatori nativi indipendenti etichettano ogni parola (ok / quasi / no) | Corpus interno + accordo tra valutatori |
| 2. Prototipo offline | Implementare opzione C su file audio, **senza app**, senza rete verso terzi | Report con le metriche sotto |
| 3. Pilota chiuso | Funzione dietro flag per un gruppo ristretto, audio non conservato | Feedback + ricalibrazione |
| 4. Decisione | Rilascio, rinvio o tenuta come "pratica con ascolto" | Verbale |

### Cancelli (tutti obbligatori per procedere)

| # | Cancello | Soglia proposta (da confermare con un statistico) |
|---|---|---|
| G1 | Accordo tra valutatori umani | Kappa/ICC ≥ 0,6 sui giudizi per parola; altrimenti il target è mal definito |
| G2 | Parlanti catanesi non penalizzati | ≥ 90 % delle parole dei nativi classificate *ok* (falsi negativi ≤ 10 %), per genere/età |
| G3 | Errori reali individuati | Sensibilità ≥ 70 % sulle parole marcate *no* dai valutatori, con precisione ≥ 70 % |
| G4 | Correlazione con i giudizi umani | Correlazione di Spearman ≥ 0,6 tra punteggio automatico e media dei valutatori sul set di prova non usato per tarare |
| G5 | Robustezza | Risultati stabili su ≥ 3 modelli di telefono, rumore ambientale tipico, e con/ senza cuffie; variazione di punteggio ≤ 10 punti |
| G6 | Non italianizzazione | Un italiano standard letto sulle frasi catanesi **non** deve ottenere punteggi alti: verifica con un gruppo di controllo |
| G7 | Privacy/licenza | Consenso raccolto, DPIA completata, licenza del modello compatibile con l'uso previsto, audio non trasmesso a terzi |
| G8 | Comunicazione | Interfaccia con dicitura "stima sperimentale" e senza claim non verificati |

Le soglie sono **ipotesi di lavoro**, non standard di settore: ho verificato che i metodi GOP si valutano con correlazione e F1 sul livello fonemico (sez. 4), non una soglia accettata universalmente.

Fallimento di G1 → rivedere la definizione di "corretto"; di G2/G6 → rifare la scelta del modello o limitare il feedback; di G3/G4 → non rilasciare come punteggio. Ascolto e riascolto non sostituiscono la valutazione automatica.

## 9. Scheda del pilota offline: primo lotto da revisionare

Queste 12 battute riprendono tre lezioni esistenti, dal richiamo breve allo scambio di più parole. Sono **confermate per il pilota nei contesti indicati**, ma non sono ancora riferimenti fonetici. Il registro proposto è colloquiale, Catania città; la grafia delle lezioni serve a ritrovare il testo, non determina quali pronunce accettare.

| ID pilota | Battuta | Esercizio di origine | Cosa chiedere ai revisori |
|---|---|---|---|
| CAT-01 | Talè! | [Saluti](content/editorial/01-saluti-in-giro.json), `saluti-03` | Richiamo per indicare qualcosa: quali realizzazioni restano naturali? |
| CAT-02 | Amunìnni! | [Saluti](content/editorial/01-saluti-in-giro.json), `saluti-03` | Quali varianti sono spontanee nell'invito rivolto al gruppo? |
| CAT-03 | A prestu! | [Saluti](content/editorial/01-saluti-in-giro.json), `saluti-03` | Verificare le varianti nel congedo informale. |
| CAT-04 | Amunìnni peri peri! | [Saluti](content/editorial/01-saluti-in-giro.json), `saluti-08` | Confrontare con CAT-02: quali differenze sono naturali nel parlato legato? |
| CAT-05 | Sugnu Luca | [Presentazioni](content/editorial/02-presentazioni.json), `nomi-01` | Usare il nome fittizio come contesto, senza far dipendere la valutazione dalla sua pronuncia. |
| CAT-06 | Sugnu di Catania | [Presentazioni](content/editorial/02-presentazioni.json), `nomi-03` | Confrontare `Sugnu` con CAT-05 e annotare le varianti della frase completa. |
| CAT-07 | Comu ti chiami? | [Presentazioni](content/editorial/02-presentazioni.json), `nomi-04` | Distinguere le intonazioni accettabili dagli errori che ostacolano la comprensione. |
| CAT-08 | Talè u carusu | [Presentazioni](content/editorial/02-presentazioni.json), `nomi-06` | Confrontare il richiamo con CAT-01 e verificare il confine fra `Talè` e `u`. |
| CAT-09 | Staju beni | [Reazioni](content/editorial/03-reazioni.json), `stare-04` | Confermare le realizzazioni di `Staju` prima di definire un riferimento. |
| CAT-10 | Chi camurrìa! | [Reazioni](content/editorial/03-reazioni.json), `stare-05` | Annotare le varianti che restano intelligibili anche con intensità diverse. |
| CAT-11 | Avaia! | [Reazioni](content/editorial/03-reazioni.json), `stare-02` | Dare ai revisori il contesto di incredulità senza imporre un'unica intonazione. |
| CAT-12 | Accussì accussì. E tu? | [Reazioni](content/editorial/03-reazioni.json), `stare-06` | Verificare le varianti nel passaggio dalla risposta alla domanda, con o senza pausa. |

**Revisione del 2 dicembre 2026:** il committente ha confermato tutte le battute da CAT-01 a CAT-12 nei contesti indicati e ha scelto i 12 MP3 originali, uno per battuta, come riferimenti. Ha autorizzato il riascolto per utenti autenticati e l'attivazione sperimentale di XP e cuori in beta, con avviso e invio delle sole misure acustiche al server Siculingo, senza conservarle. I file non vanno inclusi nel repository o nel pacchetto applicativo. Sono esempi di riferimento, non campioni di verifica: confrontare un originale con se stesso non dimostra l'affidabilità su nuove voci. Il confronto sperimentale riconosce le frasi del repertorio, non valuta i singoli fonemi.

Per ogni ID, la prima revisione può essere svolta dal committente: annotare naturalezza e possibili varianti, senza richiedere trascrizioni IPA. Le decisioni possibili sono **approvare**, **rivedere** o **escludere dal pilota**. Questa revisione preliminare non sostituisce la validazione su più voci e giudizi indipendenti prevista sopra. Niente registrazioni di calibrazione prima di aver confermato il lotto e definito consenso, accesso e conservazione.

Il primo confronto offline userà giudizi indipendenti, senza mostrare ai revisori i risultati del modello. Le registrazioni di uno stesso parlante non vanno divise fra taratura e prova. Audio assente, rumoroso o non valutabile va registrato come **astensione**, non come errore di pronuncia.

Per l'app, dopo la validazione: **«Al momento non posso parlare»** sostituisce la prova orale con una prova scritta sullo stesso obiettivo. Per esempio, per CAT-04 si compone «Andiamo in giro!» a partire dalle tessere, senza mostrare prima la risposta. Il passaggio non costa cuori; lo stesso ripiego è disponibile se il microfono è negato o assente, o se l'audio non è valutabile.

## 10. Lacune e passi successivi

- Non ho verificato l'elenco completo delle lingue di Common Voice (pagina dinamica): controllare a mano `https://commonvoice.mozilla.org/en/languages` per `scn` e per eventuali variette.
- Verificare con gli autori di TrinacrIA la disponibilità effettiva del corpus, le varietà rappresentate e la licenza.
- Non ho verificato la licenza di Whisper, di speechocean762 né alternative permissive a MMS (modelli fonemici multilingue come wav2vec2-phoneme: **[NV]**).
- Chiedere al CSFLS le condizioni per l'uso dell'Archivio delle parlate siciliane, specificando che servirebbe un dataset annotato per ricerca, non solo consultazione.
- Costo/hosting dell'inferenza (dispositivo o server) non stimato; il piano a €0/mese attuale (README) non lo prevede.
- Parere legale su audio e biometria.
- Dopo questa ricerca, aggiornare `PIANO_SVILUPPO.md`, che oggi esclude la valutazione della pronuncia dal primo rilascio, solo con decisione esplicita del committente.
