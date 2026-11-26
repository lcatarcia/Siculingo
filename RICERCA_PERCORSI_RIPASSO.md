# Ricerca - Percorsi di ripasso e situazioni originali per Siculingo

Data: 24 novembre 2026. Scopo: fondare su fonti primarie i nuovi percorsi che riusano parole ed espressioni già viste in situazioni originali, divertenti e impegnative, con progressione stile Duolingo.

Legenda: **[V]** = URL aperto e contenuto letto/confermato il 24/11/2026; **[S]** = confermato solo da risultato di ricerca o metadati (pagina non letta per intero); **[NV]** = non verificato.

## 1. Contesto del repository (solo quanto serve)

- Convenzione documentale: file Markdown in maiuscolo nella radice (`PIANO_SVILUPPO.md`, `OPERATIONS_RUNBOOK.md`, `README.md`); non esiste una cartella `docs/`. Questa nota segue la stessa convenzione.
- I contenuti editoriali stanno in `content/editorial/`. Ogni lezione ha `title`, `objective`, `reviewNote` e `exercises` di tipo `choice`, `matching`, `guidedTranslation`, `fillBlank`. La `reviewNote` segnala ciò che il revisore deve verificare.

## 2. Fonti sul siciliano

| Fonte | Che cosa offre | Stato |
|---|---|---|
| Centro di studi filologici e linguistici siciliani (CSFLS) - https://www.csfls.it/res/ | Ente che promuove gli studi sul siciliano antico e moderno, con attenzione alla scuola | **[V]** |
| Catalogo CSFLS - https://www.csfls.it/res/edizioni/catalogo/ | Elenca il *Vocabolario siciliano*, il *Vocabolario storico-etimologico del siciliano* (A. Varvaro), il *Vocabolario-atlante multimediale della Sicilia (VAMS)*, la collana *Piccola biblioteca per la scuola* | **[V]** (solo elenco titoli, nessuna voce consultata) |
| Atlante Linguistico della Sicilia - https://als.csfls.it/ | Progetto CSFLS/Università di Palermo: repertorio linguistico dei siciliani, dal dialetto arcaico all'italianizzazione, con variazione diatopica e sociale | **[V]** |
| ALS on line - https://www.als-online.gwi.uni-muenchen.de/ | Carte linguistiche interattive (con VerbAlpina) | **[S]** |
| «Il Centro risponde» - https://www.csfls.it/res/il_centro_risponde/ | Risposte di studiosi a quesiti su parole e usi (es. *cannolu*, derivato di *canna*, a firma G. Ruffino) | **[V]** |

Implicazioni pratiche:
- Il siciliano è molto variabile per area: l'ALS stesso documenta variazione geografica e di registro. Ogni frase nuova va marcata come "resa di area X / registro Y" nella `reviewNote`, come già fatto per *carusu*.
- Per ogni lessema o espressione riusata, il revisore dovrebbe controllare almeno il *Vocabolario siciliano* o un'altra opera del catalogo CSFLS. **[NV]**: non ho trovato una versione online consultabile gratuitamente del Vocabolario siciliano; va consultato in cartaceo/biblioteca o chiesto al Centro tramite «Il Centro risponde».
- **[NV]** Non ho verificato grafia normativa (apostrofi, accenti, ḍḍ) né ortografia "ufficiale": confrontare con la grafia già usata nelle unità esistenti e con i volumi CSFLS prima di pubblicare.
- Scelta prudente: usare come "situazioni originali" scenette inventate da Siculingo (mercato, treno, bar, chiacchiera tra amici), ma con lessico e costrutti già presenti nel curriculum o attestati nelle fonti sopra; niente citazioni di testi protetti.

## 3. Fonti sul design dell'apprendimento

