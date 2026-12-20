# Projektbeskrivning

Det här är Verlet-simuleringen i 3D med en generell editor för scener. 2D-versionen är fryst som v1.0 och 3D-versionen utan editor som v2.0.

## Projekt

Solution-filen Verlet.slnx innehåller fem projekt, alla i C# och .NET 10:

- **VerletCore** är ett klassbibliotek med det som båda programmen använder: Verlet, Constraint och dess varianter, scenerna (Scene, SceneVerlet, SceneConstraint och SceneBuilder) och ConstraintStyle med färgerna som constraints ritas med.
- **VerletSimulation** är simuleringen i Windows Forms. Den kör standardscenen eller en scen från en fil.
- **VerletEditor** är en editor i Windows Forms där man bygger scener av Verlets och constraints och sparar dem som JSON-filer.
- **VerletMotionCore** är ett klassbibliotek med det som VerletEditor och VerletMotion delar: rörelserna (SceneMotion och skelettet, som läses ur asf- och amc-filer eller ur en rörelse-constraint i en scenfil, och i äldre filer ur fältet "motion"), MotionConstraints, som gör en rörelse till en constraint i scenen och läser den därifrån, MotionBody, som bygger en kropp ur en rörelse, TestScene, med skålen och kroppen i sin omslutande Verlet på skålens botten, lyftet in i skålen, dragningen mot rörelsen, kameran mot skålens botten och flytten med Shift + drag, MotionConstraint, TestCollisions och SceneRoot. Det refererar VerletCore och VerletSimulation.
- **VerletMotion** är ett nytt program i Windows Forms. Fönstret, Form1, är 1600 × 900 pixlar, fyra gånger mallens 800 × 450, och skalas med skärmens DPI genom AutoScaleDimensions, som VerletEditor. Blir det då större än skärmen krymps det så att det får plats på arbetsytan, utan aktivitetsfältet, och centreras där. Överst finns en menyrad med menyn File: New (Ctrl+N), som tar bort alla kroppar så att bara skålen är kvar, Open… (Ctrl+O) och Save (Ctrl+S), som sparar och öppnar scenen, och Exit, som stänger programmet, och bredvid den menyn Body med Add och Iterate. Fönstret visar en skål som i VerletEditors tidigare testfönster, med samma storlek och utseende: en fäst (pinned) Verlet med radien 32 meter och mitten i (0, 32, 0), så att botten ligger vid y = 0. Den ritas som trådnät av VerletSimulations SimulationView, och kameran står som testfönstrets startvy rakt från sidan, med z åt höger, y uppåt och synfältet 0,2 grader, så att hela skålen syns. Skålen och kropparna är en scen, som simuleringen byggs ur med SceneBuilder. Projektet refererar VerletCore, VerletSimulation och VerletMotionCore.
  - **Body > Add** öppnar en fildialog som startar i MotionData, som letas efter uppåt från programmets mapp som i VerletEditor, och visar JSON-filer. Kroppen byggs ur rörelsen i den valda scenfilen, till exempel walk.json eller Human.json, med MotionBody, precis som i editorns tidigare testfönster; en fil utan rörelse ger ett meddelande. Kroppens Verlets i filen och testfönstrens tillstånd används inte. Kroppen läggs i skålen med TestScene.AddBodyAsComposite, som i editorn: i en omslutande Verlet, med den lägsta leden vid skålens botten, och åt sidan längs z om det redan står en kropp där. Simuleringen byggs om, med kollisionerna i TestCollisions och en MotionConstraint för varje kropp, med rörelsens standardstyrka. Verlets som redan fanns behåller sina positioner och hastigheter, och tiden behålls. De omslutande Verlets ritas som ringar och benen som röda streck. Kameran riktas sedan mot den nya kroppen i samma sidvy, så att kroppen fyller 80 % av fönstrets höjd, eller bredd om den tar slut först.
  - **Body > Iterate** (F6) gör samma sak som Test > Iterate i editorn: kroppar som inte har startats lyfts in i skålen med TestScene.LiftIntoBowl, kameran riktas mot skålens botten, där kroppen står, så att den senast tillagda kroppen tar upp halva fönstrets höjd, och simuleringen startar. Den stegas som i VerletSimulations fönster, var 15:e millisekund med högst 1/30 s per steg, med 8 delsteg och 10 varv. Kroppen dras mot sin rörelse och går i skålen. Går simuleringen redan händer ingenting. Det finns ännu inget sätt att stoppa den, och varken Lock Root, Step, Reset View eller vinklarna finns här.
  - **Shift + musdrag med vänster knapp** flyttar en kropp, som i editorns tidigare testfönster, med TestScene.DragInViewPlane: alla dess leder och dess omslutande Verlet flyttas lika mycket, i sidled och höjdled på skärmen, i det lodräta plan genom kroppens mitt som är vänt mot kameran, och kroppen behåller sin fart. Kroppen som flyttas är den vars omslutande Verlet muspekaren är över när draget börjar, annars den vars omslutande Verlet är närmast muspekaren. Det går både när simuleringen står still och när den går, och en kropp som flyttas innan Iterate lyfts in i skålen från där den står.
  - **File > New** tar bort alla kroppar, med sina leder, omslutande Verlets och constraints, så att bara skålen är kvar. Simuleringen stoppas och börjar om från tiden 0 med samma gravitation, delsteg och constraint-varv, kameran visar startvyn med hela skålen, och nästa Save föreslår ingen fil.
  - **File > Save** sparar skålen och alla kroppar i en JSON-fil som väljs i en fildialog, med "format": "VerletMotion" överst. Filen har scenen med skålen och kropparna i VerletCores scenformat, skålens id, och för varje kropp filen den lades till från, vilken Verlet i scenen varje led är, id för dess omslutande Verlet, rörelsen med skelettet och alla bildrutor, och om den har startats. Som upplysning, när filen läses av en människa, har varje kropp också rotens position, riktningen i grader från z-axeln mot x-axeln (vinkelrätt mot linjen mellan höfterna, som i editorns sparade testfönster), aktuell bildruta och aktuellt varv, båda räknade från 1. Sist kommer simuleringens tid, senaste delstegets längd, gravitationen, delsteg, constraint-varv, om simuleringen gick, varje Verlets position, förra position, hastighet och tyngd, och kameran. Talvektorer och bildrutor skrivs på en rad var, med tal som läses tillbaka exakt. Typerna ligger i VerletMotion/Saved: SavedScene, SavedBody, SavedVerlet, SavedCamera, SavedSceneFile och SavedArrayConverter.
  - **File > Open** läser en fil som File > Save har sparat och återskapar exakt samma scen: simuleringen stoppas, kropparna som finns tas bort, scenen byggs om och varje Verlet ställs där den var, lika snabb, med samma tid. Kropparnas bildruta och varv följer av tiden, eftersom MotionConstraint räknar dem ur simuleringens tid, så de blir desamma. Kroppar som inte hade startats lyfts in i skålen när Body > Iterate startar, och simuleringen startar om den gick. Kameran ställs inte som den sparades, utan i sidvyn med skålens mitt mitt i fönstret i sidled och kropparna mitt i höjdled, och zoomas så att alla kroppar med sina omslutande Verlets ryms i fönstret, högst 90 % av höjden eller bredden; eftersom skålen står i mitten räknas bredden från skålens mitt till den kropp som är längst bort. Utan kroppar blir det startvyn med hela skålen. Den sparade kameran finns kvar i filen men används inte. Att öppna en fil och spara den igen ger samma fil. En fil som inte är en VerletMotion-fil, till exempel en scenfil från editorn, eller som inte stämmer med sin scen, ger ett felmeddelande och ändrar ingenting.

Varje projekt ligger i en egen mapp bredvid solution-filen, och mappen MotionData med rörelsefilerna ligger också där. Editorn hittar MotionData genom att leta uppåt från sin programmapp, så den hittas oavsett vad solution-mappen heter.

## Mappstruktur

