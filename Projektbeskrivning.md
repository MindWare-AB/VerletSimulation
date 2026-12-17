# Projektbeskrivning

Det här är Verlet-simuleringen i 3D med en generell editor för scener. 2D-versionen är fryst som v1.0 och 3D-versionen utan editor som v2.0.

## Projekt

Solution-filen Verlet.slnx innehåller fem projekt, alla i C# och .NET 10:

- **VerletCore** är ett klassbibliotek med det som båda programmen använder: Verlet, Constraint och dess varianter, scenerna (Scene, SceneVerlet, SceneConstraint och SceneBuilder) och ConstraintStyle med färgerna som constraints ritas med.
- **VerletSimulation** är simuleringen i Windows Forms. Den kör standardscenen eller en scen från en fil.
- **VerletEditor** är en editor i Windows Forms där man bygger scener av Verlets och constraints och sparar dem som JSON-filer.
- **VerletMotionCore** är ett klassbibliotek med det som VerletEditors testfönster och VerletMotion delar: rörelserna (SceneMotion och skelettet, som läses ur asf- och amc-filer eller ur fältet "motion" i en scenfil), MotionBody, som bygger en kropp ur en rörelse, TestScene, med skålen och kroppen i sin omslutande Verlet på skålens botten, lyftet in i skålen, dragningen mot rörelsen, kameran mot skålens botten och flytten med Shift + drag, MotionDrive, TestCollisions och SceneRoot. Det refererar VerletCore och VerletSimulation.
- **VerletMotion** är ett nytt program i Windows Forms. Fönstret, Form1, är 1600 × 900 pixlar, fyra gånger mallens 800 × 450, och skalas med skärmens DPI genom AutoScaleDimensions, som VerletEditor. Blir det då större än skärmen krymps det så att det får plats på arbetsytan, utan aktivitetsfältet, och centreras där. Överst finns en menyrad med menyn File: New (Ctrl+N), som tar bort alla kroppar så att bara skålen är kvar, Open… (Ctrl+O) och Save (Ctrl+S), som sparar och öppnar scenen, och Exit, som stänger programmet, och bredvid den menyn Ball med Add, Iterate och Stop. Fönstret visar en skål som i VerletEditors testfönster, med samma storlek och utseende: en tung Verlet med radien 32 meter och mitten i (0, 32, 0), så att botten ligger vid y = 0. Den ritas som trådnät av VerletSimulations SimulationView, och kameran står som testfönstrets startvy rakt från sidan, med z åt höger, y uppåt och synfältet 0,2 grader, så att hela skålen syns. Skålen och kropparna är en scen, som simuleringen byggs ur med SceneBuilder. Projektet refererar VerletCore, VerletSimulation och VerletMotionCore. I VerletMotion heter en inläst kropp Ball, i menyn Ball och i typen Form1.Ball i Ball.cs, så att namnet Body är ledigt; Form1.Ball skuggar VerletCores klass Ball inuti Form1. Namn från VerletMotionCore, som MotionBody och TestScene.AddBodyAsComposite, är oförändrade.
  - **Ball > Add** öppnar en fildialog som startar i MotionData, som letas efter uppåt från programmets mapp som i VerletEditor, och visar JSON-filer. Kroppen byggs ur rörelsen i den valda scenfilen, till exempel walk.json eller Human.json, med MotionBody, precis som i editorns testfönster; en fil utan rörelse ger ett meddelande. Kroppens Verlets i filen och testfönstrens tillstånd används inte. Kroppen läggs i skålen med TestScene.AddBodyAsComposite, som i editorn: i en omslutande Verlet, med den lägsta leden vid skålens botten, och åt sidan längs z om det redan står en kropp där. Simuleringen byggs om, med kollisionerna i TestCollisions, där den omslutande Verleten bara är en förkontroll och det är lederna som stöter i varandra (se nedan), och en MotionDrive för varje kropp, med rörelsens standardstyrka. Verlets som redan fanns behåller sina positioner och hastigheter, och tiden behålls. De omslutande Verlets ritas som ringar och benen som röda streck. Kameran riktas sedan mot den nya kroppen i samma sidvy, så att kroppen fyller 80 % av fönstrets höjd, eller bredd om den tar slut först.
  - **Ball > Iterate** (F6) gör samma sak som Test > Iterate Body i editorn: kroppar som inte har startats lyfts in i skålen med TestScene.LiftIntoBowl, kameran riktas mot skålens botten, där kroppen står, så att den senast tillagda kroppen tar upp halva fönstrets höjd, och simuleringen startar. Den stegas som i VerletSimulations fönster, var 15:e millisekund med högst 1/30 s per steg, med 8 delsteg och 10 varv. Kroppen dras mot sin rörelse och går i skålen. Går simuleringen redan händer ingenting. Ball > Stop stoppar den. Varken Lock Root, Step, Reset View eller vinklarna finns här.
  - **Ball > Stop** (F7) stoppar simuleringen, så att alla rörelser stannar där de är. Ball > Iterate startar den igen, och kropparna fortsätter som de var, i samma bildruta och lika snabba.
  - **Shift + musdrag med vänster knapp** flyttar en kropp, som i editorns testfönster, med TestScene.DragInViewPlane: alla dess leder och dess omslutande Verlet flyttas lika mycket, i sidled och höjdled på skärmen, i det lodräta plan genom kroppens mitt som är vänt mot kameran, och kroppen behåller sin fart. Kroppen som flyttas är den vars omslutande Verlet muspekaren är över när draget börjar, annars den vars omslutande Verlet är närmast muspekaren. Det går både när simuleringen står still och när den går, och en kropp som flyttas innan Iterate lyfts in i skålen från där den står.
  - **File > New** tar bort alla kroppar, med sina leder, omslutande Verlets och constraints, så att bara skålen är kvar. Simuleringen stoppas och börjar om från tiden 0 med samma gravitation, delsteg och constraint-varv, kameran visar startvyn med hela skålen, och nästa Save föreslår ingen fil.
  - **File > Save** sparar skålen och alla kroppar i en JSON-fil som väljs i en fildialog, med "format": "VerletMotion" och "version": 2 överst. Bollarna ligger i fältet "balls"; i version 1, innan Body bytte namn till Ball, hette det "bodies", och File > Open läser båda. Filen har scenen med skålen och kropparna i VerletCores scenformat, skålens id, och för varje kropp filen den lades till från, vilken Verlet i scenen varje led är, id för dess omslutande Verlet, rörelsen med skelettet och alla bildrutor, och om den har startats. Som upplysning, när filen läses av en människa, har varje kropp också rotens position, riktningen i grader från z-axeln mot x-axeln (vinkelrätt mot linjen mellan höfterna, som i editorns sparade testfönster), aktuell bildruta och aktuellt varv, båda räknade från 1. Sist kommer simuleringens tid, senaste delstegets längd, gravitationen, delsteg, constraint-varv, om simuleringen gick, varje Verlets position, förra position, hastighet och tyngd, och kameran. Talvektorer och bildrutor skrivs på en rad var, med tal som läses tillbaka exakt. Typerna ligger i VerletMotion/Saved: SavedScene, SavedBall, SavedVerlet, SavedCamera, SavedSceneFile och SavedArrayConverter.
  - **File > Open** läser en fil som File > Save har sparat och återskapar exakt samma scen: simuleringen stoppas, kropparna som finns tas bort, scenen byggs om och varje Verlet ställs där den var, lika snabb, med samma tid. Kropparnas bildruta och varv följer av tiden, eftersom MotionDrive räknar dem ur simuleringens tid, så de blir desamma. Kroppar som inte hade startats lyfts in i skålen när Ball > Iterate startar, och simuleringen startar om den gick. Kameran ställs inte som den sparades, utan i sidvyn med skålens mitt mitt i fönstret i sidled och kropparna mitt i höjdled, och zoomas så att alla kroppar med sina omslutande Verlets ryms i fönstret, högst 90 % av höjden eller bredden; eftersom skålen står i mitten räknas bredden från skålens mitt till den kropp som är längst bort. Utan kroppar blir det startvyn med hela skålen. Den sparade kameran finns kvar i filen men används inte. Att öppna en fil och spara den igen ger samma fil. En fil som inte är en VerletMotion-fil, till exempel en scenfil från editorn, eller som inte stämmer med sin scen, ger ett felmeddelande och ändrar ingenting.

