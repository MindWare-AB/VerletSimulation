# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, och constraints mellan dem. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

## Projekt

- **VerletCore** är ett klassbibliotek med allt som programmen delar: Verlets, constraints, scener, fysiken, kropparna och deras rörelser.
- **VerletEditor** bygger scener av Verlets och constraints och sparar dem som .verlet-filer.
- **VerletSimulation** öppnar en scen, ändrar den med egna skript i C#, simulerar den och sparar den igen.

## Kom igång

Öppna `Verlet.slnx` i Visual Studio och starta VerletEditor eller VerletSimulation. Från kommandoraden:

```
dotnet run --project VerletEditor
dotnet run --project VerletSimulation
```

## Nytt i version 4.22

Skriptet Bodies kastar in en fotboll som studsar och rullar som en riktig boll, och gubbarna har hudtextur. Ett klick på en gubbe får honom att falla ihop. VerletSimulation har fått rullningslister, Center och rutnät som editorn, och minns vyn för varje scen.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