```
Verlet.slnx
Projektbeskrivning.md
MotionData/                  07.asf, 07_01.amc, Body2.json, heavy.json, Human.json, scen.json, walk.json
VerletCore/
    VerletCore.csproj
    BodyAxis.cs, BuiltScene.cs, ColorJsonConverter.cs, TwistGeometry.cs
    Constraint/              Constraint.cs, AngleConstraint.cs, DistanceConstraint.cs,
                             InsideConstraint.cs, OutsideConstraint.cs, ConstraintStyle.cs,
                             SceneOnlyConstraint.cs
    Scene/                   Scene.cs, LegacyItem.cs, LegacyScene.cs, VersionOnly.cs,
                             SceneBuilder.cs, SceneConstraint.cs, SceneConstraintType.cs,
                             SceneTwist.cs, SceneVerlet.cs
    Verlet/                  Verlet.cs, Ball.cs
VerletSimulation/
    VerletSimulation.csproj
    BufferedLabel.cs, Camera.cs, Program.cs, StepStats.cs
    FormVerletSimulation.cs, FormVerletSimulation.Designer.cs, FormVerletSimulation.resx
    Constraint/              CollisionGrid.cs
    Simulation/              Simulation.cs, SimulationState.cs, SimulationView.cs, SimulationView.resx
VerletEditor/
    VerletEditor.csproj
    ConstraintProperties.cs, EditorView.cs, IterateSettingsDialog.cs,
    MotionConstraintProperties.cs, NewVerletProperties.cs, Program.cs, VerletProperties.cs
    EditorForm/              EditorForm.cs, EditorForm.SceneTest.cs, EditorForm.VerletTree.cs, EditorForm.Designer.cs
    SceneView/               SceneView.cs, SceneViewport.cs, SceneSelection.cs, SceneComposites.cs,
                             SceneHitTester.cs, SceneMouseInput.cs, SceneEditing.cs, SceneIterator.cs
        SceneAdding/         SceneAdding.cs, VerletPlacement.cs, ConstraintPicking.cs, ConstraintRules.cs
        SceneRenderer/       SceneRenderer.cs, Arc.cs
VerletMotionCore/
    VerletMotionCore.csproj
    Constraint/              MotionConstraint.cs, KeepInPlane.cs
        TestCollisions/      TestCollisions.cs, Body.cs, Composite.cs,
                             CarriedDistance.cs, CarriedInside.cs, CarriedOutside.cs
    Motion/                  MotionAngle.cs, MotionBody.cs, MotionBone.cs, MotionChannel.cs,
                             MotionJoint.cs, MotionSkeleton.cs, MotionTwist.cs
        SceneMotion/         SceneMotion.cs, MotionReader.cs, MotionKinematics.cs,
                             MotionAngleLimits.cs, MotionSceneFile.cs, MotionConstraints.cs, Vec.cs, Mat.cs
    SceneRoot/               SceneRoot.cs, Ball.cs
    TestScene/               TestScene.cs
VerletMotion/
    VerletMotion.csproj
    Program.cs, Form1.cs, Form1.Designer.cs, Body.cs
    Saved/                   SavedScene.cs, SavedBody.cs, SavedVerlet.cs, SavedCamera.cs, SavedSceneFile.cs,
                             SavedArrayConverter.cs
```

Filerna följer de här reglerna:

- **En typ per fil**, och filen heter som typen. Det gäller klasser, records, structs och enums.
- **Arv:** en basklass ligger i en mapp med sitt eget namn, tillsammans med klasserna som ärver av den, som Constraint/ och Verlet/ i VerletCore. En klass i ett annat projekt som ärver av en sådan basklass ligger i en mapp med basklassens namn i sitt eget projekt, som CollisionGrid och TestCollisions.
- **Gemensamt prefix:** klasser som hör ihop och börjar på samma ord ligger i en mapp med det namnet, som Scene/, Motion/ och Simulation/.
- **Uppdelade klasser:** en stor klass är uppdelad i en tunn koordinator och delar med var sitt ansvar, i en mapp med klassens namn. Koordinatorn har kvar alla publika medlemmar och skickar dem vidare till delarna, som är internal. Så är SceneView, SceneAdding och SceneMotion uppdelade. SceneMotions delar är internal, så att de inte sparas i scenfilen.
- **Nästlade typer** har egna filer i samma mapp som huvudklassen, som en del av samma partial-klass. De har kvar sina namn och sin synlighet, till exempel Scene.LegacyScene och SceneRenderer.Arc.
- **Formulär** ligger tillsammans med sina .Designer.cs- och .resx-filer.
- **Namnrymderna** följer projekten och inte mapparna: VerletCore, VerletSimulation, VerletEditor, VerletMotionCore och VerletMotion.

## Allt är Verlets

En scen består bara av Verlets och constraints mellan dem. Det finns inga särskilda begrepp som skål eller boll:

- **En skål** är en stor, fast Verlet som andra Verlets har en constraint för att vara inuti.
- **En boll** är en vanlig, rörlig Verlet.

Att en Verlet är en behållare följer bara av constraints: en Verlet som är den yttre i någon constraint för inuti ritas som en genomskinlig behållare, både i editorn och i simuleringen. Alla andra Verlets ritas som fyllda klot.

## Verlet

En Verlet är ett klot med position x, y och z, radie, massa, hastighet och färg, och kan vara fast eller rörlig. Positionen anges i meter, med y uppåt. En fast Verlet rör sig aldrig: varken gravitationen eller constraints flyttar den, och dess massa används inte.

Verlet har också en lista med inre Verlets, och VerletCore har kvar klassen Ball, en Verlet med tre inre Verlets som hålls ihop av constraints. Ingen av dem används längre av scenerna, eftersom en boll nu bara är en vanlig Verlet.

## Constraint

Det finns en abstrakt basklass Constraint med två Verlets, A och B, och fyra varianter, som alla verkar i 3D:

- **fast avstånd** mellan deras mittpunkter,
- **inuti:** A ska ligga helt inuti B,
- **utanför:** A och B får inte överlappa,
- **vinkel (Angle):** har även en ledpunkt mellan A och B. Böjningen är vinkeln vid leden mellan riktningarna mot A och B. Vridningen är riktningen mot B kring axeln mot A, mätt från en axel i kroppens lokala koordinatsystem, som byggs av roten och de båda höfterna. Båda har ett minsta och ett största värde.

En kropp från en rörelsefil får en vinkel för varje par av grannar till en led, och gränserna är det minsta och största värdet i filens alla bildrutor. Är leden rak har vridningen ingen betydelse och begränsas inte. Utan rörelse (Rest Pose) kommer böjningens gränser från skelettfilens limits, och vridningen är fri. När en vinkel är utanför flyttas A och B så lite som möjligt efter massorna, och leden och höfterna får motkraften, så att kroppen inte driver sig själv. Vridningens gräns bromsar bara och ger ingen egen fart. Vinklarna ritas som lila bågar; View > Show Angle visar och döljer dem i editorn, och tangenten V i simuleringsfönstret.

Skelettets ben bildar ett träd utan slingor, så bålen kan annars vika sig och vridas fritt mellan höfterna och axlarna. Därför får kroppen också **stag**, constraints för fast avstånd som inte är ben, med avståndet mellan lederna i första bildrutan:

- **Bålen** är en fyrkant av vänster och höger höft (lhipjoint, rhipjoint) och höger och vänster axel (rclavicle, lclavicle). Den får sina fyra sidor och båda diagonalerna mellan motstående hörn, alltså vänster höft till höger axel och höger höft till vänster axel.
- **Bäckenet** (roten och båda höfterna) och **skuldrorna** (thorax och båda axlarna) låses som trianglar.

Ett par som redan är ett ben eller ett annat stag läggs inte till igen, så med CMU:s skelett blir det sex stag. En fyrkant eller triangel vars leder inte alla finns i skelettet hoppas över. Stagen läggs till när en rörelse importeras och i Test > Scene och Rest Pose; scenfiler som redan är sparade, som MotionData/Human.json, har dem inte.

Korrektionen fördelas efter invers massa, så en tyngre Verlet flyttas mindre och en fast inte alls. Constraints för inuti och utanför jämför först kvadrerade avstånd, så att par som redan uppfyller villkoret inte behöver räkna någon kvadratrot.

## Simuleringen

Simuleringen kör en scens Verlets och constraints precis som de står i scenen; ingenting läggs till automatiskt. Gravitationen är 9,81 m/s² nedåt i y.

**Standardscenen** är byggd på samma sätt som alla andra scener:

- en stor, fast Verlet med radien 4 meter och mitten i origo, som skål,
- 100 lika stora, rörliga Verlets inuti den, placerade i ett kubiskt rutnät i skålens nedre del så att de inte överlappar varandra eller skålens kant. Deras radie börjar på 10 % av skålens och krymps tills alla 100 får plats, vilket blir 0,40 meter,
- en constraint för inuti från varje liten Verlet till skålen, 100 stycken,
- en constraint för utanför mellan varje par av små Verlets, 4 950 stycken.

Simuleringen startar med standardscenen om ingen scenfil anges. Standardscenen finns bara i simuleringen; editorn startar med en tom scen.

## Scener som JSON

En scen sparas som en JSON-fil med version, Verlets och constraints. Alla positioner, radier och avstånd är i meter med y uppåt, massan i kilogram och färgen som "#RRGGBB" (eller "#AARRGGBB" för genomskinliga färger). Här en skål med två bollar som hålls på fast avstånd från varandra:

```json
{
  "version": 3,
  "verlets": [
    { "id": 1, "x": 0, "y": 0, "z": 0, "radius": 3, "mass": 1, "color": "#2D3750", "fixed": true },
    { "id": 2, "x": -1.5, "y": 0.5, "z": 0, "radius": 0.6, "mass": 5, "color": "#FF4500", "fixed": false },
    { "id": 3, "x": 1.2, "y": 1, "z": 0, "radius": 0.35, "mass": 1, "color": "#FFD700", "fixed": false }
  ],
  "constraints": [
    { "type": "inside", "a": 2, "b": 1 },
    { "type": "inside", "a": 3, "b": 1 },
    { "type": "distance", "a": 2, "b": 3, "distance": 2 }
  ]
}
```

