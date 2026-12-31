# Verlet

En Verlet-simulering i 3D med en editor för scener, skriven i C# med .NET 10 och Windows Forms.

En scen består bara av Verlets, alltså klot med position, radie och massa, constraints mellan dem, och ytor (trianglar) och volymer (tetraedrar) med Verlets som hörn, som kan ha en bild. En skål är till exempel en stor, fast Verlet som andra Verlets hålls inuti.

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

## Nytt i version 4.31

Gubbarna kan ha kläder av ytor med textur, som i DressedBowl och DressedBowl1. Verlets studsar mot varandra, de med textur har friktion, och constrainten för fast avstånd heter Distance överallt.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