Varje projekt ligger i en egen mapp bredvid solution-filen, och mappen MotionData med rörelsefilerna ligger också där. Editorn hittar MotionData genom att leta uppåt från sin programmapp, så den hittas oavsett vad solution-mappen heter.

## Mappstruktur

```
Verlet.slnx
Projektbeskrivning.md
MotionData/                  07.asf, 07_01.amc, Human.json, walk.json
VerletCore/
    VerletCore.csproj
    BodyAxis.cs, BuiltScene.cs, ColorJsonConverter.cs, TwistGeometry.cs
    Constraint/              Constraint.cs, AngleConstraint.cs, DistanceConstraint.cs,
                             InsideConstraint.cs, OutsideConstraint.cs, ConstraintStyle.cs
    Scene/                   Scene.cs, LegacyItem.cs, LegacyScene.cs, VersionOnly.cs,
                             SceneBuilder.cs, SceneConstraint.cs, SceneConstraintType.cs,
                             SceneTwist.cs, SceneVerlet.cs, SceneBodies.cs, SceneBodyKind.cs,
                             SceneTree.cs
    Verlet/                  Verlet.cs, Ball.cs, Body.cs, InnerBody.cs, OuterBody.cs
    EnclosingSphere/         EnclosingSphere.cs, Sphere.cs
VerletSimulation/
    VerletSimulation.csproj
    BufferedLabel.cs, Camera.cs, Program.cs, StepStats.cs
    FormVerletSimulation.cs, FormVerletSimulation.Designer.cs, FormVerletSimulation.resx
    Constraint/              CollisionGrid.cs
    Simulation/              Simulation.cs, SimulationState.cs, SimulationView.cs, SimulationView.resx
VerletEditor/
    VerletEditor.csproj
    ConstraintProperties.cs, EditorView.cs, IterateSettingsDialog.cs, MotionStrengthDialog.cs,
    NewVerletProperties.cs, Program.cs, VerletProperties.cs
    EditorForm/              EditorForm.cs, EditorForm.Designer.cs
    SceneView/               SceneView.cs, SceneViewport.cs, SceneSelection.cs, SceneComposites.cs,
                             SceneHitTester.cs, SceneMouseInput.cs, SceneEditing.cs, SceneIterator.cs
        SceneAdding/         SceneAdding.cs, VerletPlacement.cs, ConstraintPicking.cs, ConstraintRules.cs
        SceneRenderer/       SceneRenderer.cs, Arc.cs
    TestCamera/              TestCamera.cs, SolidRenderer.cs, TestFrameDisplay.cs
    TestSnapshot/            TestSnapshot.cs, TestSnapshotJoint.cs, TestSnapshotFile.cs
VerletMotionCore/
    VerletMotionCore.csproj
    Constraint/              MotionDrive.cs
        TestCollisions/      TestCollisions.cs, Body.cs, Composite.cs,
                             CarriedDistance.cs, CarriedInside.cs, CarriedOutside.cs
    Motion/                  MotionAngle.cs, MotionBody.cs, MotionBone.cs, MotionChannel.cs,
                             MotionJoint.cs, MotionSkeleton.cs, MotionTwist.cs
        SceneMotion/         SceneMotion.cs, MotionReader.cs, MotionKinematics.cs,
                             MotionAngleLimits.cs, MotionSceneFile.cs, Vec.cs, Mat.cs
    SceneRoot/               SceneRoot.cs
    TestScene/               TestScene.cs
VerletMotion/
    VerletMotion.csproj
    Program.cs, Form1.cs, Form1.Designer.cs, Ball.cs
    Saved/                   SavedScene.cs, SavedBall.cs, SavedVerlet.cs, SavedCamera.cs, SavedSceneFile.cs,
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

**Body och InnerBody** ligger i VerletCore, i mappen Verlet. Body ärver Verlet och är en sammanhållen kropp i stället för en enskild partikel. InnerBody ärver Body och består av inre Verlets, i listan Inner, som själva kan vara InnerBody, så strukturen är rekursiv. Metoden Update räknar om kroppen ur de inre, och först de inre kroppar som är InnerBody. Radien och positionen blir den minsta sfär som omsluter alla inre Verlets, rekursivt och med deras radier; ligger de i samma plan, som i VerletMotions 2D, är det den minsta omslutande cirkeln. Hastigheten blir medelvärdet av deras hastigheter. En inre InnerBody räknas genom sina inre Verlets, och en annan inre Verlet, även en med egna inre som en Ball, räknas som ett klot. Massan blir de inres sammanlagda massa när kroppen skapas. En InnerBody ritas alltid transparent och blå (Color.DodgerBlue): Color och IsTransparent är virtuella i Verlet, och InnerBody gör dem fasta. Simuleringen anropar ännu inte Update av sig själv, och ingen scen eller simulering använder InnerBody än. Update är virtuell, så att en subklass kan räkna läget på ett annat sätt: **TestBody**, som också ligger i mappen Verlet, ärver InnerBody men sätter i stället mittpunkten till en annan Bodys, Edited, och radien till Scale gånger dess radie; se testfönstret i Verlet Editor nedan.

**OuterBody** ligger också i mappen Verlet och ärver Body. Den är den största tomma cirkeln mellan sina Verlets, i listan Inner: den största cirkel som inte innehåller någon av dem, med deras radier medräknade. En OuterBody måste alltid innehålla minst tre Verlets; konstruktorn ger ArgumentException och Update InvalidOperationException annars. En Verlet med egna inre, som en Ball, räknas som ett klot. Mittpunkten ligger inom det konvexa höljet runt Verletarnas mittpunkter och är den punkt där det minsta avståndet till någon Verlets kant, |c − pᵢ| − rᵢ, är störst; radien är det avståndet, eller 0 om Verletarna överlappar så att det inte finns någon tom plats. Den största tomma cirkeln tangerar antingen tre Verlets inuti höljet, som i Apollonius problem, eller två lika nära Verlets på höljets kant, och Update prövar alla sådana punkter, i tid av storleksordningen n⁴. Cirkeln räknas i planet som Verletarna ligger i, genom den första mittpunkten, den som är längst från den och den som är längst från linjen mellan dem: exakt när de ligger i samma plan, som i VerletMotions sidvy med x = 0, och annars med mittpunkterna projicerade på planet. Hastigheten blir medelvärdet av Verletarnas hastigheter, massan deras sammanlagda massa, och färgen väljs i konstruktorn. Liksom för InnerBody räknar simuleringen inte om kroppen av sig själv: Update anropas när Verletarna har flyttats.

**Kroppar i Verlet Editor.** En Verlet i editorn står aldrig fristående, utan ingår alltid i en InnerBody eller OuterBody. Varje scen har en yttersta Body, Scene.RootBody, som Verlets på översta nivån, utan Parent, ingår i. Den finns inte bland scenens Verlets medan scenen redigeras och kan inte markeras, men ritas som en ring: en InnerBody alltid genomskinlig och blå, en OuterBody orange. File > New Body > Inner (Ctrl+N) skapar en ny scen med en tom InnerBody som yttersta objekt, och File > New Body > Outer en med en tom OuterBody. Editorn startar med en tom InnerBody. En Verlet i scenen är en Body när fältet body i scenfilen är "inner" eller "outer" (SceneVerlet.Body, SceneBodyKind); allt ligger i den yttersta Bodyn, så det som får ligga där bestäms av regeln nedan. En sammansatt Verlet, som andra pekar på med Parent, är en vanlig Verlet och inte en Body. Verlet > Add lägger den nya Verleten i den markerade sammansatta Verleten eller Bodyn, annars i scenens yttersta Body; saknar scenen en Body vägrar Add, Duplicate, Import och Import Motion med ett felmeddelande om att File > New Body > Inner eller Outer behövs först (SceneView.RequireRootBody); i en sammansatt Verlet eller InnerBody får den en constraint inuti mot den. Import gör den importerade scenens yttersta Body till en Body av samma sort i den här scenen, med constraints inuti mot sina Verlets om den är en InnerBody, när regeln nedan tillåter det.

**Kroppar i kroppar.** En Body får aldrig ligga i en annan Body, direkt eller längre ner, med ett undantag: en InnerBody får ligga i en annan InnerBody, på valfritt antal nivåer. En OuterBody får alltså aldrig ligga i någon Body, och ingen Body får ligga i en OuterBody. En Verlet får ligga i en annan Verlet och i en Body. Eftersom allt i en scen ligger i scenens yttersta Body får en scen med en yttersta OuterBody inga andra kroppar, och en scen med en yttersta InnerBody bara InnerBodies. Regeln står som text i Body.NestingRule och kontrolleras på flera ställen:

- **VerletCore, klasserna:** InnerBody ger ArgumentException om någon av dess inre Verlets, på någon nivå, är en OuterBody, och OuterBody om någon av dess Verlets, på någon nivå, är en Body. Update ger InvalidOperationException om något otillåtet har lagts i Inner efteråt (Body.NestingError och EnsureAllowedInside).
- **VerletCore, scenen:** Scene.Validate vägrar en scenfil där en Body ligger i en annan Body på ett otillåtet sätt, och SceneBodies.NestingError hittar sådana fall, även i scenens yttersta Body. SceneRoot.Detach ger InvalidDataException om en Body som hamnar i den yttersta inte får ligga där, till exempel en OuterBody på översta nivån i en fil utan yttersta Body.
- **Verlet Editor:** File > Open Body visar ett felmeddelande och läser inte in en sådan fil. Import, Verlet > Add och Duplicate kontrollerar regeln efter ändringen (SceneView.KeepIfNestingAllowed); bryter den mot regeln tas det tillagda bort igen och ett felmeddelande med rubriken Body visas (SceneView.BodyRuleBroken). Det gäller till exempel import av en scen med en yttersta OuterBody in i en scen, eller av en scen med en yttersta InnerBody in i en scen med en yttersta OuterBody. Constraint > Iterate (Ctrl+I) och Test > Iterate Body (F6) vägrar med ett felmeddelande om scenen ändå bryter mot regeln.

En Bodys radie och position räknas alltid ut vid Iterate, både Constraint > Iterate (Ctrl+I) och Test > Iterate Body (F6), av SceneBodies.Update i VerletCore, med InnerBody och OuterBody inifrån och ut; däremellan ritas den där den räknades ut senast. Constraint > Iterate räknar ut kropparna först, löser sedan alla constraints och räknar ut kropparna igen ur de nya positionerna; misslyckas iterationen återställs även kropparna. Utan constraints räknar den bara ut kropparna. Innehåller en OuterBody, den yttersta eller en inuti, färre än tre Verlets när Iterate körs (SceneBodies.Validate) visas ett felmeddelande, och varken kropparna, iterationen eller simuleringen i testfönstren startas. En Body får radien minst 1 mm, eftersom en Verlet i en scenfil måste ha radie större än 0.

File > Save Body (Ctrl+S) och Save As vägrar spara, med ett felmeddelande, om någon Verlet är fristående, alltså inte ingår i någon Body (SceneBodies.FreeVerlets): om scenen saknar en yttersta Body, eller om en Verlets Parent pekar på en Verlet som inte finns. Annars räknas kropparnas radie och position ut först, som vid Iterate, så att de sparas där deras Verlets är; går det inte, till exempel för att en OuterBody har färre än tre Verlets, sparas de som de var och statusraden säger varför. Scenen skrivs med den yttersta Bodyn som den enda Verleten på översta nivån, med sin sort, färg, radie och position och Verletarnas sammanlagda massa, även när den är tom, så att sorten följer med. En InnerBody får constraints inuti mot Verlets på översta nivån, en OuterBody inga. När filen öppnas tas den bort ur Verletarna igen och blir Scene.RootBody (SceneRoot.Detach). En fil från en äldre version, utan markerad yttersta Body, får en InnerBody runt sina Verlets på översta nivån.

**Scenfilen som en hierarki (version 4).** File > Save Body och Save As sparar hela hierarkin i JSON-filen (Scene.ToTreeJson, SaveTree, i SceneTree.cs). Varje Verlet har fältet "type": "InnerBody", "OuterBody" eller "Verlet", och de Verlets den innehåller ligger inuti den, i dess eget fält "verlets", på alla nivåer. Fältet parent behövs då inte. Filens "verlets" innehåller Verlets på översta nivån, i editorn bara scenens yttersta Body, och "constraints" ligger som förut på översta nivån, eftersom de pekar ut Verlets med id. Barnen skrivs i scenens ordning, och fälten "motion" och "tests" läggs till sist som förut. File > Open Body, Import och Scene.Load läser filen och återskapar samma hierarki, med varje Verlet före sina inre. En okänd typ ger ett felmeddelande. Den platta formen, version 3 med parent, läses fortfarande, och Scene.ToJson skriver den fortfarande. Den används där Verletarnas ordning måste behållas exakt, som i testfönstrens sparade tillstånd (fältet "scene" i "tests") och i VerletMotions filer.

Den minsta omslutande sfären räknas av EnclosingSphere i VerletCore, med Welzls algoritm för klot. Den låg tidigare i VerletMotionCores SceneRoot, som nu anropar den, så att InnerBody i VerletCore kan använda samma kod.

## Constraint

Det finns en abstrakt basklass Constraint med två Verlets, A och B, och fyra varianter, som alla verkar i 3D:

- **fast avstånd** mellan deras mittpunkter,
- **inuti:** A ska ligga helt inuti B,
- **utanför:** A och B får inte överlappa,
- **vinkel (Angle):** har även en ledpunkt mellan A och B. Böjningen är vinkeln vid leden mellan riktningarna mot A och B. Vridningen är riktningen mot B kring axeln mot A, mätt från en axel i kroppens lokala koordinatsystem, som byggs av roten och de båda höfterna. Båda har ett minsta och ett största värde.

En kropp från en rörelsefil får en vinkel för varje par av grannar till en led, och gränserna är det minsta och största värdet i filens alla bildrutor. Är leden rak har vridningen ingen betydelse och begränsas inte. Utan rörelse (Rest Pose) kommer böjningens gränser från skelettfilens limits, och vridningen är fri. När en vinkel är utanför flyttas A och B så lite som möjligt efter massorna, och leden och höfterna får motkraften, så att kroppen inte driver sig själv. Vridningens gräns bromsar bara och ger ingen egen fart. Vinklarna ritas som lila bågar; View > Show Angle visar och döljer dem i editorn och testfönstret, och tangenten V i simuleringsfönstret.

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

- **Vy:** scenen visas ovanifrån (x åt höger, z nedåt) eller från sidan (x åt höger, y uppåt), med ett rutnät om 1 meter, eller 10 meter för mycket stora scener. Vyn anpassas så att hela scenen syns, och zoomar ut om något hamnar utanför.
- **Verlets** ritas fyllda i sin färg och sorteras efter den koordinat som inte syns. Behållare ritas genomskinliga, så att det som är inuti syns. En fast Verlet har ett kryss i mitten.
- **Markera och dra:** en Verlet markeras genom att klicka på den, och en behållare genom att klicka på dess kant eller mitt, så att ett klick på en tom plats inuti den inte markerar den. En Verlet kan dras, och den koordinat som inte syns i vyn behålls. Constraints kan inte dras, utan följer med sina Verlets.
- **Markera en constraint:** en constraint markeras genom att klicka på dess streck, även där strecket går över Verlets, så att en constraint mellan två Verlets som nuddar varandra också går att markera. Nära en Verlets mitt tar klicket Verleten i stället, så att den fortfarande går att markera och dra. Det gäller även en constraint för inuti, som markeras på strecket mellan mittpunkterna.
- **Markera flera med Ctrl-klick:** Ctrl-klick på en Verlet eller på en constraints streck lägger till den i markeringen, och ett nytt Ctrl-klick på något som redan är markerat tar bort det ur markeringen. Verlets och constraints kan vara markerade samtidigt. Ctrl-klick på en tom plats ändrar inte markeringen. Varje markerad Verlet har en streckad guldring och varje markerad constraint en guldfärgad kant; det senast markerade, som panelen visar, har en tjockare. Ett vanligt klick på en Verlet som redan är markerad behåller hela markeringen, och drar man den flyttas alla markerade Verlets tillsammans. Ett vanligt klick någon annanstans ersätter markeringen.
- **Sammansatta Verlets** markeras, Ctrl-klickas och dras som vanliga Verlets, se nedan.
- **Markera alla:** Verlet > Select All markerar alla Verlets, och Constraint > Select All markerar alla constraints. Markerade constraints ritas även om deras typ är dold under Visa constraints, så att Select All visar alla constraints i scenen. Kortkommandona Ctrl+A och Ctrl+Skift+A fungerar när vyn har fokus; i panelens fält och i egenskapsfönstret markerar Ctrl+A fortfarande text. Verlet > Deselect All och Constraint > Deselect All avmarkerar på samma sätt alla Verlets respektive alla constraints, och behåller den andra sorten.
- **Ta bort:** Delete eller knappen i panelen tar bort allt som är markerat: de markerade constraints, och de markerade Verlets, var och en tillsammans med alla constraints den ingår i.
- **Statusraden** visar antalet Verlets, hur många av dem som är fasta och antalet constraints, och vad användaren ska göra härnäst medan något läggs till.

Fönstret startar maximerat med en **tom scen**. Editorn har ingen inbyggd scen, utan alla Verlets skapar användaren själv, med Verlet > Add, Duplicate eller Import. En scenfil kan också ges som första argument på kommandoraden, och öppnas då i stället.

### Sammansatta Verlets

Det som läses in med Verlet > Import blir en **sammansatt Verlet**: en vanlig Verlet, en ring, som innehåller de importerade Verlets och constraints.

- **Ringen** omsluter de importerade Verlets på översta nivån med 5 % marginal. Den har mitt i deras gemensamma omfång och massan av dem tillsammans. Den ritas som en ljus ring med en svag fyllning, och dess inre Verlets och constraints ritas inuti den, ovanpå det som ligger bakom.
- **Den beter sig som en vanlig Verlet.** Ett klick var som helst innanför ringen markerar den, även på en inre Verlet, på en inre constraint eller där dess egna constraints ritas. Ctrl-klick lägger till den i markeringen eller tar bort den, och det som redan var markerat behålls. Den kan dras, och ändras dess position i panelen eller i egenskapsfönstret, så flyttas alla dess inre Verlets lika mycket. Den kan ha egna constraints, till exempel inuti en stor Verlet.
- **Dess inre Verlets och constraints** kan inte markeras var för sig i scenen. Select All markerar bara Verlets och constraints som inte ingår i en sammansatt Verlet.
- **Delete och Duplicate** gäller hela den sammansatta Verleten: den tas bort eller kopieras tillsammans med allt den innehåller, och kopiorna av de inre ingår i kopian.
- **I simuleringen** finns ingen särskild sammansatt Verlet, bara Verlets och constraints. Därför får varje importerad Verlet på översta nivån en constraint inuti ringen när den importeras, så att den sammansatta hänger ihop. Ringen blir då en behållare och ritas som trådnät i simuleringen.
- **Iterate** flyttar ringen och de inre var för sig efter sina constraints.
- **När en Verlet ligger helt inuti en annan** i vyn, till exempel en sammansatt Verlet i en stor Verlet, träffar ett klick den inre, även om båda är fyllda.

En sammansatt Verlet sparas i scenfilen, se parent ovan. En importerad fil som själv har sammansatta Verlets behåller dem, inuti den nya.

En kropp som läses in med File > Import Motion, eller i ett testfönster, läggs i en **omslutande Verlet**: en sammansatt Verlet utan marginal, den minsta ringen som omsluter alla kroppens leder med radierna medräknade, så att hela kroppen ligger inuti den. Den har kroppens massa, 70 kg, varje led har en constraint inuti mot den, och den är markerad med `enclosing` i scenfilen. I editorn beter den sig som andra sammansatta Verlets och ritas som en ring. I testfönstret:

- **ritas den som en ring**, klotets kontur sett från kameran, i stället för som trådnät tvärs över kroppen,
- **följer den kroppen** och får efter varje kollisionsvarv den minsta radie som rymmer kroppen i dess nuvarande ställning,
- **kolliderar den med andra omslutande Verlets som ett klot**: två ringar som överlappar knuffas isär efter sina massor, och var och en tar med sig hela sin kropp. Knuffen flyttar både position och förra position, och bara den del av hastigheten som för kropparna mot varandra tas bort, som en stöt utan studs. Annars skulle en ring som växer när armarna svänger skjuta iväg kropparna. Mot allt annat, till exempel TestBody, stöter kroppens leder som vanligt.
  - **I VerletMotion är den omslutande Verleten i stället bara en snabb förkontroll** (TestCollisions.Install med enclosingAsSphere: false): överlappar två kroppars omslutande Verlets jämförs varje led i den ena kroppen med varje led i den andra, och för varje par som överlappar knuffas båda kropparna isär så långt som lederna överlappar, längs linjen mellan ledernas mitt och efter kropparnas massor. Hela kroppen flyttas, med roten, på samma sätt som när två ringar stöter i varandra i editorn: både position och förra position, och den hastighet som för kropparna mot varandra tas bort. Eftersom MotionDrive räknar varje led från roten och flyttar roten längs rörelsens väg med skillnaden mellan två tider, drar rörelsen då inte tillbaka kropparna in i varandra. Kollisionen körs i varje constraint-varv i varje delsteg, efter dragningen mot rörelsen: MotionDrive ligger först bland constraints och TestCollisions sist. De omslutande Verlets som överlappade en annan i det senaste kollisionsvarvet (TestCollisions.OverlappingEnclosing) ritas röda, med SimulationView.RedRings, så att man ser när förkontrollen slår till. Bara lederna, klot med radien 4 cm, kolliderar; benen mellan dem, de röda strecken, gör det inte, och i sidvyn syns inte djupled, så kroppar kan se ut att gå in i varandra fast lederna inte överlappar. Ringarna stöter inte själva i varandra och får överlappa, och kroppar vars ringar inte överlappar jämförs inte alls. Editorns testfönster har kvar kollisionen som klot.

En ny kropp i ett testfönster ställs bredvid de omslutande Verlets som redan finns där, längs z, åt höger i startvyn, med 20 cm mellan ringarna. Testfönstret har ingen skål; kroppen står i stället på botten av en TestBody runt den Body som editeras, se Test nedan.

### Panelen

Panelen till höger om vyn visar och ändrar egenskaperna för det som är markerat:

- **En markerad Verlet:** radie, massa, färg, om den är fast, och positionen x, y och z. Är flera Verlets markerade visar panelen den senast markerade, och ändringar gäller bara den.
- **En markerad constraint:** typen, som kan ändras, vilka Verlets den gäller och, för fast avstånd, avståndet. Editorn vägrar ändra typen om resultatet inte går ihop, till exempel inuti för en Verlet som är större än den andra.
- **Inget markerat:** radie, massa, färg och fast för nästa nya Verlet. När en Verlet ändras får nästa nya samma egenskaper.

Överst i panelen väljs vyn, och under **Visa constraints** vilka typer av constraints som ritas. Det markerades constraints ritas alltid. En typ med fler än 200 constraints döljs från start, eftersom linjerna annars bara blir ett nystan, till exempel de 4 950 constraints för utanför i en öppnad scen med 100 Verlets i en skål.

### Egenskapsfönstret

Längst till höger, till höger om panelen, finns ett egenskapsfönster, en PropertyGrid, som visar och ändrar egenskaperna för det som är markerat, grupperade i kategorier och med en kort förklaring under:

- **En markerad Verlet:** id, som inte kan ändras eftersom constraints pekar på det, radie, massa, färg, om den är fast, och positionen x, y och z. En radie eller massa som inte är större än 0 avvisas, och fönstret visar varför och återställer värdet.
- **Flera markerade Verlets** (med Ctrl-klick eller Select All): fönstret visar dem alla på en gång, och en ändring gäller alla markerade, till exempel samma färg eller massa på en gång. Värden som skiljer sig mellan dem visas tomma.
- **Flera markerade constraints:** fönstret visar dem tillsammans på samma sätt, så att till exempel ett ändrat avstånd gäller alla markerade constraints för fast avstånd. Är även constraints av andra typer markerade hoppas de över, i stället för att ändringen avvisas för alla; en ensam markerad constraint för inuti eller utanför avvisar fortfarande ett avstånd.
- **Både Verlets och constraints markerade:** de har inga egenskaper gemensamt, så fönstret är tomt.
- **En markerad constraint:** typen, A och B, som inte kan ändras, och avståndet, som bara kan ändras för fast avstånd. Typen kan ändras med samma kontroller som i panelen, så att till exempel inuti för en Verlet som inte får plats avvisas.
- **Inget markerat:** fönstret är tomt. Egenskaperna för nästa nya Verlet finns bara i panelen.

En ändring i egenskapsfönstret ritar om vyn, visar samma värden i panelen och markerar scenen som ändrad. Egenskapsfönstret följer i sin tur med när en Verlet dras eller ändras i panelen. Klasserna som egenskapsfönstret visar, VerletProperties och ConstraintProperties, finns i VerletEditor och skriver direkt till scenens Verlets och constraints, så att VerletCore inte behöver veta något om egenskapsfönstret.

### Menyer

Menyraden är på engelska och har bland annat de här menyerna:

- **File:** New Body > Inner (Ctrl+N) och New Body > Outer, Open Body… (Ctrl+O), Save Body (Ctrl+S), Save As… (Ctrl+Shift+S), Import Motion… (F5) och Exit. Save Body och Save As sparar också tillståndet i varje öppet testfönster med en rörelse, i scenfilens fält "tests", så att rörelsen kan återskapas: skelett- och rörelsefilen, både namnet och hela sökvägen, bildfrekvens, antal bildrutor och skala, simuleringens tid och senaste delstegets längd, om testet hade startats, spelade bildrutor, bildrutan i varvet, dess nummer i filen och varvet, varvets vridning, rotens position, kroppens riktning framåt i grader och som vektor, varje leds position, förra position och om den är låst, varje Verlet i simuleringen med position, förra position, hastighet och tyngd utom TestBody, som aldrig sparas, scenen som testfönstret byggdes av, kameran (fokuspunkt, var den står, vridning, lutning, avstånd och synfält), gravitationen, delsteg, constraint-varv, Motion Strength, Lock Root och om simuleringen gick eller Step var aktivt. VerletSimulation och VerletCore hoppar över fältet. Ctrl+S, Ctrl+Shift+S och Ctrl+O fungerar också när testfönstret är aktivt. Open stänger först alla testfönster, med sina kroppar och constraints, och byter editorns scen helt, så att det efteråt bara finns den nya filens kropp. New Empty Scene stänger också alla testfönster. Open känner sedan igen fältet och öppnar ett testfönster för varje sparat test, med en ny TestBody och exakt samma ställning och hastigheter som när det sparades, och kameran riktad mot TestBodys botten, där kroppen står, se Test nedan; det går vidare om det gick, och står still med Previous och Next om Step var aktivt. Rörelsefilerna letas efter på den sparade sökvägen, bredvid scenfilen och i MotionData, och frågas efter om de inte finns. En fil från en äldre version, utan scenen och alla Verlets, får den öppnade scenen utan rörelsens kropp, och bara lederna ställs. Import Motion väljer en rörelse (amc), till exempel ur CMU-databasen i MotionData. Skelettet (asf) hittas automatiskt i samma mapp: det med samma namn, annars det som heter som namnets början fram till första understrecket, som 07.asf för 07_01.amc, annars det enda i mappen. Bara om inget hittas frågas efter det. Import Motion lägger till skelettet i scenen som Verlets och constraints, i första bildrutans ställning och i en omslutande Verlet, se ovan, som markeras; rörelsen sparas med scenen. Sedan öppnas ett testfönster med scenen som den var före importen och kroppen ur rörelsen, se Test nedan. Kroppen finns bara en gång i testfönstret. Editorn frågar om osparade ändringar ska sparas.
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
  - **Iterate** (Ctrl+I) räknar först ut radie och position för scenens kroppar (se Kroppar i Verlet Editor) och flyttar sedan Verlets upprepade gånger tills alla constraints är uppfyllda, eller tills 1 000 varv är nådda. Varje varv löser alla constraints en gång med samma constraint-klasser som simuleringen, men utan gravitation och utan rörelse mellan varven, så att det bara är constraints som flyttar något. En constraint räknas som uppfylld när den stämmer på 0,1 mm när. Fasta Verlets flyttas aldrig, eftersom deras inversa massa är 0. När det är klart skrivs de nya positionerna in i scenen, och vyn, panelen och egenskapsfönstret ritas om. Statusraden säger hur många varv det tog och hur många Verlets som flyttades, eller, om gränsen nåddes, vilken constraint som har störst fel och hur stort det är, till exempel ett fast avstånd mellan två fasta Verlets som inte stämmer. Iterate går bara att välja när scenen har constraints.
- **Test:**
  - Testfönstret från **File > Import Motion…** (F5) och **Rest Pose…** visar den öppna scenen med en kropp ur en rörelsefil i ett testfönster. Det finns ingen skål i testet. I stället läggs **TestBody** runt den Body som editeras, alltså Verletarna på översta nivån i editorns scen. TestBody är en klass i VerletCore som ärver InnerBody men hoppar över InnerBodys uträkning, den minsta sfären runt de inre: dess Update sätter i stället alltid mittpunkten till den editerade Bodyns och radien till fyra gånger dess radie, där mittpunkt och radie räknas som för en InnerBody, den minsta cirkeln runt Verletarna med deras radier, eller som för en OuterBody, den största tomma cirkeln mellan dem, efter den yttersta Bodyns typ. Den räknas om när testfönstret öppnas, vid Test > Reset View, när Iterate startar och i varje delsteg medan testet går, med constraint-klassen TestBodyUpdate i VerletMotionCore först bland simuleringens constraints, så att den följer den editerade Bodyns Verlets. Den har inga egna inre Verlets: den editerade Bodyn, en InnerBody eller OuterBody runt simuleringens Verlets, ligger i dess egenskap Edited, så att reglerna för kroppar i kroppar inte bryts när den editerade Bodyn är en OuterBody. Den är tung, så att bara uträkningen flyttar den, och varje Verlet på översta nivån får en constraint inuti mot den. I testscenen som sparas till en tillfällig fil är den en vanlig Verlet, som byts ut mot TestBody i simuleringen, där också de constraints som pekar på den byggs om. Den editerade Bodyns Verlets, och de som ligger i dem, är tunga under testet, så att de står still och TestBody med dem; annars skulle de falla fritt och TestBody, som följer dem, falla med dem och ta kroppen med sig. Det gäller bara i testfönstrets simulering: i editorns scen är de som förut. Kroppen ställs på dess botten och hålls inuti den, som förut i skålen. Varje led i kroppen får en egen constraint inuti mot TestBody, så att lederna stöter mot insidan och inte kan lämna den; ringen runt kroppen hålls inte inne. TestBody ritas som en bred, halvgenomskinlig blå ring med en svag blå fyllning, så att den syns tydligt utan att dölja något. Den finns bara i testfönstrets simulering, som byggs av en kopia av editorns scen, och tas bort när testfönstret stängs; den finns aldrig i editorns scen, så File > Save Body sparar den aldrig, och den sparas inte heller i testfönstrets tillstånd utan skapas på nytt när testet öppnas igen. Har den Body som editeras inga Verlets, eller får kroppen inte plats i TestBody, öppnas inget testfönster utan ett felmeddelande visas. Strax under kroppen står rotens position, x, y och z i meter, och texten följer med när kroppen rör sig: den ritas centrerad under punkten rakt under roten i höjd med kroppens lägsta punkt. Kameran riktas först mot TestBodys mitt, så att hela den syns. Efter File > Open Body och när Iterate startar riktas den i stället mot dess botten, där kroppen står, i samma sidvy: punkten en halv kroppshöjd över botten hamnar mitt i bilden, och kameran kommer så nära att kroppen tar upp halva bildens höjd. Den byter aldrig till vyn uppifrån. Kamerans sparade läge i filen används inte. Kameran står fast och följer inte kroppen; den flyttas bara med piltangenterna, Page Up/Down och musen. **Reset View** (F7, även i testfönstret) stoppar simuleringen och ställer tillbaka allt exakt som det var precis när testfönstret öppnades, med File > Open Body, Import Motion eller Rest Pose: tiden och därmed bildrutan och varvet, varje Verlets position, förra position, hastighet och tyngd, alltså kroppens ställning, position och riktning, Verletarna i den Body som editeras och TestBody, simuleringens inställningar och kameran. Previous har sedan inget sparat att backa till, och testfönstret står still även när Step stängs av, tills det startas med Iterate eller Next. Motion Strength behålls, eftersom den gäller alla testfönster. Ingen golvlinje ritas. TestBody och de omslutande Verlets runt kropparna ritas som ringar. Ingenting håller kroppen kvar på botten: den hålls bara inuti TestBody, och kan fritt röra sig upp längs dess sluttning.
  - **Shift + musdrag med vänster knapp** i testfönstret flyttar kroppen: alla dess leder och den omslutande Verleten flyttas lika mycket, i sidled och höjdled på skärmen, i det lodräta plan genom kroppens mitt som är vänt mot kameran. Kroppen kommer alltså inte närmare eller längre bort från kameran, och kameran står still under draget. Förra positionen flyttas lika mycket, så att kroppen behåller sin fart. Det går både när simuleringen står still och när den går. Flyttas kroppen innan simuleringen startar räknas lyftet in i TestBody från där kroppen står när Iterate trycks.
  - **Lock Root** (F8) är ett kryssval för testfönster som öppnas efteråt med File > Import Motion… (F5) eller Rest Pose…. I dem låses kroppens rot-Verlet på sin startposition: den blir tung i simuleringen, så att varken gravitationen, constraints eller kollisioner flyttar den, och resten av kroppen hänger i den. Så syns det om benen, stagen och vinklarna håller kroppens form. Fönstrets titel slutar då med "roten låst". Ett fönster som redan är öppet ändras inte, och scenen i editorn ändras aldrig.
  - **Motion Strength…** ställer in hur hårt kroppen följer rörelsen i testfönstren. I varje testfönster dras varje led mjukt mot sin plats i rörelsefilens ställning, räknat från rot-Verleten: målet är rotens position plus ledens avstånd från roten i bildrutan, skalat till meter. Dessutom flyttas hela kroppen i sidled, en gång per delsteg, lika mycket som filens rot går under delsteget, så att kroppen går framåt som i filen; i 07_01.amc längs z-axeln, 3,58 m per varv. Det är bara en förflyttning och ingen dragning mot en plats, och förra positionen flyttas lika mycket, så att den inte blir en hastighet som kroppen behåller. Kroppen hålls alltså inte kvar på filens väg: höjden, gravitationen och TestBody sköts av fysiken, och när kroppen går upp längs dess sluttning faller den tillbaka ner mot botten. I 8-metersskålen pendlar den fram och tillbaka och håller sig inom ungefär 1,2 meter från mitten. Bildrutan följer simuleringens tid med rörelsens bildfrekvens, 120 bildrutor per sekund i CMU-databasen, och rörelsen spelas om och om igen. Mellan två bildrutor dras kroppen mot en blandning av dem efter tiden, så att den i början av en bildruta dras precis mot den, och ett steg med Next slutar på väg mot den bildruta som visas. Varje varv spelar alla bildrutor i filen i ordning, så att ingen hoppas över eller tas bort, och efter den sista kommer den första direkt. Hela varvet, alla dess bildrutor, flyttas och vrids så att det fortsätter där förra varvet slutade: första bildrutan hamnar där roten hade varit bildrutan efter den sista, om den hade fortsatt lika långt som mellan de två sista, och varvet vrids lika mycket som filens gångriktning har vridits under varvet, mätt på rotens väg under den första och den sista halvsekunden. I 07_01.amc är det nästan ingenting, eftersom den går rakt. Filens sista och första bildruta har benen och armarna i motsatta steg, upp till 76 cm isär, och om lederna drogs igenom varandra på en bildruta skulle hela kroppen vridas runt och vänster och höger byta plats. Därför flyttas varje led direkt vid varvbytet lika mycket som dess mål flyttas, med hastigheten kvar. Höfterna vrids då bara de 13° som de skiljer sig mellan filens sista och första bildruta. I Rest Pose finns bara viloställningen, som kroppen då dras mot hela tiden, utan förflyttning.

    Styrkan är hur stor del av avståndet till målet som tas bort i varje delsteg, från 0 till 100 %, och är 5 % från start. 0 stänger av dragningen. Den fördelas på delstegets varv, så att den inte beror på hur många varv simuleringen löser. Dragningen löses först i varje varv, så att ben, stag, vinklar och kollisioner har sista ordet. Leden och roten flyttas mot varandra efter sina inversa massor, och förflyttningen längs filens väg beror inte på styrkan men görs inte vid 0; med Lock Root flyttas bara leden, och kroppen står kvar. En ny styrka gäller både nya och redan öppna testfönster, tills editorn stängs. Dragningen finns bara i testfönstren och sparas inte i scenen.
  - **Step** (F9, även i testfönstret) är ett kryssval som pausar alla testfönster och visar knapparna **Previous** och **Next** bredvid varandra i dem. Varje tryck på Next stegar simuleringen fram exakt en bildruta i rörelsefilen, 1/120 sekund i CMU-databasen, med fysiken som vanligt; står den mitt i en bildruta stegas resten av den. Ett test som inte har startats förbereds först, som med Iterate. Varje tryck på Previous backar exakt en bildruta och visar kroppen precis som den var i den bildrutan: före varje Next sparas simuleringens tillstånd, tiden och varje Verlets position, förra position, hastighet och tyngd, och Previous ställer tillbaka det senast sparade. Ett nytt Next därifrån räknar fram samma steg igen. Finns inget sparat tillstånd, till exempel på första bildrutan eller när alla sparade har använts, hoppar Previous till föregående bildruta i filen, och från den första till den sista i varvet före, så att man kan stega baklänges genom hela filen om och om igen, och kroppen flyttas bakåt lika långt som filens rot går på en bildruta: tiden ställs på bildrutans början och lederna i filens ställning för den, stillastående. Före det första varvet visas varv 0, -1 och så vidare. Högst 10 000 tillstånd sparas. Kroppen förflyttas med Next precis som när simuleringen går, omkring 11 mm per bildruta i 07_01.amc; därför visas rotens position med millimeter under bildrutans nummer, och kamerans position i statusraden också med millimeter. När Step stängs av döljs knapparna, och de testfönster som gick när det slogs på, eller som har stegats, går igen; Iterate (F6) startar under tiden inget, utan bara förbereder testet. Uppe till vänster i varje testfönster visas alltid vilken bildruta som spelas: dess plats i filen, numret i filen och varvet, till exempel "Bildruta 37 av 316 (nr 37 i 07_01.amc) varv 2", eller "Viloställning" i Rest Pose.

Två Verlets kan ha flera constraints, men inte två av samma typ. Inuti och utanför kan inte gälla samtidigt: att lägga till inuti tar bort en constraint för utanför mellan samma Verlets, och editorn vägrar lägga till utanför där det redan finns inuti. För Inside måste den yttre helt omsluta den andra. Ett klick som inte går, till exempel på en Verlet som redan har samma constraint mot den yttre, hoppas över med ett meddelande i statusraden, och man kan fortsätta klicka.

### Hur constraints ritas

Constraints ritas ovanpå Verlets, med en färg och en streckning för varje typ, så att typerna går att skilja åt även utan att se färgerna:

- **Fast avstånd:** röd, heldragen linje mellan mittpunkterna.
- **Inuti:** grönt, streckat streck från den inre Verletens mittpunkt till den yttre Verletens mittpunkt, inte till ytterkanten. Strecket ritas alltid, inte bara när något är markerat, och ingen extra ring ritas runt den inre Verleten; bara strecket visar constrainten. Många Verlets i samma behållare ger därför en stjärna av streck mot dess mitt, till exempel 100 streck i en skål med 100 bollar; vill man slippa dem kan inuti döljas under Visa constraints. En markerad constraint för inuti får sin guldkant längs strecket. Constrainten för inuti mellan en sammansatt Verlet och dess egna inre ritas inte, eftersom den sammansattas ring redan visar den.
- **Utanför:** orange, prickad linje mellan mittpunkterna.

En förklaring av färgerna står i editorns övre vänstra hörn, med "(dold)" efter typer som inte visas. En markerad constraint får en guldfärgad kant, och är flera markerade har den som panelen visar en bredare. Linjernas bredd följer skärmens DPI, så att de syns lika bra vid hög skalning. Färgerna finns i ConstraintStyle i VerletCore, så att editorn och simuleringen använder samma.

## Integration

Simuleringen använder positions-Verlet i 3D. Hastigheten lagras inte separat, utan är skillnaden mellan nuvarande och förra positionen. I varje delsteg flyttas varje rörlig Verlet lika långt som i förra delsteget plus gravitationens bidrag, och sedan löses alla constraints genom att flytta positioner. Varje bildruta har 8 delsteg, och i varje delsteg löses alla constraints 10 varv, så att kroppens leder och stag hinner hålla ihop. Om tidssteget ändras mellan bildrutor skalas förflyttningen så att hastigheten behålls. Varje Verlets förra position är från start densamma som dess position, så att allt startar stillastående. Verletens hastighet räknas fram efter varje delsteg, men bara som information: att sätta den ändrar inte rörelsen.

## Kamera och mus

Simuleringen ritas med perspektiv från en kamera som från start tittar snett ovanifrån på mitten av scenen. Kameran riktas mot mitten av alla Verlets, och avståndet och zoomen anpassas efter en sfär som rymmer dem.

- **Musdrag med vänster knapp** vrider kameran runt scenen. Med **Shift** nedtryckt när knappen trycks vrids inte kameran; i stället skickas strålarna genom muspekarens förra och nya läge vidare med händelsen ShiftDragged, som testfönstren använder för att flytta kroppen.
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