- **Verletens id** är ett unikt heltal större än 0. Constraints pekar ut Verlets med sitt id och inte med sin plats i listan, så att de fortsätter peka på rätt Verlets när andra tas bort.
- **`fixed`** säger om Verleten är fast.
- **`parent`** finns bara på en Verlet som ingår i en sammansatt Verlet, och är då den sammansatta Verletens id. Fältet utelämnas annars, så att filer utan sammansatta Verlets ser ut som förut, och simuleringen bryr sig inte om det.
- **`enclosing`** är `true` på en omslutande Verlet, den sammansatta Verlet som editorn lägger runt en inläst kropp, se nedan. Fältet skrivs bara när det är `true`, och simuleringen bryr sig inte om det.
- **Constraints** har en typ, `distance` (fast avstånd), `inside` (inuti), `outside` (utanför) eller `angle` (vinkel), och två Verlets, `a` och `b`. För `inside` är det `a` som ska ligga inuti `b`. Bara fast avstånd har ett `distance`. En vinkel har ledpunkten `joint`, böjningens gränser `minAngle` och `maxAngle` i grader och, om vridningen är begränsad, `twist` med `min`, `max`, referensaxeln `axis` och de tre Verlets `origin`, `left` och `right` som kroppens koordinatsystem byggs av. `max` kan vara över 180 när intervallet går förbi 180.

När en fil läses kontrolleras den: en nyare version än programmet förstår, text som inte är JSON, ogiltiga färger, radier eller massor som inte är större än 0, Verlets utan unikt id, constraints som pekar på Verlets som inte finns eller på samma Verlet två gånger, en `parent` som pekar på en Verlet som inte finns eller i en ring tillbaka till Verleten själv, okända constrainttyper och fast avstånd utan ett avstånd större än 0 ger alla ett tydligt felmeddelande i stället för att programmet kraschar.

**Äldre filer** går fortfarande att öppna. Version 1 och 2 hade en skål och bollar, där bollarna automatiskt hölls inuti skålen och utanför varandra. De görs om till version 3 så att de beter sig som förut: skålen blir en fast Verlet, bollarna blir rörliga Verlets, och de automatiska constraints skrivs ut, utom utanför mellan bollar som hade en egen constraint. Filer i version 1 saknade id, så bollarna numreras då i ordning. Scenen sparas som version 3 nästa gång.

**SceneBuilder** i VerletCore gör om en scen till simuleringens Verlets och constraints, utan att lägga till något, och tar reda på vilka Verlets som är behållare.

## VerletEditor

I editorn byggs scener i 2D av Verlets och constraints:

- **Vy:** scenen visas ovanifrån (x åt höger, z nedåt) eller från sidan (x åt höger, y uppåt). Det fasta rutnätet i bakgrunden, längs x- och y-axeln, är borttaget, och statusraden visar bara zoomen. I stället kan varje Verlet visa ett eget klotrutnät, se Visa rutnät nedan. Vyn anpassas så att hela scenen syns, och zoomar ut om något hamnar utanför.
- **Visa rutnät:** en Verlet har egenskapen Visa rutnät (SceneVerlet.ShowGrid, "showGrid" i scenfilen), som är av som standard och sparas med scenen när den är på. Då ritas ett klotrutnät på Verletens yta (SceneRenderer.DrawSphereGrid): breddgrader och längdgrader var 15:e grad, med polerna på y-axeln. Rutnätet ligger på klotet i scenen och vrids med kameran, så att det syns från vilket håll Verleten visas. Den del som vetter mot betraktaren ritas heldragen. Baksidan ritas svagare genom en behållare, en genomskinlig Verlet eller en sammansatt Verlet, och inte alls på en fylld Verlet. Rutnätet ritas inte när Verleten är mindre än 6 pixlar på skärmen. Egenskapen påverkar inte simuleringen, och en kopierad Verlet får den också.
- **Verlets** ritas alla som en ring utan fyllning, i det fasta färgschemats blå (gul när de är markerade), se Färgschemat nedan, och sorteras efter den koordinat som inte syns. Utan fyllning blandas inga färger: det som syns genom en Verlet, till exempel ett streck för inuti, har sin rena färg, och inuti är exakt magenta. Egenskapen Transparent gör därför ingen skillnad i editorn, bara i simuleringens egen vy. **Pinned:** egenskapen som förut hette Heavy (tung) heter nu Pinned överallt: i koden (SceneVerlet.Pinned, Verlet.IsPinned), i egenskapsfönstret och i sparade filer ("pinned"). Äldre filer med "heavy" läses fortfarande in, i scenfiler och i VerletMotions sparade filer (SceneVerlet.PinnedFromHeavy och SavedVerlet.PinnedFromHeavy, som bara läses och aldrig skrivs), och sparas sedan med "pinned"; MotionData-filerna är omskrivna. En fäst Verlet (Pinned true) ritas som en blå ring utan fyllning. En Verlet som inte är fäst (Pinned false) fylls med en ljusare blå, RGB 120, 160, 255 (ColorScheme.VerletFill), och ringen runt om behåller den mörkare blå, RGB 0, 0, 255; markerad blir både fyllning och ring gula. Krysset i mitten som förut visade en fäst Verlet är borttaget. En Verlet som ligger inuti en annan ofäst Verlet syns på sin mörkblå ring mot den ljusare fyllningen.
- **Färgschemat i editorn** är fast, med exakta, rena färger utan blandning, genomskinlighet eller nyanser, och alla står på ett ställe i koden: **VerletCore.ColorScheme**. Editorn ritar bara med dem, och ConstraintStyle, som simuleringens vy använder, tar sina färger därifrån. En färg ändras alltså bara i ColorScheme. Vyn ritas utan kantutjämning (SmoothingMode.None och text utan utjämning), så att varje pixel är bakgrunden eller en av schemats färger; i en kontroll med walk.json och en egen scen, med klotrutnät och markering, fanns inga andra färger i bilden. Klotrutnätets baksida är prickad i stället för genomskinlig. Färgerna:
  - **Verlet:** blå, RGB 0, 0, 255, ringen; fyllningen i en Verlet som inte är fäst är ljusare blå, RGB 120, 160, 255.
  - **Fast avstånd (fixed):** röd, RGB 255, 0, 0.
  - **Utanför (outside):** grön, RGB 0, 255, 0.
  - **Inuti (inside):** magenta, RGB 255, 0, 255. Inuti och vinkeln har bytt färg med varandra; förut var inuti cyan och vinkeln magenta.
  - **Vinkel (angle):** cyan, RGB 0, 255, 255, som en båge.
  - **Markerat:** gul, RGB 255, 255, 0.
  - **Rörelsen (MotionConstraint):** vit, RGB 255, 255, 255, och axlarna i hörnet röd, grön och blå.
  - **Bakgrunden:** mellangrå, RGB 140, 140, 140, så att den blå färgen syns tydligt utan att de andra färgerna försvinner. Förut var den nästan svart (20, 20, 28) och sedan mörkgrå (64, 64, 64).
  - **Verlets:** alla är blå, även behållare, sammansatta och omslutande Verlets, oavsett Verletens egen färg. Verletens egen färg (SceneVerlet.Color) finns kvar i scenfilen och används av simuleringen, men visas inte längre i editorns egenskapsfönster eller panel.
  - **Constraints:** förut var fast avstånd och utanför blandade nyanser, (235, 70, 70) och (80, 220, 120), och inuti i ConstraintStyle grön. Vinkelns båge ritas vid ledpunkten mellan riktningarna mot de två grannarna, med en tredjedel av avståndet till den närmaste grannen som radie, men alltid utanför ledens ring (SceneRenderer.ArcOf). Förut var bågen högst 16 pixlar och såg ut som en ring till runt leden. Rörelsen är vit, så att den inte förväxlas med de andra; förut var den turkos och sedan rosa.
  - **Markeringen:** en markerad Verlet eller constraint ritas gul så länge den är markerad och får sin vanliga färg igen när markeringen tas bort. De markerade constraints ritas sist, så att de ligger ovanpå andra streck.
  - **Borttaget:** den streckade guldringen runt markerade Verlets, den guldfärgade kanten på markerade constraints och färgerna per Verlet. Constraints som hör till en markerad Verlet framhävs inte heller längre, varken med det ljusa skenet bakom strecket, med bredare streck eller genom att visas fast deras typ är dold: att markera en Verlet gör bara den gul, och en constraint markeras bara när den väljs direkt, i bilden eller i trädet. **Inuti ritas alltid** i sin färg när typen visas, även från en Verlet till dess egen förälder (Parent), till exempel lederna i en kropp mot dess omslutande Verlet; förut ritades de bara när föräldern var markerad, och då med det vita skenet, så att de aldrig syntes i sin egen färg.
