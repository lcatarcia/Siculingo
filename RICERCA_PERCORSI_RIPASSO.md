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

## 5. Duolingo: livelli, unità, sezioni, CEFR, Score, motivazione e ripasso (aggiornamento 26/11/2026)

Legenda come sopra. **[V]** = pagina ufficiale Duolingo aperta e letta il 26/11/2026; **[S]** = solo snippet di ricerca; **[T]** = fonte non ufficiale/di terzi.

### 5.1 Affermazioni verificate

- **[V] Livello, unità, ripasso nel sentiero.** Blog ufficiale (6/5/2022; lancio 1/11/2022): il sentiero sostituisce l'albero; un «level» (cerchio) equivale a un livello-corona di una skill; le lezioni sono raggruppate in unità più piccole e ordinate mescolando concetti; il ripasso è integrato nel sentiero; le Stories sono nel sentiero; i Tips diventano una «guidebook» per unità; lo stato Legendary si applica a un'intera unità. L'ordine è dichiarato fondato sulla ripetizione dilazionata. https://blog.duolingo.com/new-duolingo-home-screen-design/
- **[V] Duolingo Score ≠ livello CEFR.** Blog ufficiale (23/10/2024): il Score è su scala 0-160, «misura granulare» di ciò che si è imparato; un livello CEFR copre un intervallo ampio, talvolta più sezioni. Si sblocca completando l'Unità 1 in un corso allineato al CEFR. Corrispondenza dichiarata: 0-9 very early A1; 10-19 early A1; 20-29 high A1; 30-59 A2; 60-79 early B1; 80-99 high B1; 100-114 early B2; 115-129 high B2; 130-160 C1-C2. I corsi più avanzati arrivano a 129 (fine B2). All'epoca visibile solo per spagnolo, francese, inglese. https://blog.duolingo.com/duolingo-score/
- **[S]** Blog ufficiale «Understanding CEFR levels»: Duolingo usa sia CEFR sia Score; il Score è allineato al CEFR ma più fine. https://blog.duolingo.com/goldilocks-and-the-cefr-levels-which-proficiency-level-is-just-right/ (solo snippet)
- **Motivazione (inquadramento)**: la pagina sul Score cita streak e confronto con amici/altre lingue come leva di coinvolgimento **[V]**; non ho letto dati ufficiali sull'efficacia di streak o classifiche **[NV]**.

### 5.2 Non verificato / da non attribuire a Duolingo

