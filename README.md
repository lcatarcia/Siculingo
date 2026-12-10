# Siculingo

PWA mobile-first italiano -> catanese. Direzione grafica scelta: **A, Il sentiero**.

Stato: **Tappa 9 completata in locale — pacchetto di rilascio a €0/mese pronto e verificato** (tappe 2–9 chiuse in locale; **50/50 test SQL Server superati**). Account reali su ASP.NET Core Identity, EF Core 10 e SQL Server; registrazione con accettazione informativa privacy e termini beta (`GET /api/v1/system/legal`), accesso, recupero senza email, impostazioni profilo/password/privacy e cancellazione autonoma immediata con anonimizzazione segnalazioni/audit (`POST /api/v1/auth/delete`); percorso sequenziale **A — Il sentiero** con le cinque lezioni pilota approvate dal committente (40 esercizi pubblicati), runner interattivo end-to-end sui quattro formati e sessioni di ripasso libero con segnalazione esercizi; cuori (`5/5`, `-1` su errore nel percorso, `+1` ogni 4 ore, `+1` a ripasso completato, feature flag `Hearts:ConsumptionEnabled`), 3 missioni giornaliere e 2 settimanali, leghe settimanali `Bronzo / Argento / Oro`, amicizie con auto-accettazione reciproca e blocchi; ledger XP transazionale e idempotente con anti-farming, livelli 1–8, serie giornaliera `Europe/Rome`, sei trofei base; console protetta `Redazione / Admin` con ruoli `Editor` e `Admin`, archivio lessicale catanese, moderazione utenti/segnalazioni, registro audit e metriche di prodotto pseudonimizzate (`D1`/`D7`, durata lezioni, hotspot errori); PWA installabile (`manifest.webmanifest` + `sw.js` solo asset statici, banner stato offline, responsive verificato fino a `360 px`); hosting di produzione same-origin, template Bicep Azure a €0/mese senza container (App Service Linux `F1` + Azure SQL Free Offer con `AutoPause`), packaging `publish-release.ps1`, drill di backup/restore `verify-backup-restore.ps1`, workflow GitHub Actions OIDC `deploy-azure.yml` e runbook operativo `OPERATIONS_RUNBOOK.md`. Il prototipo visivo comparativo della Tappa 1 è archiviato sul branch dedicato `prototype/visual-guide`.

## Prerequisiti

- Windows con .NET SDK 10.0.204 o feature band 10 compatibile con `global.json`.
- SQL Server LocalDB 2019 o successivo e comando `SqlLocalDB` disponibile.
- Node.js 22.12+ e npm.

## Primo avvio

Dalla radice:

```powershell
.\tools\setup-local.ps1 -RunTests
dotnet run --project .\src\Siculingo.Api --launch-profile local
```

Il setup crea/avvia solo l'istanza dedicata `SiculingoDev`, applica le migrazioni al database `Siculingo_Development`, conserva la connessione negli user-secrets locali e pubblica in modo idempotente le cinque lezioni pilota approvate (`content\pilot-greetings.v1.json`). Non modifica `MSSQLLocalDB` o database preesistenti di altre applicazioni. Non inserire credenziali o connection string nei file versionati.

In un secondo terminale:

```powershell
Set-Location .\frontend\siculingo-web
npm ci
npm run dev
```

