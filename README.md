# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, och constraints mellan dem. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

## Projekt

- **VerletCore** är ett klassbibliotek med allt som programmen delar: Verlets, constraints, scener, fysiken, kropparna och deras rörelser.
- **VerletEditor** bygger scener av Verlets och constraints och sparar dem som JSON-filer.
- **VerletSimulation** simulerar kroppar som går i en skål, 100 bollar eller en scen från en JSON-fil.

## Kom igång

Öppna `Verlet.slnx` i Visual Studio och starta VerletSimulation eller VerletEditor. Från kommandoraden:

```
dotnet run --project VerletSimulation
dotnet run --project VerletSimulation -- scen.json
dotnet run --project VerletEditor
```

## Nytt i version 4.18

I editorn väljer man storleken på en ny Verlet genom att dra med musen. Select All behåller den Verlet som var markerad, och View > Undo ångrar bara det som syns: vyn, markeringen och kryssvalen.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
