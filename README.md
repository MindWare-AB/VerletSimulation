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

## Nytt i version 4.6

I VerletEditor: en flyttbar avskiljare mellan ritfönstret och egenskapsfönstret, som kommer ihåg sitt läge, den lodräta rullisten till vänster, en tooltip på zoomreglaget som alltid går att dra i, rubriker i egenskapsfönstret ("Verlet 12", "Fixed", "Angle") och bara de egenskaper som betyder något för det markerade. En fäst Verlet visar ingen massa, eftersom den är oändligt tung.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