- Applicazione e account: `http://127.0.0.1:5173`.
- Il pulsante **Tema scuro** nella barra superiore funziona anche senza accesso. La scelta vale per questo browser; il tema chiaro è quello predefinito.
- Il banner **Installa Siculingo**, sotto la barra superiore, apre la richiesta di installazione del browser oppure mostra i passaggi per iPhone/iPad, Android e computer. Non compare nell’app avviata come installata o durante una lezione. L’installazione richiede HTTPS o localhost; per svolgere le lezioni serve comunque una connessione.
- Stato servizi, solo in sviluppo: `http://127.0.0.1:5173/foundation`.
- Prototipo visivo storico (Tappa 1, varianti A/B/C): archiviato fuori da `main` sul branch dedicato [`prototype/visual-guide`](https://github.com/lcatarcia/Siculingo/tree/prototype/visual-guide).
- API: `http://127.0.0.1:5080/api/v1/system/status`.
- OpenAPI di sviluppo: `http://127.0.0.1:5080/openapi/v1.json`.
- Liveness: `/health/live`; readiness SQL e migrazioni: `/health/ready`.

Preview e diagnostica sono caricate solo in sviluppo e non vengono incluse nella build applicativa di produzione. L'app non simula connessioni riuscite: mostra gli errori se API o database non sono disponibili. Non vengono creati account dimostrativi o pubblicate bozze automaticamente.

## Account e sessioni

- Username di 3-24 caratteri ASCII: lettere, numeri e underscore; univoci anche cambiando maiuscole e minuscole. Password di 12-128 caratteri, senza obblighi artificiali di composizione; hashing standard ASP.NET Core Identity.
- Cookie HttpOnly, SameSite=Lax, scadenza assoluta a 30 giorni dal login e nessun rinnovo automatico. Secure e prefisso `__Host-` fuori da Development/Testing; solo lo sviluppo locale usa HTTP.
- Tutti i POST di `/api/v1/auth` richiedono cookie antiforgery e header `X-CSRF-TOKEN`, ottenuti tramite GET `/api/v1/auth/csrf`. Richiedere un nuovo token dopo login, registrazione, logout o recupero. Nessun token o password in localStorage.
- Logout corrente: elimina il cookie di questo browser. Logout globale e recupero: cambiano il security stamp; i cookie precedenti vengono rifiutati alla richiesta successiva, su ogni dispositivo, senza attendere intervalli di rinnovo.
- Il codice di recupero ha 256 bit casuali, viene mostrato solo alla registrazione o dopo un recupero riuscito e viene conservato nel database soltanto come hash SHA-256. Consumo, nuova password e rotazione del codice sono atomici e protetti dalla concorrenza. Il recupero revoca tutti gli accessi e rimuove il blocco da tentativi errati.
- Dopo il recupero occorre salvare il nuovo codice e accedere con la nuova password. Senza password e codice non e possibile il recupero autonomo; non e previsto invio di email.
- Limite locale per IP: 20 richieste a credenziali al minuto, risposta 429 e Retry-After; dopo 5 password errate l'account e bloccato per 15 minuti. I limiti in memoria valgono per la singola istanza, non sono ancora un sistema anti-abuso distribuito.
- Dal menu account, **Impostazioni account** permette di salvare un nome visualizzato fino a 40 caratteri, anche con accenti. Non cambia lo username di login; lasciandolo vuoto si usa di nuovo lo username. La modifica viene letta dagli altri dispositivi senza rinnovare i cookie.
- Il cambio password richiede quella attuale e una nuova password diversa di 12-128 caratteri. Chiude tutti gli accessi, compreso quello corrente; si accede nuovamente senza rinnovi impliciti. Nome visualizzato, username e codice di recupero non cambiano. Anche le password attuali errate concorrono al blocco temporaneo.
- **Promemoria di studio** in Impostazioni account: attivi di default nella fascia serale, ma le push richiedono il permesso del browser e arrivano a un solo dispositivo alla volta. Si possono spegnere o personalizzare per tipo (serie a rischio, studio e ripasso) e per fascia (13:00–14:00, 19:00–20:00 o entrambe, ora italiana). Al massimo un avviso silenzioso per fascia e due al giorno, senza ripetere lo stesso messaggio o inviare dopo che l’utente ha già studiato. Missioni e trofei restano nell’app. Una volta [configurato l’invio](OPERATIONS_RUNBOOK.md#promemoria-web-push-facoltativi), le fasce possono essere saltate per preservare la quota gratuita del database.

`GET /api/v1/learning/path` richiede accesso. Per ogni corso restituisce sezioni e unità con contatori e stato, e include i nodi delle unità completate e della prima unità incompleta. Sul sentiero, le unità completate partono chiuse: **Mostra tappe** le apre per consentire il ripasso e **Nascondi tappe** le richiude. L'unità corrente resta aperta. Le unità bloccate non inviano ID o titoli delle singole lezioni. Gli esercizi non viaggiano nella risposta del sentiero: il server legge lo snapshot della sola lezione avviata, anche quando si rifà una tappa già completata. Gli endpoint `/api/v1/learning/*` mantengono ripresa, ripasso, correzione server-side per i quattro formati (`choice`, `matching`, `guidedTranslation`, `fillBlank`), completamento atomico e sblocco sequenziale.

- **Effetti sonori:** attivi per impostazione predefinita, si possono disattivare dalla barra superiore anche durante una lezione. La scelta vale per questo browser e non cambia la pronuncia. Il kit originale è sintetizzato nel browser: suona alla conferma di una risposta corretta o errata, al completamento della lezione o del ripasso e quando si ottiene un nuovo trofeo. Perdendo l'ultimo cuore si sente un avviso distinto al posto del suono di errore.
- **Esercizi con audio** (prime tre tappe: `content\editorial\01-saluti-in-giro.json`, `02-presentazioni.json`, `03-reazioni.json`) sostituiscono i vecchi esercizi con due formati basati sulle 12 clip `CAT-01`–`CAT-12`: **Dettato** (riscrivi ogni parola detta nell'audio; maiuscole, punteggiatura, spazi e accenti non contano) e **Dove e quando** (scegli la situazione in cui usare l'affermazione dell'audio). Ogni esercizio ha il pulsante **Ora non posso ascoltare**, che lo trasforma in versione testuale (tessere da ordinare per il dettato, frase mostrata per il contesto) con gli stessi voti e cuori. Dopo il deploy occorre ripubblicare le tre lezioni tramite Redazione; i tentativi già avviati mantengono il loro snapshot. I formati precedenti (incluso **Pronuncia**, con microfono) restano leggibili per tentativi in corso e lezioni non modificate, ma non sono più pubblicati nelle bozze.
- L'audio dell'esercizio è servito da `GET /api/v1/learning/attempts/{attemptId}/exercises/{exerciseId}/audio` (solo utente autenticato proprietario del tentativo, disponibile prima di rispondere). Per abilitarlo, impostare `Pronunciation__ReferenceDirectory` a una directory privata, assoluta e fuori da `wwwroot`, contenente gli MP3 `CAT-01.mp3`–`CAT-12.mp3` nell'ordine della [scheda del pilota](RICERCA_PRONUNCIA_CATANESE.md#9-scheda-del-pilota-offline-primo-lotto-da-revisionare). Gli audio non sono inclusi nel pacchetto applicativo. Le opzioni di scenario in italiano degli esercizi **Dove e quando** vanno sottoposte a revisione linguistica.
- **Valutazione orale sperimentale:** `Pronunciation__ExperimentalScoringEnabled=true` abilita il confronto con le sole 12 frasi note. `Pronunciation__FeatureFile` deve puntare al JSON privato ottenuto estraendo le misure dei 12 riferimenti con `pronunciationFeatures.ts`, indicizzate da `CAT-01` a `CAT-12`, fuori da `wwwroot`. Il browser non invia l'audio: invia le misure al controllo e il server non le salva nel tentativo. Una corrispondenza chiara viene valutata con le regole ordinarie di XP e cuori. Un'altra frase del repertorio riconosciuta chiaramente vale come errore; se il confronto è incerto, la risposta non avanza né costa cuori. Non è una valutazione fonetica validata e non può dimostrare che una registrazione provenga da un microfono, anziché da una riproduzione.

## Gamification essenziale (XP, livelli, serie e trofei)

- **Ledger XP e anti-farming (`XpLedger`):** ogni accredito usa una chiave univoca `IdempotencyKey` dentro transazione serializzabile. Primo completamento lezione: **+2 XP** per risposta esatta + **+10 XP** lezione. Ripetizione/ripasso: **+5 XP** per ripasso completato fino a **3 ripassi premiati per giornata locale** (`Europe/Rome`), senza riaccredito per singolo esercizio. Bonus **+5 XP** per lezione perfetta (zero errori) e **+5 XP** per la prima lezione completata della giornata locale.
- **Livelli, serie e trofei:** soglie livelli 1–8 persistite in `LevelThresholds`; serie attuale e record calcolati sul fuso `Europe/Rome` (con gestione cambio giorno, ora legale e azzeramento dopo giorno saltato); sei trofei base in `Achievements` / `UserAchievements` come riconoscimenti puri (0 XP extra).
- **Endpoint gamification, cuori, missioni e social (Tappa 7):** `GET /api/v1/gamification/summary` (statistiche riconciliate con il ledger, barra livello, cuori con countdown rigenerazione, serie, ripassi premiati usati oggi e ultimi accrediti XP), `GET /api/v1/gamification/hearts`, `GET /api/v1/gamification/missions` (3 missioni giornaliere da **+10 XP** e 2 settimanali da **+25 XP**, idempotenti e non ricorsive), `GET /api/v1/gamification/achievements`, `POST /api/v1/learning/practice/start` (ripasso libero sempre disponibile anche a zero cuori, senza consumo su errore e con **+1 cuore** recuperato al completamento) e `/api/v1/social/*` (visibilita profilo `Public / FriendsOnly / Private`, ricerca utenti, richieste di amicizia con auto-accettazione reciproca, blocchi e classifiche settimanali `Bronzo / Argento / Oro` + filtro amici su fuso `Europe/Rome`).

## Unita pilota pubblicata e flusso bozze

`content\pilot-greetings.v1.json` contiene le cinque lezioni pilota da otto esercizi ciascuna (saluti, nomi, come stai, cortesia e dialogo riepilogativo) approvate dal committente il 18 novembre 2026 (`reviewStatus: "approved-by-owner"`). Ogni lezione include scelta multipla, abbinamento con coppie, traduzione con tessere e completamento frase.

Dopo il setup, dalla radice sono disponibili due comandi espliciti solo in Development:

```powershell
$pilot = (Resolve-Path .\content\pilot-greetings.v1.json).Path
dotnet run --project .\src\Siculingo.Api --launch-profile local -- --import-pilot $pilot
dotnet run --project .\src\Siculingo.Api --launch-profile local -- --publish-pilot $pilot
py -3 .\tools\export_pilot_review.py --output "$env:TEMP\siculingo-pilot-review.html"
```

`--import-pilot` carica corso/sezione/unita/lezioni come bozze non pubblicate (`EditorialDraftJson`); `--publish-pilot` verifica che il file abbia `reviewStatus: "approved-by-owner"` e popola `PublishedSnapshotJson` (marcando `EditorialState = Approved`) rendendo le lezioni visibili e avviabili sul percorso senza mai alterare tentativi gia in corso. Entrambi terminano senza avviare il server HTTP e non applicano migrazioni. Nuovi contenuti catanesi restano sempre in bozza fino a revisione linguistica approvata.

## Redazione, ruoli e amministrazione (Tappa 6)

Per promuovere il primo amministratore o redattore in sviluppo locale:

```powershell
dotnet run --project .\src\Siculingo.Api --launch-profile local -- --grant-role "<username>:Admin"
dotnet run --project .\src\Siculingo.Api --launch-profile local -- --grant-role "<username>:Editor"
```

Dopo l'assegnazione del ruolo occorre effettuare nuovamente il login nel browser per aggiornare i claim del cookie: comparira la scheda **Redazione** (`Editor`) o **Admin** (`Admin`).

- **`Editor`:** consulta indicatori e catalogo editoriale, crea/salva bozze strutturate di lezioni (senza toccare la versione online ne i tentativi attivi), invia lezioni a revisione linguistica e gestisce voci dell'archivio lessicale catanese (`LinguisticLexemes`: lemma, significato, contesto, registro, varianti ortografiche e fonte); vede e chiude le segnalazioni degli studenti, con il testo dell'esercizio segnalato e una nota visibile a chi ha segnalato.
- **`Admin` (Revisore):** approva o rimanda in bozza lezioni e voci lessicali, pubblica sul sentiero solo lezioni con stato `Approved`, riceve le segnalazioni inviate dagli studenti dagli esercizi (`POST /api/v1/reports/exercises`; chi ha segnalato vede l'esito in `GET /api/v1/reports/mine` e lo conferma con `POST /api/v1/reports/mine/acknowledge`), assegna/revoca ruoli, sospende/riattiva account con revoca immediata delle sessioni attive e consulta il registro `AdminAuditEntries`.

Il comando Python genera un documento HTML locale leggibile/stampabile con consegne, soluzioni e note di revisione, non servito dal frontend ne dalle API studenti.

### Prime lezioni riviste e proverbi

Le bozze in `content\editorial` aumentano la difficoltà delle prime tre lezioni: prima si ricava il significato dal contesto, poi si riusano le stesse parole in scene nuove. La lezione sui proverbi va dopo **La prima chiacchierata** e allena significato letterale, uso nel contesto e ricostruzione delle frasi. Interfaccia e formati restano invariati.

In **Redazione**, apri le prime tre lezioni di **Saluti e presentazioni** e incolla nel campo JSON il file corrispondente (`01-saluti-in-giro.json`, `02-presentazioni.json`, `03-reazioni.json`). Per `06-proverbi.json`, crea prima una nuova lezione nella stessa unità e poi incolla il JSON nella sua bozza. Salva e sottoponi le quattro bozze alla revisione: saranno visibili agli studenti solo dopo approvazione e pubblicazione da parte di un `Admin`. Il seed del pilota non sostituisce le bozze o revisioni salvate in Redazione e non rimuove le lezioni aggiunte.

Riferimenti per la revisione: [LiveUnict](https://catania.liveuniversity.it/2018/12/02/camurria-amuninni-parole-modi-dire-siciliani/) per *amunìnni*, *peri peri*, *camurrìa* e *avaia*; [Operation Sicily](https://www.operationsicily.com/sicilian-language) per *talè* e *carusu*; [Sicily Insider](https://sicily-insider.com/sicilian-phrases/) per *Cu nesci, arrinesci*; [Be Sicily Mag](https://www.besicilymag.it/2026/07/varie/proverbio-siciliano-della-settimana-cu-avi-lingua-passa-u-mari/) per *Cu avi lingua passa u mari*; [Il Fatto di Catania](https://ilfattodicatania.it/2024/05/acqua-ravanti-e-ventu-darreri-il-motto-del-catanese-che-ha-scoperto-il-segreto-per-vivere-meglio.html) per il detto catanese.

### Catania in gioco: due unità di ripasso

**Catania a indizi** riusa saluti, cortesia e presentazioni in due mini-storie tra Villa Bellini e Castello Ursino. **La sfida del quartiere** rimette in gioco le stesse formule insieme a reazioni e proverbi: prima si capisce l'intenzione dal contesto, poi si ricostruiscono scambi sempre più lunghi, fino alla sfida del microfono. I 32 esercizi usano i quattro formati esistenti, senza cambiare la meccanica del sentiero.

Dopo il setup, importa entrambe le unità in locale, in coda a **Le prime chiacchiere**:

```powershell
$drafts = (Resolve-Path .\content\editorial\catania-in-gioco.v1.json).Path
dotnet run --project .\src\Siculingo.Api --launch-profile local -- --import-path-drafts $drafts
```

Il comando accetta solo bozze in Development e non sovrascrive le unità già importate. In **Redazione**, sottoponi le lezioni a revisione; pubblicale in ordine dopo le prime lezioni riviste e **Proverbi e detti siciliani**, così il lessico ricompare come ripasso. Vedi le [fonti e le note di revisione](RICERCA_PERCORSI_RIPASSO.md): le scene sono originali e le grafie catanesi restano da confermare.

### Voci di Catania: cinque nuove unità

Dieci lezioni (80 esercizi) continuano dopo **Catania in gioco**: fare la spesa → orientarsi nella folla → scegliere il detto giusto → riconoscere canti e racconti dal loro contesto → improvvisare con i pupi. Si passa da oggetti e azioni singole a scelte di tono, istruzioni in sequenza e un finale che mescola tutto. I livelli indicano l'avanzamento nel sentiero, non una certificazione linguistica; non cambiano XP e ricompense.

Dopo aver importato le unità precedenti, importa queste bozze con `--import-path-drafts` e il percorso di `content\editorial\voci-di-catania.v1.json`. In Redazione, revisiona e pubblica nell'ordine indicato. Le scene e le tessere sono originali; per i canti si usano titoli e contesti, non versi o registrazioni. La [nota di ricerca](RICERCA_PERCORSI_RIPASSO.md) distingue fonti storiche e usi catanesi ancora da confermare.

### Detti di Catania: modi di dire, proverbi e storia

Altre cinque unità (10 lezioni, 80 esercizi) seguono **Voci di Catania**: modi di dire quotidiani (*mbare*, *annàcati*, *amunìnni*), umori e disavventure (*Quannu si cunta è nenti*, *Abbissati semu*), proverbi tra casa e mercato, tempo ed Etna (*a Muntagna*, *idda*), infine il grido di Sant'Agata, u Liotru, Porta Garibaldi e la leggenda di Gammazita. La lezione **Proverbi e detti siciliani** (`06-proverbi.json`) passa da 8 a 12 esercizi.

Dopo le unità precedenti, importa `content\editorial\detti-di-catania.v1.json` con `--import-path-drafts`. Fonti, account social consultati, esclusioni e punti da far verificare a un parlante catanese sono nella [nota dedicata](RICERCA_PROVERBI_DETTI_CATANESI.md).

## Contratti e verifiche

Con API locale avviata, dalla cartella frontend:

```powershell
npm run api:types
npm run build
npm run lint
npm test
```

I tipi in `src\shared\api\schema.d.ts` sono generati: non modificarli a mano. TypeScript 5.9.3 e allineato al peer range supportato da `openapi-typescript` 7.13.0.

Dalla radice, `dotnet test Siculingo.sln` esegue test su database temporanei con nomi `Siculingo_Test_<GUID>`, eliminati a fine test. La connessione di base arriva da `SICULINGO_TEST_DATABASE` o dagli user-secrets API; i test accettano solo LocalDB, mai un server di produzione.

Le migrazioni si applicano dal setup locale o da una procedura di deploy controllata, **non** all'avvio dell'API. Readiness restituisce 503 se non puo collegarsi o trova migrazioni non applicate; liveness resta indipendente da SQL.

## Distribuzione, backup/ripristino e CI/CD (Tappa 9)

La distribuzione predisposta adotta un'architettura **same-origin a €0/mese senza container**: **Azure App Service Linux (`F1` Free)** + **Azure SQL Database Free Offer** (`useFreeLimit: true`, `AutoPause` automatico senza addebiti imprevisti) + **Managed Identity Microsoft Entra**. Tutti i dettagli operativi, quote, upgrade opzionale (`B1` / `Basic`), primo Admin (`--promote-role`), PITR e rollback sono in **`OPERATIONS_RUNBOOK.md`**.

Comandi locali verificati dalla radice:

```powershell
# Genera il pacchetto singolo API + PWA statica per App Service (artifacts\publish\siculingo-release.zip)
.\tools\publish-release.ps1

# Esegue la prova completa di backup SQL Server, restore su DB pulito e DBCC CHECKDB
.\tools\verify-backup-restore.ps1

# Valida il template infrastrutturale Azure Bicep
az bicep build --file .\infra\main.bicep
az bicep build-params --file .\infra\main.bicepparam
```

- **Repository di riferimento:** [`https://github.com/lcatarcia/Siculingo`](https://github.com/lcatarcia/Siculingo).
- `.github\workflows\ci.yml`: build/lint frontend, test SQL su runner Windows e controllo di allineamento OpenAPI.
- `.github\workflows\deploy-azure.yml`: workflow manuale (`workflow_dispatch`, vincolato a `lcatarcia/Siculingo`, ambiente `beta`) con autenticazione passwordless Azure OIDC (`azure/login@v3`), test SQL, migrazione controllata (`--migrate-only`), deploy ZIP su App Service e verifica HTTPS `/health/live` + `/health/ready`.
- Nessun commit, repository remoto o risorsa Azure viene creato senza autorizzazione esplicita del committente. Dettagli e decisioni in `PIANO_SVILUPPO.md` e `OPERATIONS_RUNBOOK.md`.
