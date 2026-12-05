# Projektbeskrivning

Det här är 3D-versionen av Verlet-simuleringen, fryst som v2.0. 2D-versionen är fryst som v1.0.

## Verlet

En Verlet är ett klot med position x, y och z, radie, massa, hastighet och färg, och en lista med inre Verlets. Positionen anges i meter, med y uppåt.

## Ball

Ball ärver från Verlet och har tre inre Verlets med samma radie, bollens radie gånger roten ur 3 delat med roten ur 3 plus 2 (r = R·√3 / (√3 + 2)), så att de nuddar varandra och precis nuddar bollens kant. De tre ligger i en liksidig triangel i bollens xy-plan. De hålls ihop med constraints för fast avstånd, lika med summan av deras radier, och hålls inuti bollen med constraints för inuti.

## Constraint

Det finns en abstrakt basklass Constraint med två Verlets och tre varianter, som alla verkar i 3D:

- fast avstånd mellan dem,
- den ena ska vara inuti den andra,
- den ena ska vara utanför den andra.

Constraints för inuti och utanför jämför först kvadrerade avstånd, så att par som redan uppfyller villkoret inte behöver räkna någon kvadratrot.

## Simuleringen

Skålen är en stor, fast sfär med radien 4 meter och mitten i origo. Skålen innehåller bara 100 Ball och inget annat. Bollarna placeras från start i ett kubiskt rutnät i skålens nedre del, så att de inte överlappar varandra eller skålens kant, och deras radie krymps tills alla 100 får plats. Varje Ball har ett constraint för att vara inuti skålen och ett constraint för att vara utanför varje annan Ball i skålen, så bollarna stöter mot varandra i 3D. Gravitationen är 9,81 m/s² nedåt i y.

## Integration

Simuleringen använder positions-Verlet i 3D. Hastigheten lagras inte separat, utan är skillnaden mellan nuvarande och förra positionen. I varje delsteg flyttas varje rörlig Verlet lika långt som i förra delsteget plus gravitationens bidrag, och sedan löses alla constraints genom att flytta positioner. Om tidssteget ändras mellan bildrutor skalas förflyttningen så att hastigheten behålls. Varje Verlets förra position är från start densamma som dess position, så att allt startar stillastående. Verletens hastighet räknas fram efter varje delsteg, men bara som information: att sätta den ändrar inte rörelsen.

## Kamera och mus

Simuleringen ritas med perspektiv från en kamera som kretsar runt skålen och från start tittar på den snett ovanifrån.

- **Musdrag med vänster knapp** vrider kameran runt skålen.
- **Scrollhjulet** zoomar in och ut.
- **Ett klick på en Ball**, utan att dra, ger den en kraftig hastighet rakt uppåt. Vilken boll som träffas avgörs genom att följa en stråle från kameran genom muspekaren; den närmaste bollen som strålen träffar får hastighetsspiken. Det görs genom att flytta bollens och dess tre inre Verlets förra position nedåt, så att skillnaden mot nuvarande position blir en hastighet uppåt. Tidigare hastighet ersätts.

Klickstyrkan är en inställning i statuspanelen, "Klickstyrka uppåt (m/s)", från 0 till 500 m/s i steg om 5 och 80 m/s från start. Den sparas inte mellan körningar.

## Uppdelning

Fysiken och ritningen är skilda åt:

- **Simulation** sköter fysiken: gravitation, rörelse, constraints, att skjuta upp en Ball och att hitta vilken Ball en stråle träffar. Den vet ingenting om ritning.
- **Camera** beskriver kameran: var den står, vart den tittar, perspektivprojektion till skärmen och strålen från kameran genom en punkt på skärmen.
- **SimulationView** är en egen UserControl som bara ritar simuleringen och tar emot musen för kameran. Den är dubbelbuffrad så att ritningen blir mjuk och utan flimmer. Vid ett klick utan drag skickar den strålen genom muspekaren vidare till Form1.
- **Form1** innehåller SimulationView med Dock Fill. Form1 bygger upp skålen med bollarna och deras constraints, ställer in kameran, och kör timern som stegar fysiken och ber SimulationView rita om. Fönstret startar maximerat. Form1 tar emot strålen från ett klick och låter Simulation ta reda på vilken Ball den träffar.
- **Statuspanelen** ligger i Form1, dockad överst ovanför SimulationView. Den visar hur lång tid varje fysiksteg tar att beräkna i millisekunder, mätt med Stopwatch runt anropet till Simulation, så att ritningen inte räknas med. Den visar också ett medelvärde över den senaste sekunden och hur många steg det var under den sekunden. Texten är dubbelbuffrad och uppdateras högst fyra gånger per sekund, så att den inte flimrar. Fysiktiden ligger till vänster och inställningen för klickstyrkan till höger, båda med den bredd de behöver.

## Ritning

SimulationView ritar enligt följande:

- **Skålen** ritas som ett genomskinligt trådnät med breddgrader och längdgrader. Den bakre halvan ritas före bollarna och den främre halvan efter, så att bollarna syns inuti skålen.
- **Bollarna** sorteras bakifrån och fram och ritas som skuggade klot, med en enkel ljuskälla snett uppifrån, från vänster och framifrån, så att de ser runda ut. Varje klot har en ljus punkt mot ljuskällan och mörknar mot kanten. Klotet ritas en gång för varje storlek i pixlar och återanvänds sedan, och ritas om när kameran vridits så att ljuspunkten flyttat sig.
- **Bollarnas inre Verlets** och constraints ritas inte, eftersom de ligger dolda inuti de ogenomskinliga kloten.

## Teknik och första test

Projektet började i 2D med C# och Windows Forms och är nu tredimensionellt, fortfarande i Windows Forms med egen perspektivritning. Första testet är 100 Ball som ska kollidera nere i botten av skålen.