- **Markera och dra:** en Verlet markeras genom att klicka på den, och en behållare genom att klicka på dess kant eller mitt, så att ett klick på en tom plats inuti den inte markerar den. En Verlet kan dras, och den koordinat som inte syns i vyn behålls. Constraints kan inte dras, utan följer med sina Verlets.
- **Vrida vyn med musen:** när vänster musknapp hålls nere där ingen Verlet finns, på en tom plats eller på ett constraint-streck, vrids vyn när musen dras (SceneViewport.RotateBy). Ett vågrätt drag vrider kring skärmens lodräta axel, alltså kring y från sidan och kring z ovanifrån. Ett lodrätt drag tippar kring skärmens vågräta axel, x. Det är 0,008 radianer per pixel, som i den gamla testvyn. Vyn vrids kring mitten av alla Verlets, som ligger kvar på samma plats i bilden. Vridningen ändrar bara kamerans vinkel och aldrig några Verlets positioner eller radier: hela världen visas från ett annat håll. Eftersom alla Verlets ritas som cirklar, som ser likadana ut från alla håll, syntes först bara att gubbens leder bytte plats i bilden, som om gubben roterades. Därför finns klotrutnätet, se Visa rutnät ovan, som vrids med kameran. Axlarna x, y och z visas i rött, grönt och blått i nedre vänstra hörnet, vridna som kameran (SceneRenderer.DrawAxes). Projektionen är fortfarande parallell, så ringarna förblir cirklar. Med vridningen räknas allt i vyn om: ritningen, klicken, vad som ligger närmast och ritas sist, och dragen. En dragen Verlet följer musen i skärmens plan och behåller sitt djup, avståndet mot betraktaren. Utan vridning är allt exakt som förut. Klick och drag på en Verlet markerar och flyttar den som förut. Ett klick på en tom plats avmarkerar fortfarande allt, men först när knappen släpps utan att musen har dragits, så att markeringen behålls när vyn vrids. Top View, Side View och en nyöppnad scen tar bort vridningen. Inne i en behållare, till exempel den fästa Verlet som gubben står i, träffar ett klick behållaren, så där flyttas den. Vyn vrids från en plats utanför den.
- **Markera en constraint:** en constraint markeras genom att klicka på dess streck, även där strecket går över Verlets, så att en constraint mellan två Verlets som nuddar varandra också går att markera. Nära en Verlets mitt tar klicket Verleten i stället, så att den fortfarande går att markera och dra. Det gäller även en constraint för inuti, som markeras på strecket mellan mittpunkterna.
- **Alt-klick på en kropp** markerar dess rörelse (MotionConstraint), i stället för benet, vinkeln eller Verleten under pekaren (SceneHitTester.MotionAt): den innersta Verlet under pekaren som är en av kroppens leder, dess omslutande Verlet eller en Verlet inuti den avgör vilken kropp. Ctrl + Alt-klick lägger till den i markeringen eller tar bort den. När Alt släpps efter ett Alt-klick aktiveras inte menyraden. Är pekaren inte på en kropp med en rörelse gör Alt-klick som ett vanligt klick.
- **Markera flera med Ctrl-klick:** Ctrl-klick på en Verlet eller på en constraints streck lägger till den i markeringen, och ett nytt Ctrl-klick på något som redan är markerat tar bort det ur markeringen. Verlets och constraints kan vara markerade samtidigt. Ctrl-klick på en tom plats ändrar inte markeringen. Varje markerad Verlet och constraint ritas gul så länge den är markerad, se Färgschemat nedan. Ett vanligt klick på en Verlet som redan är markerad behåller hela markeringen, och drar man den flyttas alla markerade Verlets tillsammans. Ett vanligt klick någon annanstans ersätter markeringen.
- **Ändra radien med Shift + drag:** när en Verlet är markerad ändrar Shift + musdrag med vänster knapp dess radie. Radien ändras lika mycket som musens avstånd från Verletens mitt, i vyns plan: dras musen utåt från mitten blir Verleten större, och inåt mindre. Mittpunkten ligger still, och markeringen ändras inte, så draget kan börja var som helst i vyn. Det är den markerade Verlet som klickades senast som ändras; är flera markerade ändras bara den. Radien blir aldrig mindre än 1 mm. Det fungerar på alla Verlets som inte är låsta, även en omslutande Verlet och en sammansatt Verlet.
- **Allt inuti skalas med radien:** när en Verlets radie ändras, med Shift + drag eller i egenskapsfönstret, skalas allt inuti den, på alla nivåer, med samma faktor (SceneComposites.ScaleContents): varje inre Verlets position räknat från mitten, dess radie och längden i varje constraint för fast avstånd mellan två inre Verlets. Vinklar påverkas inte av en skalning, och constraints mot Verlets utanför ändras inte. Massorna ändras inte. **Rörelsen skalas lika mycket:** ligger alla leder i en kropp bland det som skalas, får dess rörelse-constraint sin skala gånger samma faktor, direkt i scenen (SceneComposites.ScaleContents). MotionConstraint räknar målen som ledernas plats i rörelsens bildruta, efter vridningen till x-led, räknat från rot-Verleten och gånger Scale, och flyttar kroppen framåt lika mycket som filens rot gånger Scale. Med samma faktor för målen, radierna och de fasta avstånden går en skalad kropp som förut, med lika mycket längre steg; förut fick målen kroppens gamla storlek, så att benen drogs mot roten och kroppen sparkade. Med faktorn 1 ändras ingenting. Inuti betyder här Verlets som har den som förälder (Parent), som i trädet. En låst Verlet inuti hindrar Shift + drag, eftersom den annars skulle skalas. Panelen och egenskapsfönstret visar radien medan man drar, och när musen släpps räknas scenen som ändrad och vyn zoomar ut om Verleten inte längre får plats. Utan markerad Verlet gör Shift + klick samma sak som ett vanligt klick.
- **Sammansatta Verlets** markeras, Ctrl-klickas och dras som vanliga Verlets, se nedan.
- **Markera alla:** Verlet > Select All markerar alla Verlets, och Constraint > Select All markerar alla constraints. Markerade constraints ritas även om deras typ är dold under Visa constraints, så att Select All visar alla constraints i scenen. Kortkommandona Ctrl+A och Ctrl+Skift+A fungerar när vyn har fokus; i panelens fält och i egenskapsfönstret markerar Ctrl+A fortfarande text. Verlet > Deselect All och Constraint > Deselect All avmarkerar på samma sätt alla Verlets respektive alla constraints, och behåller den andra sorten.
- **Ta bort:** Delete eller knappen i panelen tar bort allt som är markerat: de markerade constraints, och de markerade Verlets, var och en tillsammans med alla constraints den ingår i.
- **Statusraden** visar antalet Verlets, hur många av dem som är fasta och antalet constraints, och vad användaren ska göra härnäst medan något läggs till.

Fönstret startar maximerat med en **tom scen**. Editorn har ingen inbyggd scen, utan alla Verlets skapar användaren själv, med Verlet > Add, Duplicate eller Import. En scenfil kan också ges som första argument på kommandoraden, och öppnas då i stället.

### Sammansatta Verlets

Det som läses in med Verlet > Import blir en **sammansatt Verlet**: en vanlig Verlet, en ring, som innehåller de importerade Verlets och constraints.

- **Ringen** omsluter de importerade Verlets på översta nivån med 5 % marginal. Den har mitt i deras gemensamma omfång och massan av dem tillsammans. Den ritas som en ljus ring med en svag fyllning, och dess inre Verlets och constraints ritas inuti den, ovanpå det som ligger bakom.
- **Den beter sig som en vanlig Verlet.** Ett klick innanför ringen, där ingen inre Verlet ligger, markerar den, även på en inre constraint eller där dess egna constraints ritas. Ett klick på en inre Verlet markerar först den inre, och ett nytt klick på samma ställe markerar ringen, se nedan. Ctrl-klick lägger till den i markeringen eller tar bort den, och det som redan var markerat behålls. Den kan dras, och ändras dess position i panelen eller i egenskapsfönstret, så flyttas alla dess inre Verlets lika mycket. Den kan ha egna constraints, till exempel inuti en stor Verlet.
- **Dess inre Verlets** kan markeras var för sig genom att klicka på dem, till exempel en led i en importerad kropp. En markerad inre Verlet dras, tas bort och ändras som en vanlig Verlet; en omslutande Verlet följer då efter, så att den fortfarande är så liten som möjligt runt sina inre. Är både en inre Verlet och en Verlet som den ligger i markerade flyttas den inre bara med den yttre när de dras, inte två gånger. **Dess inre constraints** kan inte markeras var för sig. Select All markerar bara Verlets och constraints som inte ingår i en sammansatt Verlet.
- **Delete och Duplicate** gäller hela den sammansatta Verleten: den tas bort eller kopieras tillsammans med allt den innehåller, och kopiorna av de inre ingår i kopian.
- **I simuleringen** finns ingen särskild sammansatt Verlet, bara Verlets och constraints. Därför får varje importerad Verlet på översta nivån en constraint inuti ringen när den importeras, så att den sammansatta hänger ihop. Ringen blir då en behållare och ritas som trådnät i simuleringen.
- **Iterate** flyttar ringen och de inre var för sig efter sina constraints.
- **Ett klick markerar den innersta och minsta Verlet under muspekaren**, även en inre Verlet i en sammansatt Verlet, och inte den yttersta. Ett nytt klick på samma ställe markerar nästa nivå utåt, den näst minsta Verlet som innehåller punkten, och så vidare, så att även den omslutande Verleten och de Verlets den ligger i går att nå. Efter den största börjar det om med den innersta. Flyttas musen mellan klicken, eller skiljer sig Ctrl, börjar det om med den innersta (SceneHitTester.VerletsContaining och SceneMouseInput.CycleClick).

En sammansatt Verlet sparas i scenfilen, se parent ovan. En importerad fil som själv har sammansatta Verlets behåller dem, inuti den nya.