- Numero di sezioni e unità per corso, mappa «sezione → CEFR» (es. sez. 1-2 ≈ A1, 3-4 ≈ A2...) e «Livello 1-25 XP storico»: provengono solo da siti di terzi (https://duolingoguides.us/what-are-the-levels-in-duolingo-sections-units/ , https://duolingoguides.com/tools/section-cefr-checker/) **[T/S]**; i loro stessi testi parlano di stime. Non ho trovato una pagina di supporto ufficiale che le confermi: **[NV]**.
- Siculingo non ha mappato o validato queste lezioni rispetto al QCER: i numeri indicano l'ordine nel prodotto, non un livello certificato.

### 5.3 Proposta di struttura (nostra, non di Duolingo)

1. Sezione → unità → lezione, con unità brevi a tema situazionale; ogni unità con una «guida» breve (lessico + note d'uso).
2. Un indicatore di avanzamento granulare (punti o parole padroneggiate), distinto da qualunque etichetta CEFR; spiegare che misura i contenuti di Siculingo, non una competenza certificata.
3. Ripasso dentro il sentiero (mix di elementi vecchi e nuovi) più sessione di ripasso dedicata; ripasso per elemento lessicale come in §4.
4. Motivazione: obiettivi giornalieri e traguardi di unità prima delle classifiche; niente penalità che spingano a «tornare indietro» (la pagina 2022 insiste sul ripasso come avanzamento).

## 6. Fonti ampliate: proverbi, modi di dire, parole curiose, tradizione orale

| Fonte | Utilità | Stato / diritti |
|---|---|---|
| G. Pitrè, *Proverbi siciliani raccolti e confrontati con quelli degli altri dialetti d'Italia* (1880), Internet Archive: https://archive.org/details/proverbisicilia01pitrgoog , https://archive.org/details/proverbisicilia00pitrgoog | Repertorio storico di proverbi per temi, con confronti | **[S]** snippet di metadati; non letti. Opera dell'Ottocento (autore † 1916); la scheda IA non è un parere legale: verificare edizione e diritti locali. Grafia ottocentesca, non normativa. |
| Pitrè, *Biblioteca delle tradizioni popolari siciliane* (canti, studi, fiabe, *Indovinelli, dubbi, scioglilingua*, *Feste patronali in Sicilia*): https://archive.org/details/ldpd_13033030_025 ; fiabe: https://archive.org/details/fiabenovelleera02pitrgoog | Indovinelli, scioglilingua, feste: ottimi per giochi di ripasso | **[S]** (elenco volumi). Stessa cautela su diritti/edizione. |
| A. Traina, *Nuovo vocabolario siciliano-italiano* (1868), IA, scheda «Public Domain Mark 1.0»: https://archive.org/details/bub_gb_qIBWAAAAcAAJ (vol. 2: https://archive.org/details/bub_gb_g3hRYCA1qyYC) | Dizionario consultabile online per controllare lessemi e significati | **[S]**; storico, area prevalentemente palermitana **[NV]**: non basta per attestare l'uso catanese attuale. |
| Wikisource, autore Domenico Tempio (Catania 1750-1821): https://it.wikisource.org/wiki/Autore:Domenico_Tempio | Poeta catanese; elenca *Operi di Duminicu Tempiu catanisi* (1814-15) | **[S]**; molte opere sono satiriche e licenziose: selezione e classificazione per età necessarie. Testi antichi, ma controllare l'edizione usata. |
| Museo Etnografico Pitrè (Palermo): https://museopitre.comune.palermo.it/ | Cultura materiale, giochi fanciulleschi, pani e dolci festivi, pupi, carretto; fondo manoscritti Pitrè | **[S]**. Immagini degli oggetti: chiedere licenza al museo. |
| Museo Internazionale delle Marionette «A. Pasqualino» (Palermo): https://www.museodellemarionette.it/en/il-museo-2/the-collections ; scheda MiC: https://cultura.gov.it/luogo/museo-internazionale-delle-marionette-a-pasqualino | Opera dei pupi (palermitana, catanese, napoletana); UNESCO 2001 «Capolavoro del patrimonio orale e immateriale» | **[S]**. Ottimo tema di unità («pupi», «cuntastorie», paladini). |
| Association for Cultural Equity, *Sicily* (Lomax e Carpitella, 1954; note Plastino e Bonanzinga): https://www.culturalequity.org/album/sicily | Canti di lavoro, ninne nanne, cuntastorie (es. *I reali di Francia*) | **[S]**. **Diritti**: registrazioni e testi sotto diritti ACE/titolari; non copiare né ritrascrivere testi; solo link, titolo, descrizione, ascolto sul sito d'origine salvo licenza scritta. |
| Mostra *Sicilia 1954* a cura di S. Bonanzinga (Univ. Palermo): https://www.carnegiehall.org/Calendar/2026/05/15/Sicilia-1954-Alan-Lomax-and-Diego-Carpitellas-Musical-Journey-0600PM | Contatto accademico per revisione/uso | **[S]**. |
| Comune di Catania, Castello Ursino: https://comune.catania.it/vivere-il-comune/luoghi/museo-civico-castello-ursino-1.aspx | Ambientazione cittadina; la pagina riporta «chiuso per ristrutturazione» | **[S]**; non assumere visitabilità. |

Regola sui canti: usare solo titoli, temi (lavoro, devozione, amore, ninna nanna) e funzione sociale; i versi di canzoni o registrazioni contemporanee sono coperti da diritto d'autore e connessi. Per testi popolari antichi, citare la fonte e verificare l'edizione; frasi didattiche originali scritte da Siculingo sono preferibili. Localizzazione: ogni voce porta etichetta area (Catania/Etna/Palermo/altro) e registro; i repertori Pitrè/Traina sono in prevalenza non catanesi **[NV]**, quindi una forma non è «catanese» finché non la conferma un revisore locale.

### 6.1 Temi didattici proposti (da verificare)

1. **Meteo e stagioni nei proverbi** (Pitrè, *Proverbi*): ripasso di verbi di tempo e mesi.
2. **Cibo e feste** (Pitrè, *Feste patronali*; Museo Pitrè: pani e dolci festivi): lessico di mercato e tavola, con la Festa di Sant'Agata come contesto da documentare con fonte locale **[NV]**.
3. **Pupi e cuntastorie** (Museo Pasqualino; ACE): unità narrativa, verbi del racconto, vocabolario di battaglia/onore reso in chiave ludica.
4. **Indovinelli e scioglilingua** (Pitrè): gioco di pronuncia e ortografia, ideale per il ripasso misto.
5. **Mestieri e lavoro** (canti di lavoro dal catalogo ACE; Museo Pitrè: agricoltura, pesca, arti e mestieri).
6. **Giochi di infanzia** (Museo Pitrè).

### 6.2 Piste lessicali (tutte **[NV]** finché non controllate)

- Già attestate nelle fonti sopra come termini di contesto: *pupi*, *cuntastorie*, *carretto*, *pagghiaru* (da Museo Pitrè, scritto *'u pagghiaru*), *carusu* (già in repertorio).
- Da verificare in Traina/Pitrè e con revisore catanese: *taliari* (guardare), *cuntu* (racconto), *sciàrra* (lite), *mànciri/manciari* (mangiare), *càlia e simenza*, *cuddura*. Non inserirle senza scheda con fonte, area, registro e grafia.
- Esclusioni: voci volgari o insulti dalla poesia di Tempio, proverbi misogini o razzisti da Pitrè, soprannomi etnici.

## 7. Fonti effettivamente usate in Voci di Catania

| Unità e compito | Fonte consultata e limite |
|---|---|
| **1. Fai la spesa** — riconoscere oggetti, dimensioni e azioni | Traina, *Nuovo vocabolario siciliano-italiano*, [scansione 29](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/29) (*accattari*, *acchianari*) e [265](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/265) (*cucuzza*, *cucuzzedda*, *cucuzzuni*). Attestazioni storiche, non garanzia d'uso locale contemporaneo. |
| **2. Orientati nella folla** — chiedere, seguire azioni e correggere un equivoco | Traina [71](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/71) per *ammustrari*; [programma del Comune di Catania per Sant'Agata](https://www.comune.catania.it/novita/notizie/programma-della-festa-di-sant-agata-2026.aspx) per l'occasione, non per l'itinerario inventato. |
| **3. Scegli il detto giusto** — passare dall'immagine all'intenzione e distinguere il tono | Traina [29](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/29) per il primo membro del proverbio dei cento occhi; [265](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/265) per *Cucuzzi marini!* come dubbio o negazione poco cortese. Entrambi sono presentati come forme storiche da rivedere, accanto a detti già esercitati. |
| **4. Riconosci le voci** — inferire a cosa serve un canto e scegliere le azioni giuste | [Catalogo ACE, *Sicily*](https://www.culturalequity.org/album/sicily): ninne nanne, canti di lavoro e interpretazione di *I reali di Francia* di Roberto Genovese. Non si presume che ciascun brano sia catanese; niente versi, trascrizioni o audio riprodotti. Traina [71](https://it.wikisource.org/wiki/Pagina:Antonino_Traina_-_Nuovo_vocabolario_siciliano-italiano.pdf/71) per *ammuttari*. |
| **5. Improvvisa e racconta** — trasferire formule e verbi a un dialogo nuovo | [UNESCO, Opera dei Pupi](https://ich.unesco.org/en/RL/opera-dei-pupi-sicilian-puppet-theatre-00011): scuola catanese e tradizione d'improvvisazione. La scena e il dialogo di prova sono originali. |

Il pacchetto riprende dal sentiero Duolingo descritto nel 2022 le unità brevi, gli episodi e il ritorno di competenze già viste. Non aggiunge un punteggio di padronanza, un calendario adattivo o un livello QCER. La difficoltà cresce dal riconoscimento contestuale alla scelta tra formule simili, alla ricostruzione di sequenze, fino a una prova cumulativa.

Per le unità 6–10 (**Detti di Catania**) e l'ampliamento di `06-proverbi.json` vedi [RICERCA_PROVERBI_DETTI_CATANESI.md](RICERCA_PROVERBI_DETTI_CATANESI.md).

## 8. Lacune

- Nessuna pagina ufficiale Duolingo di supporto su sezioni, unità e mappa CEFR trovata; i numeri di sezione/unità sono solo di terzi.
- Le voci e il proverbio di Traina sopra sono stati letti nelle pagine digitalizzate; Pitrè e Tempio restano piste. La lettura non sostituisce la verifica di grafia, area e attualità d'uso.
- Per la revisione linguistica locale: Biblioteche Riunite Civica e Ursino Recupero, Fondazione Verga, Università di Catania, CSFLS «Il Centro risponde».
- Nessuna analisi dei diritti: la scheda di Internet Archive o ACE non sostituisce una licenza.

## 9. Lacune originali (§1-4)

- Nessuna consultazione effettiva del Vocabolario siciliano né del VAMS (pagine di catalogo soltanto).
- Nessun dato quantitativo verificato sull'efficacia dell'interleaving per il lessico di una lingua minoritaria.
- Roediger & Karpicke e Rohrer & Taylor verificati solo tramite abstract/snippet.
