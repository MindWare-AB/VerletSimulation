# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, och constraints mellan dem. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

## Projekt

- **VerletCore** är ett klassbibliotek med allt som programmen delar: Verlets, constraints, scener, fysiken, kropparna och deras rörelser.
- **VerletEditor** bygger scener av Verlets och constraints och sparar dem som .verlet-filer.
- **VerletSimulation** simulerar kroppar som går i en skål, 100 bollar eller en scen från en .verlet-fil.
- **VerletTest** öppnar en scen, ändrar den med egna skript i C#, simulerar den och sparar den igen.

## Kom igång

Öppna `Verlet.slnx` i Visual Studio och starta VerletSimulation, VerletEditor eller VerletTest. Från kommandoraden:

```
dotnet run --project VerletSimulation
dotnet run --project VerletSimulation -- scen.verlet
dotnet run --project VerletEditor
dotnet run --project VerletTest
```

## Nytt i version 4.20

Det nya programmet VerletTest kör egna skript i C# på en scen från editorn, simulerar den och sparar den igen. Exempelskriptet fyller en skål med bollar som hoppar när man klickar på dem.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