**Rörelsen läggs i 2D, med gångriktningen längs x.** Editorns vy och testet i huvudfönstret är i 2D, men en rörelse från CMU-databasen kan gå åt vilket håll som helst; 07_01.amc går till exempel längs z, så att kroppen stod på stället i vyn. File > Import Motion och Test > Rest Pose vrider därför rörelsen runt Y-axeln så att rotens väg från första till sista bildrutan går åt +x, och lägger alla leder i planet z = 0 (SceneMotion.AlignWalkWithX). Vridningen sparas i rörelsen som `heading`, i radianer, och planet som `planar`, så att SceneMotion.JointPositions ger samma platta, vridna ställningar när scenfilen öppnas igen; båda gäller både kroppen och dragningen mot rörelsen. Vänster och höger sida hamnar då på varandra. Under Test > Iterate håller KeepInPlane kroppens Verlets kvar i z = 0, både positionen och förra positionen, eftersom vinklar och kollisioner annars långsamt för ut dem ur planet. Gångriktningen räknas ut ur rot-Verletens förflyttning mellan första och sista bildrutan i rörelsefilen, och hela rörelsen vrids runt Y-axeln så att den blir positiv x, innan z sätts till 0. För 07_01.amc är vridningen 89,4°: roten flyttas före vridningen x 0,037 m och z 3,582 m, och efter vridningen x 3,582 m och z 0. Statusraden visar rotens x och z i första och sista bildrutan före och efter vridningen (SceneMotion.AlignReport); hela texten syns som tooltip när muspekaren hålls över statusraden, och den skrivs också till Visual Studios Output-fönster.

En scenfil med en rörelse som sparades före detta, utan `planar`, till exempel scen.json och Human.json i MotionData, vrids när den öppnas (EditorForm.AlignOpenedBody): kroppen byggs om som vid Import Motion, ur första bildrutan i den vridna, platta rörelsen, med roten kvar där den stod men i z = 0. Fasta avstånd mellan lederna får de nya längderna och vinklarna nya gränser, eftersom de gamla kom från ställningen i 3D. Statusraden säger det, och scenen räknas som ändrad, så att den vridna kroppen kan sparas. walk.json och heavy.json i MotionData är sparade på nytt efter vridningen, med `heading` och `planar` i rörelsen och kroppens leder i z = 0, så att de öppnas utan att vridas igen.

En kropp som läses in med File > Import Motion eller Test > Rest Pose läggs i en **omslutande Verlet**: en sammansatt Verlet utan marginal, den minsta ringen som omsluter alla kroppens leder med radierna medräknade, så att hela kroppen ligger inuti den. Den har kroppens massa, 70 kg, varje led har en constraint inuti mot den, och den är markerad med `enclosing` i scenfilen. I editorn beter den sig som andra sammansatta Verlets och ritas som en ring.

**File > Import Motion** (F5) läser in kroppen direkt i huvudfönstret och öppnar inget testfönster. Kroppen blir Verlets och constraints i editorns scen, i en ny omslutande Verlet, som markeras. **Den nya omslutande Verleten innehåller bara kroppens leder**, och inga Verlets som redan finns i scenen flyttas eller ändras av importen. Kroppen läggs därför, utan att vridas, där dess ring inte överlappar något som redan finns, med 20 cm emellan (SceneEditing.FreeSpotForBody), så att ringen inte heller ser ut att omsluta andra Verlets eller knuffar dem i ett test. **Är en Verlet markerad** vid importen läggs den omslutande Verleten inuti den: kroppen flyttas till en ledig plats i den, i höjd med dess mitt och så nära mitten som möjligt, ringen får en constraint inuti mot den, och den markerade blir en sammansatt Verlet som ringen ingår i, så att den tar med sig kroppen när den dras. Är flera markerade gäller det den som klickades senast. Är den markerade för liten för kroppen läggs den ändå in, och statusraden säger att constraint inuti inte är uppfylld förrän den görs större; finns ingen ledig plats i den hamnar kroppen i dess mitt, och statusraden säger det. En omslutande Verlet runt en annan kropp tar inte emot en ny kropp, eftersom den då skulle växa runt båda; då läggs den nya fristående. **Är ingen Verlet markerad** ligger kroppen fristående där den lästes in, vid origo med fötterna på y = 0, eller, om något redan ligger där, åt höger längs x förbi allt på översta nivån som den annars skulle överlappa; statusraden säger hur långt. Överlapp räknas i vyns plan, så att ringen inte heller ser ut att omsluta en Verlet som bara ligger på ett annat djup, i den koordinat som inte syns. Den omslutande Verleten omsluter bara sina egna inre Verlets: dess storlek räknas bara ur de Verlets som har den som Parent, aldrig ur andra Verlets i scenen eller i dess förälder. **Scenens egen ring**, den minsta ringen runt alla Verlets på översta nivån, ritas inte längre i editorn. Den är ingen Verlet i den öppna scenen, utan läggs bara till i filen när scenen sparas (SceneRoot.SaveWithRoot) och tas bort igen när den öppnas. Ritad såg den ut som en Verlet som omslöt Verlets som inte hör ihop, till exempel en fristående Verlet och en importerad kropp. **I editorn hålls en omslutande Verlet alltid så liten som möjligt** (SceneComposites.FitEnclosing): varje gång något har flyttats, när en Verlet dras, ändras i panelen eller egenskapsfönstret, eller efter Iterate, får den den minsta ring som rymmer dess inre Verlets, de som har en constraint inuti mot den, med de innersta först. Ändras dess radie, med Shift + drag eller i egenskapsfönstret, skalas kroppen inuti lika mycket, se nedan, så att ringen fortfarande är så liten som möjligt men kroppen större eller mindre. Test > Rest Pose läser in kroppen i viloställning på samma sätt, och Test > Iterate simulerar den i huvudfönstret. I simuleringen med Test > Iterate:

- **ritas den som en ring**, som alla sammansatta Verlets i editorns vy,
- **följer den kroppen** och får efter varje kollisionsvarv den minsta radie som rymmer kroppen i dess nuvarande ställning,
- **kolliderar den med andra omslutande Verlets som ett klot**: två ringar som överlappar knuffas isär efter sina massor, och var och en tar med sig hela sin kropp. Knuffen flyttar både position och förra position, och bara den del av hastigheten som för kropparna mot varandra tas bort, som en stöt utan studs. Annars skulle en ring som växer när armarna svänger skjuta iväg kropparna. Mot allt annat, till exempel skålen, stöter kroppens leder som vanligt.

### Panelen

Panelen till höger om vyn visar och ändrar egenskaperna för det som är markerat:

- **En markerad Verlet:** radie, massa, färg, om den är fast, och positionen x, y och z. Är flera Verlets markerade visar panelen den senast markerade, och ändringar gäller bara den.
- **En markerad constraint:** typen, som kan ändras, vilka Verlets den gäller och, för fast avstånd, avståndet. Editorn vägrar ändra typen om resultatet inte går ihop, till exempel inuti för en Verlet som är större än den andra.
- **Inget markerat:** radie, massa, färg och fast för nästa nya Verlet. När en Verlet ändras får nästa nya samma egenskaper.

Överst i panelen väljs vyn, och under **Visa constraints** vilka typer av constraints som ritas. Det markerades constraints ritas alltid. En typ med fler än 200 constraints döljs från start, eftersom linjerna annars bara blir ett nystan, till exempel de 4 950 constraints för utanför i en öppnad scen med 100 Verlets i en skål.

### Egenskapsfönstret

Längst till höger, till höger om panelen, finns överst ett egenskapsfönster, en PropertyGrid, som visar och ändrar egenskaperna för det som är markerat, grupperade i kategorier och med en kort förklaring under:

- **En markerad Verlet:** id, som inte kan ändras eftersom constraints pekar på det, radie, massa, färg, om den är fast, och positionen x, y och z. En radie eller massa som inte är större än 0 avvisas, och fönstret visar varför och återställer värdet.
- **Flera markerade Verlets** (med Ctrl-klick eller Select All): fönstret visar dem alla på en gång, och en ändring gäller alla markerade, till exempel samma färg eller massa på en gång. Värden som skiljer sig mellan dem visas tomma.
- **Flera markerade constraints:** fönstret visar dem tillsammans på samma sätt, så att till exempel ett ändrat avstånd gäller alla markerade constraints för fast avstånd. Är även constraints av andra typer markerade hoppas de över, i stället för att ändringen avvisas för alla; en ensam markerad constraint för inuti eller utanför avvisar fortfarande ett avstånd.
- **Både Verlets och constraints markerade:** de har inga egenskaper gemensamt, så fönstret är tomt.
- **En markerad constraint:** typen, A och B, som inte kan ändras, och avståndet, som bara kan ändras för fast avstånd. Typen kan ändras med samma kontroller som i panelen, så att till exempel inuti för en Verlet som inte får plats avvisas.
- **Inget markerat:** fönstret är tomt. Egenskaperna för nästa nya Verlet finns bara i panelen.

En ändring i egenskapsfönstret ritar om vyn, visar samma värden i panelen och markerar scenen som ändrad. Egenskapsfönstret följer i sin tur med när en Verlet dras eller ändras i panelen. Klasserna som egenskapsfönstret visar, VerletProperties och ConstraintProperties, finns i VerletEditor och skriver direkt till scenens Verlets och constraints, så att VerletCore inte behöver veta något om egenskapsfönstret.

### Verlet-trädet

Under egenskapsfönstret, i samma kolumn och med en flyttbar avdelare emellan (en SplitContainer), finns ett träd, en TreeView, som visar Verlet-hierarkin i scenen (EditorForm.VerletTree.cs). Verlets på översta nivån, de utan förälder, ligger överst, och de inre Verlets i en sammansatt Verlet, de som har den som Parent, är dess undernoder, i ordning efter id. Varje nod visar ledens namn och id, till exempel "lfemur (12)", för en Verlet som är en led i en kropps rörelse, annars "Verlet" och id; en omslutande Verlet har också ordet "omslutande". En Verlet vars förälder inte finns i scenen läggs på översta nivån.

