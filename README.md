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

## Nytt i version 4.27

Sidorna går genom hörnens mittpunkter, och Side > Add förklarar vad som är fel när det inte blir någon sida. Scenen BodyBowl är tillbaka, med en gubbe som .verlet och tio som .scen, och gubbarna har hudtextur.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
