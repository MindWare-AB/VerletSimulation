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

## Nytt i version 4.7

I VerletEditor: ett klick på en gubbe under testet får den att ramla ihop, medan de andra går vidare. Gubben vänder efter sin verkliga fart, Alt + drag vrider alltid världen, Shift + drag ändrar storleken, och Help > Keys and Mouse (F1) beskriver tangenterna. View har fått Origo och Undo, zoom och position sparas med scenen, och ringarnas blå nyans visar djupet.

Mer om design och detaljer finns i [Projektbeskrivning.md](Projektbeskrivning.md).