**Alla constraints** visas också i trädet, med typnamnet som i egenskapsfönstret och de Verlets de gäller, till exempel "Distance: lfemur (6) – ltibia (9)", "Inside: Verlet 33 i Verlet 1", "Angle: lhumerus (20) – lradius (23) – lwrist (25)" och "Motion: 07_01.amc". En constraint ligger under den Verlet den hör till (EditorForm.OwnerOf): en rörelse under kroppens omslutande Verlet (A), först, före lederna; en constraint inuti under den yttre Verleten (B); och andra under den närmaste Verlet som rymmer alla Verlets de gäller, i hierarkin av föräldrar, så att benen och vinklarna i en kropp ligger under dess omslutande Verlet. En constraint mellan Verlets utan gemensam förälder ligger på översta nivån. Constraints står efter Verletarna under samma nod, i scenens ordning, i grått, och rörelsen i turkos.

- **Klick på en nod** markerar dess Verlet eller constraint i bilden, och bara den, även en inre Verlet i en sammansatt Verlet och en constraint inuti den, till exempel ett ben eller en vinkel i en kropp, som inte kan klickas på i bilden. Egenskapsfönstret visar då dess egenskaper. Pil upp och ner i trädet gör detsamma.
- **Det som markeras i bilden** markeras i trädet: den senast markerade Verleten eller constrainten blir trädets markerade nod, dess föräldrar fälls ut och trädet rullas så att den syns. Är flera markerade får de andra en ljusblå bakgrund.
- **Trädet byggs om** när en Verlet eller constraint läggs till, tas bort eller flyttas till en annan förälder, till exempel vid Import Motion, Duplicate, Delete och Open, och när ledernas namn blir kända. Utfällda noder förblir utfällda och trädet står kvar där det var rullat. När en Verlet bara flyttas i bilden ändras inte hierarkin, och trädet byggs inte om. En ny eller öppnad scen visas med översta nivån utfälld.

### Menyer

Menyraden är på engelska och har bland annat de här menyerna:

- **File:** New Empty Scene (Ctrl+N), Open… (Ctrl+O), Save (Ctrl+S), Save As… (Ctrl+Shift+S), Import Motion… (F5) och Exit. Open byter editorns scen helt och avslutar ett test i huvudfönstret, och New Empty Scene gör detsamma. En fil som sparades innan File > Import Motion lade kroppen i en omslutande Verlet, före 15 december, till exempel scen.json och Human.json i MotionData, har kroppens leder lösa på översta nivån; ringen som omslöt dem i filen är scenens egen ring, som tas bort när filen öppnas. Då lägger Open lederna, de Verlets som rörelsens leder i fältet "motion" pekar på, i en ny omslutande Verlet, som vid Import Motion (EditorForm.AddMissingEnclosing). Det görs bara när alla finns och ingen redan ligger i en annan Verlet. Statusraden säger det, och scenen räknas som ändrad, så att den nya Verleten kan sparas. Fältet "tests" med sparade testfönster i filer från äldre versioner läses inte längre och skrivs inte när scenen sparas; VerletSimulation och VerletCore hoppar över det. Import Motion väljer en rörelse (amc), till exempel ur CMU-databasen i MotionData. Skelettet (asf) hittas automatiskt i samma mapp: det med samma namn, annars det som heter som namnets början fram till första understrecket, som 07.asf för 07_01.amc, annars det enda i mappen. Bara om inget hittas frågas efter det. Import Motion lägger till skelettet i scenen som Verlets och constraints, i första bildrutans ställning och i en omslutande Verlet, se ovan, som markeras; rörelsen blir en rörelse-constraint på kroppens omslutande Verlet, se Rörelsen som constraint nedan, och sparas med scenen. Editorn frågar om osparade ändringar ska sparas.
- **Verlet:**
  - **Add** (Ctrl+B): nästa klick i vyn placerar en ny Verlet där man klickar, med egenskaperna från panelen, och markerar den. Den koordinat som inte syns i vyn tas från Verleten man klickar på eller inuti, till exempel skålen, så att den nya hamnar i den; annars från den markerade Verleten, annars 0. Esc avbryter.
  - **Remove** tar bort de markerade Verlets, var och en tillsammans med alla constraints den ingår i. Markerade constraints som inte gäller dem är kvar. Den går bara att välja när en Verlet är markerad.
  - **Duplicate** (Ctrl+D) gör en kopia av varje markerad Verlet, med nytt id och samma radie, massa, färg och fasthet. Kopiorna flyttas åt sidan i vyns plan med den största radien bland dem, så att de syns bredvid originalen, och den koordinat som inte syns behålls. Kopiorna får också originalens constraints:
    - en constraint mellan två markerade Verlets kopieras mellan kopiorna,
    - en constraint mot en Verlet som inte är markerad kopieras mot samma Verlet, så att en kopia av en boll i skålen också hålls i skålen,
    - en kopia av en Verlet som har constraints för utanför får dessutom en constraint för utanför mot sitt original, så att de inte går igenom varandra.

    Kopiorna blir markerade, så att de kan dras på plats direkt, och statusraden säger hur många Verlets och constraints som kopierades. Duplicate går bara att välja när minst en Verlet är markerad.
  - **Select All** (Ctrl+A i vyn) markerar alla Verlets i scenen.
  - **Deselect All** avmarkerar alla Verlets. Markerade constraints förblir markerade, och panelen visar då en av dem. Den går bara att välja när en Verlet är markerad.
  - **Import…** (Ctrl+Shift+I) öppnar en sparad scenfil och lägger till allt i den som en enda **sammansatt Verlet** i den öppna scenen, utan att ta bort något som redan finns. Så kan till exempel en skål med bollar som sparats för sig läggas in i en annan scen. De importerade Verlets och constraints får nya id efter scenens största, så att de inte krockar, och positioner, radie, massa, färg och fasthet behålls. Äldre filversioner görs om som när de öppnas. Den sammansatta Verleten blir markerad efteråt, så att den kan dras på plats direkt, och statusraden säger vad den består av och från vilken fil. Vyn zoomar ut om den hamnar utanför. Går filen inte att läsa visas ett meddelande och scenen lämnas orörd. Se Sammansatta Verlets ovan.
- **Constraint:**
  - **Add** har en undermeny där typen väljs: Fixed Distance, Inside eller Outside. Sedan klickar användaren på Verlets i vyn; ett klick inuti en behållare väljer behållaren. Den första Verleten får en ring i typens färg medan constraints läggs till. Add går bara att välja när scenen har minst två Verlets.
    - **Fixed Distance** använder markeringen om minst två Verlets är markerade: då läggs en constraint för fast avstånd till direkt mellan varje par av markerade Verlets, så att tre markerade Verlets ger tre constraints och tre röda streck. Ett par som redan har en constraint för fast avstånd hoppas över, och statusraden säger hur många som lades till och hoppades över. Markeringen behålls, så att de nya strecken syns även om fast avstånd är dolt under Visa constraints. Är färre än två Verlets markerade klickar man i stället på den första och sedan på den andra Verleten, och då är det klart; constrainten blir då markerad, och Esc avbryter. I båda fallen får constrainten det avstånd Verlets har när den skapas.
    - **Inside** gäller en yttre Verlet och hur många andra som helst, och beror inte på i vilken ordning Verlets markeras eller klickas: editorn tar själv reda på vilken Verlet som **helt omsluter** den andra och gör den till den yttre. Att den omsluter mäts i 3D: avståndet mellan mittpunkterna plus den inres radie får inte vara större än den yttres radie. Omsluter ingen av dem den andra, till exempel för att de skär varandra eller ligger utanför varandra, skapas ingen constraint, och ett felmeddelande visas i en dialogruta och i statusraden. En Verlet som ligger utanför en annan kan alltså inte få en constraint inuti den; den måste först flyttas in.
      - **Med minst två markerade Verlets** läggs constraints till direkt: den markerade Verlet som omsluter alla de andra är den yttre, och var och en av de andra får en constraint inuti den. Till exempel ger en stor Verlet och en sammansatt Verlet inuti den en constraint, vilken av dem som än markerades först. Omsluter ingen av de markerade alla de andra skapas inget.
      - **Med färre än två markerade** klickar man i stället på en Verlet och sedan på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. För varje par avgör editorn vilken som är den yttre. Ett par där ingen omsluter den andra ger felmeddelandet, och man kan fortsätta klicka. Man avslutar med Esc eller Enter, och statusraden säger hur många det blev.
    - **Outside** gäller också en yttre Verlet och hur många andra som helst, men här är ordningen kvar. Med minst två markerade Verlets får var och en en constraint utanför den som markerades först. Annars är den Verlet som klickas först den yttre, och varje Verlet som klickas sedan får en egen constraint mot den, så att de inte överlappar. Man fortsätter klicka tills man avslutar med Esc eller Enter. Medan man klickar ritas den första Verletens constraints av typen även om typen är dold under Visa constraints, så att man ser vilka Verlets som redan är klickade.
  - **Remove** tar bort de markerade constraints, men inga Verlets. Den går bara att välja när en constraint är markerad.
  - **Select All** (Ctrl+Skift+A i vyn) markerar alla constraints i scenen.
  - **Deselect All** avmarkerar alla constraints. Markerade Verlets förblir markerade. Den går bara att välja när en constraint är markerad.
  - **Iterate** (Ctrl+I) flyttar Verlets upprepade gånger tills alla constraints är uppfyllda, eller tills 1 000 varv är nådda. Varje varv löser alla constraints en gång med samma constraint-klasser som simuleringen, men utan gravitation och utan rörelse mellan varven, så att det bara är constraints som flyttar något. En constraint räknas som uppfylld när den stämmer på 0,1 mm när. Fasta Verlets flyttas aldrig, eftersom deras inversa massa är 0. När det är klart skrivs de nya positionerna in i scenen, och vyn, panelen och egenskapsfönstret ritas om. Statusraden säger hur många varv det tog och hur många Verlets som flyttades, eller, om gränsen nåddes, vilken constraint som har störst fel och hur stort det är, till exempel ett fast avstånd mellan två fasta Verlets som inte stämmer. Iterate går bara att välja när scenen har constraints.
