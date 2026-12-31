# Nytårsbingo

Bingo og pointspil til kongens nytårstale 2026. .NET 10 + React, uden database.

- **Bingo:** 8 ord og et vildt bonusord i midten, der vinder med det samme, hvis han siger det. Ellers vinder den første med fuld plade, og er der ingen, flest ord. Står det lige, vinder den med det laveste tal, der er krydset af (1 er det mest sandsynlige ord).
- **Pointspil:** 12 ord med point efter, hvor usandsynlige de er, en joker, der tæller dobbelt, og et gæt på “Danmark/-s”.
- Plader hentes som PDF, to på hvert A4-ark. Admin trykker på ordene under talen, og bagefter afgør teksten fra [kongehuset.dk](https://www.kongehuset.dk/monarkiet-i-danmark/nytaarstaler/) det endelige resultat.

Udvikling: [CLAUDE.md](CLAUDE.md). Deploy: [docs/simply-deploy.md](docs/simply-deploy.md). Lavet for sjov, uden forbindelse til Kongehuset.
