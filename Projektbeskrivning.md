# Projektbeskrivning

## Verlet

En Verlet har position x, y och z, radie, massa, hastighet och färg, och en lista med inre Verlets.

## Ball

Ball ärver från Verlet och har tre inre Verlets med samma radie, bollens radie gånger roten ur 3 delat med roten ur 3 plus 2 (r = R·√3 / (√3 + 2)), så att de nuddar varandra och precis nuddar bollens kant. De tre hålls ihop med constraints för fast avstånd, lika med summan av deras radier, och hålls inuti bollen med constraints för inuti.

## Constraint

Det finns en abstrakt basklass Constraint med två Verlets och tre varianter:

- fast avstånd mellan dem,
- den ena ska vara inuti den andra,
- den ena ska vara utanför den andra.

## Simuleringen

På skärmen syns en stor Verlet som skål. Skålen innehåller bara 100 Ball och inget annat. Bollarna är så små att alla 100 får plats, och de placeras från start så att de inte överlappar varandra eller skålens kant. Varje Ball har ett constraint för att vara inuti skålen och ett constraint för att vara utanför varje annan Ball i skålen. Gravitationen är 9,81 nedåt.

## Integration

Simuleringen använder positions-Verlet. Hastigheten lagras inte separat, utan är skillnaden mellan nuvarande och förra positionen. I varje delsteg flyttas varje rörlig Verlet lika långt som i förra delsteget plus gravitationens bidrag, och sedan löses alla constraints genom att flytta positioner. Om tidssteget ändras mellan bildrutor skalas förflyttningen så att hastigheten behålls. Varje Verlets förra position är från start densamma som dess position, så att allt startar stillastående. Verletens hastighet räknas fram efter varje delsteg, men bara som information: att sätta den ändrar inte rörelsen.

## Klick på en Ball

När man klickar med vänster musknapp på en Ball får den en kraftig hastighet rakt uppåt. Det görs genom att flytta bollens och dess tre inre Verlets förra position nedåt, så att skillnaden mot nuvarande position blir en hastighet uppåt. Tidigare hastighet ersätts. Styrkan är en inställning i statuspanelen, "Klickstyrka uppåt (m/s)", från 0 till 500 m/s i steg om 5 och 80 m/s från start. Den sparas inte mellan körningar.

## Uppdelning

Fysiken och ritningen är skilda åt:

- **Simulation** sköter fysiken: gravitation, rörelse, constraints och att skjuta upp en Ball. Den vet ingenting om ritning.
- **SimulationView** är en egen UserControl som bara ritar simuleringen: skålen, bollarna och constraints. Den är dubbelbuffrad så att ritningen blir mjuk och utan flimmer.
- **Form1** innehåller SimulationView med Dock Fill. Form1 bygger upp skålen med bollarna och deras constraints, och kör timern som stegar fysiken och ber SimulationView rita om. Fönstret startar maximerat, och skålen med bollarna byggs först när fönstret visas, så att skålen fyller hela SimulationView från start. Skålen anpassas sedan efter SimulationViews storlek. Form1 tar också emot musklicket och tar reda på vilken Ball som är under muspekaren.
- **Statuspanelen** ligger i Form1, dockad överst ovanför SimulationView. Den är 56 pixlar hög så att texten syns helt. Den visar hur lång tid varje fysiksteg tar att beräkna i millisekunder, mätt med Stopwatch runt anropet till Simulation, så att ritningen inte räknas med. Den visar också ett medelvärde över den senaste sekunden, så att siffran inte fladdrar, och hur många steg det var under den sekunden. Till höger i panelen finns inställningen för klickstyrkan.

## Ritning

SimulationView ritar enligt följande. Verlets fylls inte med färg, utan ritas bara som blå kantlinjer. Constraints för fast avstånd ritas som röda linjer mellan mittpunkterna på de Verlets de håller ihop, så att de syns som en röd triangel mellan de tre inre Verlets i varje Ball. Linjerna ritas efter Verlets, så att de hamnar ovanpå. Constraints för inuti och utanför ritas inte.

## Teknik och första test

Projektet börjar i 2D med C# och Windows Forms, och första testet är 100 Ball som ska kollidera nere i botten av skålen.