- **Test:**
  - **Det finns inga separata testfönster.** Test > Iterate, Step och Reset View simulerar editorns scen direkt i huvudfönstret (EditorForm.SceneTest.cs). Scenfiler med sparade testfönster, fältet "tests" från äldre versioner, öppnas som vanligt, men testerna läses inte in.
  - **Iterate** (F6) simulerar scenen med gravitation, scenens constraints och kollisionerna från TestCollisions; fästa (pinned) Verlets står still. Simuleringen byggs ur scenen med SceneBuilder första gången, och på nytt om scenen har ändrats sedan dess; annars fortsätter den där den stannade, med Verletarnas hastigheter kvar. En timer stegar den, högst 1/30 s per steg, och efter varje steg får editorns Verlets simuleringens positioner och radier, så att scenen rör sig i vyn. De omslutande Verlets följer sina inre, vyn zoomar ut om något hamnar utanför, egenskapsfönstret följer med ungefär tio gånger per sekund, och scenen räknas som ändrad. Går simuleringen redan gör Iterate ingenting.
  - **När Iterate startar sparas hela scenens läge**: scenen som JSON, med alla Verlets, deras positioner, radier och övriga egenskaper, och alla constraints; simuleringens tillstånd, med varje Verlets position, förra position och hastighet och tiden; om scenen var ändrad; och vyns zoom och mitt.
  - **Reset View** (F7) stoppar simuleringen och ställer tillbaka exakt det sparade läget: Verlets och constraints som har lagts till, tagits bort eller ändrats efteråt blir som de var, simuleringen får tillbaka hastigheterna och tiden, så att nästa Iterate fortsätter precis därifrån, titeln får tillbaka om scenen var ändrad, och vyn ställs som den var. Markeringen tas bort, eftersom scenens Verlets byts ut mot de sparade. En scen som sparas före Iterate och efter Reset View blir byte för byte samma fil. Finns inget sparat läge säger statusraden det.
  - **Step** (F9) är ett kryssval som håller simuleringen stilla. Medan det är aktivt tar Iterate ett steg på 1/60 s i taget; läget sparas vid det första steget, så att Reset View går tillbaka till före stegen. Gick simuleringen när Step slogs på går den igen när Step stängs av.
  - **Ändras scenen** under testet, med ett drag, Shift + drag, en ny Verlet eller constraint, Import, Iterate under Constraint, panelen eller egenskapsfönstret, stannar simuleringen, och nästa Iterate bygger om den från scenen som den är då och sparar läget på nytt. Ett klick som inte flyttar något stoppar den inte. Save under testet sparar Verletarna där de är just då. File > New Empty Scene och Open avslutar testet och glömmer det sparade läget.
  - **Rest Pose…** läser in kroppen i skelettets (asf) viloställning, där alla vinklar är noll, i huvudfönstret, som File > Import Motion men utan rörelse: i en ny omslutande Verlet, inuti den markerade Verleten om en är markerad, så att det syns om skelettet i sig står rakt. Kroppen får en egen rörelse-constraint med viloställningen, som Iterate drar den mot.
  - **Dragningen mot rörelsen.** Utan hjälp faller en kropp ihop under gravitationen, eftersom ben, stag och vinklar inte håller den upprätt. Iterate bygger därför varje rörelse-constraint i scenen till en MotionConstraint (TestScene.AddMotionConstraints), som i de tidigare testfönstren: varje led dras mjukt mot sin plats i rörelsefilens aktuella bildruta, räknat från rot-Verleten, och kroppen flyttas framåt längs filens väg. Varje kropp har sin egen rörelse, med sin skala, styrka och dämpning, och alla sparas med scenen. En rörelse vars rot har tagits bort får ingen. Menyvalet Motion Strength… finns inte längre; styrkan ställs i egenskapsfönstret när rörelsen är markerad, se nedan.
  - **En fäst (pinned) Verlet är en fast behållare.** En Verlet som är fäst i scenen och har en kropp inuti sig, till exempel en stor Verlet som kroppen importerades i, följer inte kroppen i testet. Kroppens Inside-constraint mot den behålls därför, och gäller var och en av kroppens leder, som mot skålen i de tidigare testfönstren (TestCollisions.Install). Förut togs den bort, som för en sammansatt Verlets rörliga ring, och kroppen föll rakt igenom den fästa Verleten. En Verlet som inte är fäst följer fortfarande sina inre.
  - Lock Root, Previous och Next, testfönstrets 3D-kamera och skålen som testfönstret lade till finns inte längre.

Två Verlets kan ha flera constraints, men inte två av samma typ. Inuti och utanför kan inte gälla samtidigt: att lägga till inuti tar bort en constraint för utanför mellan samma Verlets, och editorn vägrar lägga till utanför där det redan finns inuti. För Inside måste den yttre helt omsluta den andra. Ett klick som inte går, till exempel på en Verlet som redan har samma constraint mot den yttre, hoppas över med ett meddelande i statusraden, och man kan fortsätta klicka.

### Rörelsen som constraint

Allt som har med rörelsefilen att göra ligger i en egen constraint-typ, **Motion** (SceneConstraintType.Motion), kopplad till kroppens omslutande Verlet. Varje kropp har en egen, och den sparas med scenen; scenfilen har inte längre något fält "motion" på översta nivån.

- **Vad den håller:** A är kroppens omslutande Verlet och B dess rot-Verlet. Fältet `motion` är rörelsedatan, skelettet och alla bildrutor som en SceneMotion, utan skala och leder; den ändras inte efter importen. `joints` säger vilken Verlet varje led är, efter ledens namn. `scale` är meter i scenen per längdenhet i rörelsefilen, `strength` är styrkan på dragningen (andel av avståndet per delsteg, 0,05 från början) och `damping` dämpningen per sekund (0 från början). Bildrutorna skrivs en per rad: Scene.Save lägger listor med bara tal på en rad.
- **Verlet och Constraint är oförändrade.** Fälten ligger i SceneConstraint, som fälten för vinklar. SceneBuilder bygger en rörelse som en SceneOnlyConstraint, som inte gör något, så att simuleringens constraints ligger i samma ordning som scenens; Constraint > Iterate och TestCollisions hoppar över den. I Test > Iterate bygger TestScene.AddMotionConstraints varje rörelse till en MotionConstraint (VerletMotionCore, tidigare MotionDrive), med rörelsens skala, styrka och dämpning, och en KeepInPlane när rörelsen ligger i planet.
- **Dämpningen** verkar bara på skakningar inne i kroppen. En gång per delsteg räknas kroppens gemensamma förflyttning, massviktad över roten och lederna, och varje Verlets förflyttning i förhållande till den krymps med exp(−dämpning · delstegets längd). Den gemensamma rörelsen dämpas inte: att kroppen går, faller och studsar som helhet. Inget annat i scenen påverkas. Tidigare bromsades varje Verlets hela hastighet, så kroppen fastnade i luften vid höga värden. **Vad värdet betyder:** dämpningen D, i 1/s, är hur snabbt hastigheten i förhållande till kroppen försvinner: efter t sekunder är exp(−D · t) kvar, så D = 1 tar bort 63 % per sekund och D = 3 tar bort 95 %. **Mätt på walk.json** på plant golv, där fallet är detsamma vid alla värden. Kroppens inre rörelseenergi, i förhållande till den gemensamma hastigheten, är i medel 23 J/kg utan dämpning, 22,7 vid 3, 22,1 vid 10 och 21,5 vid 30. Den högsta inom 2 s är 75, 71, 67 och 63 J/kg. Det mesta av ledernas fart är alltså själva gången, som dragningen mot filen skapar i varje delsteg, och den dämpas inte bort. **Rimligt intervall:** 0–10. 0 dämpar inte, 3–10 lugnar darrningar i lederna, och högre gör lite mer. **Styrkan och dämpningen läses i varje delsteg** från rörelsen i scenen (MotionConstraint.Settings), inte bara när simuleringen byggs. En ändring i egenskapsfönstret gäller därför direkt i ett test som går, även efter Reset View. Egenskapsfönstret uppdateras inte medan man skriver i det under ett test, så att det som skrivs inte kastas innan det har satts.
- **Varför studsandet växte:** vid varje nytt varv flyttas lederna direkt till det nya varvets ställning. Lederna släpar efter sina mål, så den hoppade ställningen passar inte helt med benen och vinklarna. De andra constraints drog lederna tillbaka upp till en decimeter, och eftersom de bara flyttar positionen blev det en hastighet: i walk.json upp till 90 m/s för höftleden under ett delsteg. Det gav en topp i inre rörelseenergi på cirka 500 J/kg vid varje varvbyte, i stället för cirka 70, och en knuff på hela kroppen, mest uppåt. Därför växte studsen för varje varv, och i den fästa Verleten med radien 15 sköts kroppen till slut iväg med 58 m/s efter 40 s. Nu läggs en constraint sist i simuleringen (MotionConstraint.CreateSettle, som TestScene lägger till). Efter det sista varvet i delsteget där hoppet gjordes ger den varje led tillbaka den hastighet den hade före hoppet, och rättar alla kroppens Verlets lika mycket så att kroppens rörelsemängd är oförändrad. Varvbytet syns inte längre i energin, toppen är högst 75 J/kg, och kroppen skjuts inte iväg. Det som är kvar är att kroppen klättrar en bit upp i en liten skål. Den flyttas längs filens väg oavsett väggen, och en 9 m lång gubbe som går 8 m/s i en skål med radien 15 når väggarna på några sekunder.
- **I trädet** ligger rörelsen som en nod, "Motion: 07_01.amc", först under kroppens omslutande Verlet. Ett klick på den, eller ett **Alt-klick på kroppen i bilden**, markerar rörelsen, och egenskapsfönstret (MotionConstraintProperties) visar rörelsefilen, skelettet, källan, antalet bildrutor och leder, bildfrekvensen och vridningen runt Y, som inte kan ändras, och **Skalfaktor**, **Styrka (%)** och **Dämpning (1/s)**, som kan ändras. En ny skalfaktor skalar hela kroppen lika mycket, den omslutande Verleten och allt inuti den, så att kroppen och målen har samma storlek. En ny styrka eller dämpning gäller direkt i ett pågående test, som inte stannar. Ledernas namn i trädet tas från rörelsernas `joints`. En rörelse kan inte bytas till en annan typ, eller tvärtom, och tas bort med Delete.
- **Äldre filer:** en fil med rörelsen i fältet "motion" öppnas som förut, vriden till x-led och med en omslutande Verlet om det behövs, och rörelsen blir sedan en rörelse-constraint. Statusraden säger det, och scenen räknas som ändrad. VerletMotion läser rörelsen ur den första rörelse-constrainten, eller ur fältet "motion" i en äldre fil (SceneMotion.ReadFrom).

