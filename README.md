# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, och constraints mellan dem. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

## Projekt

- **VerletCore** är ett klassbibliotek med Verlets, constraints och scener.
- **VerletSimulation** kör standardscenen eller en scen från en JSON-fil.
- **VerletEditor** bygger scener av Verlets och constraints och sparar dem som JSON-filer.
- **VerletMotionCore** är ett klassbibliotek med rörelserna, kroppen i skålen, MotionConstraint och TestCollisions, som VerletEditor och VerletMotion delar.
- **VerletMotion** är ett nytt Windows Forms-program där kroppar ur rörelsefiler läggs i en skål och går.

## Kom igång

Öppna `Verlet.slnx` i Visual Studio och starta VerletSimulation eller VerletEditor. Från kommandoraden:

```
dotnet run --project VerletSimulation
dotnet run --project VerletSimulation -- scen.json
dotnet run --project VerletEditor
```

## Nytt i version 4.5

I VerletEditor: dra och släpp i trädvyn för att lägga en Verlet i en annan, en svart hastighetspil på Verlets med inre Verlets, gubben vrids mot pilen när han går, och gränser för fart och förflyttning som stoppar den okontrollerade farten med walk.json. Energin visas i egenskapsfönstret.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
