# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, constraints mellan dem och sidor, ytor med fyra Verlets som hörn, som kan ha en bild. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

## Projekt

- **VerletCore** är ett klassbibliotek med allt som programmen delar: Verlets, constraints, scener, fysiken, kropparna och deras rörelser.
- **VerletEditor** bygger scener av Verlets och constraints och sparar dem som .verlet-filer.
- **VerletSimulation** öppnar en scen, ändrar den med egna skript i C#, simulerar den och sparar den som en .scen-fil, som båda programmen kan öppna.

## Kom igång

Öppna `Verlet.slnx` i Visual Studio och starta VerletEditor eller VerletSimulation. Från kommandoraden:

```
dotnet run --project VerletEditor
dotnet run --project VerletSimulation
```

## Nytt i version 4.26

Håll ner Shift och flytta musen för att vrida skålen med allt inuti, så att bollarna rullar mot en ny lägsta punkt. Alt och Ctrl vrider vyn på samma sätt, utan musknapp. Bollar med inre Verlets stöter nu i skålen med sin egen yta.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