| Principio | Fonte primaria | Stato |
|---|---|---|
| Recupero attivo (testing effect): il ripasso con prove produce più ritenzione a distanza che il solo rilettura, pur con minor fiducia soggettiva | Roediger & Karpicke 2006, *Test-enhanced learning*, Psychological Science - riassunto su https://www.scienceopen.com/document?vid=23433b63-82ce-4d6d-8f27-2569b25b2348 | **[S]** (abstract); DOI `10.1111/j.1467-9280.2006.01693.x` non apribile (403 al controllo automatico) |
| Pratica distribuita: l'intervallo tra sessioni migliora la ritenzione | Cepeda et al. 2006, Psychological Bulletin 132(3):354 - https://doi.org/10.1037/0033-2909.132.3.354 | **[V]** (la pagina si apre, ma ho letto solo titolo/metadati; il contenuto resta **[S]**) |
| Pratica mista (interleaving) e distribuita superano quella a blocchi, anche con meno esercizi; rendimento in pratica peggiore ma test finale migliore | Rohrer & Taylor 2007, *The shuffling of mathematics problems improves learning*, Instructional Science - https://link.springer.com/article/10.1007/s11251-007-9015-8 | **[S]** (abstract da ricerca). Attenzione: studio su matematica, non su lingue. Trasferimento al lessico **[NV]** |
| Ripasso a ripetizione dilazionata nell'app di lingue: modello *half-life regression* (stima la "emivita" di una parola in memoria) | Settles & Meeder 2016, ACL - https://aclanthology.org/P16-1174/ ; spiegazione Duolingo: https://blog.duolingo.com/how-we-learn-how-you-learn/ | **[V]** (pagina ACL e blog aperti; blog letto in parte: skill organizzate per tema/grammatica e "strength meter" per indicare quando riesercitarsi) |
| Ricerca Duolingo in generale | https://research.duolingo.com/ | **[V]** (si apre; non ho letto pubblicazioni specifiche) |

**[V]** Nel [resoconto ufficiale del redesign del 2022](https://blog.duolingo.com/new-duolingo-home-screen-design/), Duolingo documenta unità più brevi, ripasso incorporato nel sentiero, alternanza di competenze e mini-storie allineate alla difficoltà. È un riferimento per l'ordine editoriale, non una verifica delle funzioni attuali o dell'efficacia di questi esercizi.

Applicazione in **Catania in gioco**: le quattro scene mescolano lessico già introdotto nel pilota e nelle bozze di Redazione. Gli indizi permettono prima di inferire il significato; poi si recuperano le formule con lacune e tessere; il finale combina più intenzioni nello stesso scambio. Il Comune di Catania documenta gli ambienti reali, [Villa Bellini](https://comune.catania.it/vivere-il-comune/luoghi/villa-bellini.aspx) e [Castello Ursino](https://comune.catania.it/vivere-il-comune/luoghi/museo-civico-castello-ursino-1.aspx) **[S]**; le vicende e i dialoghi sono inventati. I riferimenti lessicali di partenza sono quelli elencati nel README e nelle note delle lezioni, non nuove attestazioni catanesi.

## 4. Proposte attuabili per Siculingo

1. **Banco di ripasso per elemento**: tracciare per utente e per lessema/espressione (non solo per lezione) numero di esiti corretti, ultimo ripasso e difficoltà; schedulare con intervalli crescenti (es. 1, 3, 7, 14 giorni). Un modello semplice tipo Leitner basta; HLR è ottimizzazione successiva. (Fondato su Cepeda, Settles & Meeder.)
2. **Capitoli-situazione**: dopo aver consolidato il lessico noto, provare a introdurre 1-2 elementi nuovi per scena, con indizi sufficienti a interpretarli.
3. **Ripasso misto dedicato**: valutare sessioni che pescano da più unità, distinguendole dal ripasso già inserito nel sentiero. Verificarne l'effetto con gli studenti prima di cambiare progressione o ricompense.
5. **Contenuto**: riusare l'attuale schema JSON; aggiungere in `reviewNote` fonte consultata, area/registro e se la frase è inventata. Pubblicare solo dopo revisione di una persona competente (flusso bozze/ruoli già esistente).
6. **Umorismo e sfida**: situazioni assurde ma lessicalmente controllate; evitare stereotipi su città, mafia o accenti, e battute su soprannomi etnici (tema studiato dal CSFLS nel *DASES*, quindi delicato).

## 5. Lacune

- Nessuna consultazione effettiva del Vocabolario siciliano né del VAMS (pagine di catalogo soltanto).
- Nessun dato quantitativo verificato sull'efficacia dell'interleaving per il lessico di una lingua minoritaria.
- Roediger & Karpicke e Rohrer & Taylor verificati solo tramite abstract/snippet.
