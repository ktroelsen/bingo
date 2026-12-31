# Nytårsbingo – noter til Claude

- Samme stak og opbygning som Dart27 (`ktroelsen/Dart27` er skabelonen) – kig dér, når noget fælles mangler.
- Backend: `dotnet build -c Release -warnaserror` og `dotnet test`. Frontend: `npm --prefix web run lint`, `npm --prefix web test`, `npm --prefix web run build`. CI kører det hele.
- Kør lokalt: API på http://localhost:5328 (admin-kode `1234`), web på http://localhost:5228 (proxier `/api`).
- UI-tekster er på dansk; kode og kommentarer på engelsk. Ruter: `/` (stilling), `/plader`, `/plade/:id`, `/ord`, `/admin`.
- Ingen database: alt er `App_Data/game.json` (`JsonDoc<GameDoc>`). `Version` tælles op ved ændringer; ETag på `GET /api/state` er version + om talen er begyndt.
- `Seed/words.tsv` er ordene og deres odds. Retter admin i ordlisten, ligger hele listen i stedet i spillet (`GameDoc.Words`); brug altid `Words.Of(g)`. "Krig/-en" tæller som "krig" og "krigen", ellers kun den præcise form (`Word.Regex`). Point er oddsene afrundet, højst 25. Tallet i hjørnet (`Word.Chance`, 1 = mest sandsynligt, 413 = mindst) er ordets plads i filen, og det højeste sagte tal afgør uafgjort; filen skal være sorteret efter odds. `Rules` er det eneste sted, der kender lodtrækning, rækkefølge og point.
- `Sync` leder efter talen på kongehuset.dk hvert minut fra `Speech:StartsAt`, til den er der. `SpeechPage.Parse` tager kun talens afsnit og kræver "Gud bevare Danmark". Når teksten er der, gælder den i stedet for admins tryk. `Finder` er admins knap til at lade Claude lede på nettet (nøglen er `Claude:ApiKey`): Claude peger kun på siden og de første ord, og serveren klipper selv teksten ud af den side, Claude åbnede. En generalprøve (sidste års tale) ryddes, når talen begynder.
- Commit aldrig en hel tale; testene bruger en opdigtet side.
- Typerne i `web/src/api.ts` er en håndskrevet spejling af modellerne i `Game/`.
- Farver er tokens i `web/src/index.css`. Bump `CACHE` i `web/public/sw.js`, når shell-filerne ændres.
- Hosting: Simply (IIS, self-contained win-x86) på bingo.kaspert.dk med Web Deploy – se `docs/simply-deploy.md`. Sync sletter alt på sitet undtagen `App_Data`, `logs` og `.well-known`. Ret aldrig `SITE`, uden at brugeren bekræfter det, og brug aldrig FTP.
- Hemmeligheder kommer fra GitHub Secrets (environment `Production`). Aldrig koder, nøgler eller private navne i repoet.