### Hur constraints ritas

Constraints ritas ovanpå Verlets, med en färg och en streckning för varje typ, så att typerna går att skilja åt även utan att se färgerna:

- **Fast avstånd:** röd, heldragen linje mellan mittpunkterna.
- **Inuti:** cyan (0, 255, 255), streckat streck från den inre Verletens mittpunkt till den yttre Verletens mittpunkt, inte till ytterkanten. Strecket ritas alltid, inte bara när något är markerat, och ingen extra ring ritas runt den inre Verleten; bara strecket visar constrainten. Många Verlets i samma behållare ger därför en stjärna av streck mot dess mitt, till exempel 100 streck i en skål med 100 bollar; vill man slippa dem kan inuti döljas under Visa constraints. En markerad constraint för inuti får sin guldkant längs strecket. Constrainten för inuti mellan en sammansatt Verlet och dess egna inre ritas inte, eftersom den sammansattas ring redan visar den.
- **Utanför:** orange, prickad linje mellan mittpunkterna.

En förklaring av färgerna står i editorns övre vänstra hörn, med "(dold)" efter typer som inte visas. I editorn gäller i stället det fasta färgschemat, se Färgschemat i editorn ovan: en markerad constraint ritas gul. Linjernas bredd följer skärmens DPI, så att de syns lika bra vid hög skalning. Färgerna finns i ConstraintStyle i VerletCore, så att editorn och simuleringen använder samma.

## Integration

Simuleringen använder positions-Verlet i 3D. Hastigheten lagras inte separat, utan är skillnaden mellan nuvarande och förra positionen. I varje delsteg flyttas varje rörlig Verlet lika långt som i förra delsteget plus gravitationens bidrag, och sedan löses alla constraints genom att flytta positioner. Varje bildruta har 8 delsteg, och i varje delsteg löses alla constraints 10 varv, så att kroppens leder och stag hinner hålla ihop. Om tidssteget ändras mellan bildrutor skalas förflyttningen så att hastigheten behålls. Varje Verlets förra position är från start densamma som dess position, så att allt startar stillastående. Verletens hastighet räknas fram efter varje delsteg, men bara som information: att sätta den ändrar inte rörelsen.

## Kamera och mus

Simuleringen ritas med perspektiv från en kamera som från start tittar snett ovanifrån på mitten av scenen. Kameran riktas mot mitten av alla Verlets, och avståndet och zoomen anpassas efter en sfär som rymmer dem.

- **Musdrag med vänster knapp** vrider kameran runt scenen. Med **Shift** nedtryckt när knappen trycks vrids inte kameran; i stället skickas strålarna genom muspekarens förra och nya läge vidare med händelsen ShiftDragged, som VerletMotion använder för att flytta en kropp; editorns huvudfönster har inga testfönster längre.
- **Scrollhjulet** zoomar in och ut.
- **Ett klick på en rörlig Verlet**, utan att dra, ger den en kraftig hastighet rakt uppåt. Vilken Verlet som träffas avgörs genom att följa en stråle från kameran genom muspekaren; den närmaste som strålen träffar får hastighetsspiken. Fasta Verlets och behållare räknas inte, så att ett klick genom skålen träffar Verlets inuti den. Det görs genom att flytta Verletens förra position nedåt, så att skillnaden mot nuvarande position blir en hastighet uppåt. Tidigare hastighet ersätts.

Klickstyrkan är en inställning i statuspanelen, "Klickstyrka uppåt (m/s)", från 0 till 500 m/s i steg om 5 och 80 m/s från start. Den sparas inte mellan körningar.

## Uppdelning

Fysiken och ritningen är skilda åt:

- **Simulation** sköter fysiken: gravitation, rörelse, constraints, att skjuta upp en Verlet och att hitta vilken Verlet en stråle träffar. Den vet ingenting om ritning.
- **Camera** beskriver kameran: var den står, vart den tittar, perspektivprojektion till skärmen och strålen från kameran genom en punkt på skärmen.
- **SimulationView** är en egen UserControl som bara ritar simuleringen och tar emot musen för kameran. Den är dubbelbuffrad så att ritningen blir mjuk och utan flimmer. Vid ett klick utan drag skickar den strålen genom muspekaren vidare till FormVerletSimulation.
- **FormVerletSimulation** innehåller SimulationView med Dock Fill. FormVerletSimulation laddar en scen med SceneBuilder, skapar en ny Simulation för den och ställer in kameran efter scenens storlek. Den kör timern som stegar fysiken och ber SimulationView rita om. Fönstret startar maximerat, och titeln visar vilken scen som körs. FormVerletSimulation tar emot strålen från ett klick och låter Simulation ta reda på vilken Verlet den träffar.
- **Statuspanelen** ligger i FormVerletSimulation, dockad överst ovanför SimulationView. Den visar hur lång tid varje fysiksteg tar att beräkna i millisekunder, mätt med Stopwatch runt anropet till Simulation, så att ritningen inte räknas med. Den visar också ett medelvärde över den senaste sekunden och hur många steg det var under den sekunden. Texten är dubbelbuffrad och uppdateras högst fyra gånger per sekund, så att den inte flimrar. Fysiktiden ligger till vänster. Till höger finns knapparna "Öppna scen…" och "Standardscen" och inställningen för klickstyrkan, alla med den bredd de behöver.

En scenfil kan också ges som första argument på kommandoraden när simuleringen startas.

## Ritning

SimulationView ritar enligt följande:

- **Behållare**, alltså Verlets som andra ska vara inuti, ritas som genomskinliga trådnät med breddgrader och längdgrader. Den bakre halvan ritas före de andra Verlets och den främre halvan efter, så att det som är inuti syns.
- **Övriga Verlets** sorteras bakifrån och fram och ritas som skuggade klot, med en enkel ljuskälla snett uppifrån, från vänster och framifrån, så att de ser runda ut. Varje klot har en ljus punkt mot ljuskällan och mörknar mot kanten. Klotet ritas en gång för varje färg och storlek i pixlar och återanvänds sedan, och ritas om när kameran vridits så att ljuspunkten flyttat sig.
- **Constraints för fast avstånd** ritas sist, som röda linjer mellan mittpunkterna, så att de syns genom kloten. Linjernas bredd följer skärmens DPI. Constraints för inuti syns redan som trådnät, och utanför är bara kollisioner, så de ritas inte; i standardscenen skulle de 4 950 linjerna för utanför dölja allt.

## Teknik och första test

Projektet började i 2D med C# och Windows Forms och är nu tredimensionellt, fortfarande i Windows Forms med egen perspektivritning, och har fått en generell editor för scener och ett gemensamt klassbibliotek. Första testet är 100 Verlets som ska kollidera nere i botten av en stor, fast Verlet, vilket är standardscenen.
