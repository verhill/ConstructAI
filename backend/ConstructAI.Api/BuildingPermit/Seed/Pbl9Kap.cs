using ConstructAI.Domain.Enums;

namespace ConstructAI.Api.Seed.BuildingPermit;

/// <summary>
/// Seed-data för Plan- och bygglagen (2010:900) 9 kapitel.
/// Innehåller lagtext och förklaringar i vardagligt språk för varje paragraf.
/// Texterna är baserade på PBL med ändringar t.o.m. SFS 2020:750.
/// Verifiera alltid aktuell lydelse på riksdagen.se.
/// </summary>
internal static class Pbl9Kap
{
    public static IReadOnlyList<KnowledgeSeedItem> Items { get; } = new List<KnowledgeSeedItem>
    {
        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 1 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 1 § Plan- och bygglagen (2010:900)
                I detta kapitel finns bestämmelser om
                - krav på bygglov, rivningslov och marklov (2–8 och 10–12 §§),
                - krav på anmälan (13 §),
                - handläggning av ärenden om lov och förhandsbesked (14–27 §§),
                - förutsättningar för lov och förhandsbesked (28–36 §§),
                - innehållet i och verkställighet av beslut om lov och förhandsbesked (37–43 §§), och
                - ingripanden vid överträdelser (44–45 §§).

                Förklaring i vardagligt språk:
                Kapitel 9 i Plan- och bygglagen reglerar allt som rör bygglov, rivningslov, marklov och anmälningsplikt. Här hittar du regler om vad som kräver tillstånd, hur ansökan går till, hur lång tid det får ta och vad som händer om man bryter mot reglerna.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 2 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 2 § Plan- och bygglagen (2010:900)
                Det krävs bygglov för att
                1. uppföra en ny byggnad,
                2. bygga till en byggnad,
                3. ändra en byggnad så att ytterligare en bostad eller lokal för handel, hantverk eller industri inreds,
                4. ändra en byggnad så att byggnaden helt eller delvis tas i anspråk eller inreds för ett väsentligt annat ändamål än det som byggnaden senast har använts för eller enligt senast beviljade bygglov har anpassats för,
                5. uppföra eller bygga till en anläggning som anges i 6 kap. 1 §, eller
                6. i andra fall än de som avses i 3 kap. 17 § andra stycket 1, riva en byggnad eller en del av en byggnad.

                Förklaring i vardagligt språk:
                Huvudregeln är att du behöver bygglov för att bygga nytt, bygga till, ändra användning av en byggnad (t.ex. om du vill göra en affärslokal till bostad) eller riva. Det finns undantag för småhus och vissa mindre åtgärder — se 9 kap. 4–7 §§ för undantagen.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 3 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 3 § Plan- och bygglagen (2010:900)
                Trots 2 § krävs det inte bygglov för att vidta en åtgärd som enbart avser att förändra en byggnads yttre utseende, om åtgärden inte väsentligt ändrar byggnadens eller områdets karaktär.
                Trots 2 § krävs det inte heller bygglov för att vidta en åtgärd inuti en byggnad, om åtgärden inte påverkar bärande konstruktioner, inte heller avser planlösningen i fråga om bostadslägenheter och inte kräver att ventilationssystem eller andra för saniteten, hälsan eller miljön väsentliga anordningar ändras.
                I en detaljplan eller i områdesbestämmelser får kommunen bestämma att åtgärder som annars är undantagna från krav på bygglov ändå ska kräva bygglov i ett visst område.

                Förklaring i vardagligt språk:
                Du behöver i regel inte bygglov för inre ombyggnader som inte påverkar bärande väggar, planlösning i lägenheter eller ventilation. Du behöver inte heller lov för yttre ändringar som inte väsentligt förändrar karaktären. Kommunen kan dock i detaljplanen bestämma att striktare regler gäller i ett visst område — exempelvis i kulturhistoriskt värdefulla miljöer.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 § Plan- och bygglagen (2010:900) — Attefallsåtgärder, komplementbyggnad
                Trots 2 § och 8 § krävs det inte bygglov för att i omedelbar närhet av ett en- eller tvåbostadshus uppföra eller bygga till en komplementbyggnad, om
                1. komplementbyggnadens bruttoarea är högst 15,0 kvadratmeter,
                2. byggnaden inte är högre än 4,0 meter till taknock,
                3. byggnaden har ett avstånd till tomtgränsen om minst 4,5 meter om inte berörda grannar medger annat, och
                4. komplementbyggnaden inte placeras inom ett område med detaljplan som utpekats som särskilt värdefullt.
                Åtgärden ska anmälas till byggnadsnämnden och ett startbesked krävs innan åtgärden påbörjas.

                Förklaring i vardagligt språk:
                Du får uppföra en komplementbyggnad (t.ex. ett förråd, ett garage eller ett gästhus utan fast boende) på max 15 kvm utan bygglov, men du måste göra en anmälan och invänta startbesked. Byggnaden får max vara 4 meter hög och ska vara minst 4,5 meter från grannens tomt (om inte grannen godkänner annat). Reglerna gäller för en- och tvåbostadshus.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 a §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 a § Plan- och bygglagen (2010:900) — Attefallsåtgärder, komplementbostadshus
                Trots 2 § och 8 § krävs det inte bygglov för att i omedelbar närhet av ett en- eller tvåbostadshus uppföra eller bygga till ett komplementbostadshus, om
                1. komplementbostadshusets bruttoarea är högst 30,0 kvadratmeter,
                2. byggnaden inte är högre än 4,0 meter till taknock,
                3. byggnaden har ett avstånd till tomtgränsen om minst 4,5 meter om inte berörda grannar medger annat,
                4. det på tomten bara finns ett en- eller tvåbostadshus, och
                5. komplementbostadshuset inte placeras inom ett område med detaljplan som utpekats som särskilt värdefullt.
                Åtgärden ska anmälas till byggnadsnämnden och ett startbesked krävs innan åtgärden påbörjas.

                Förklaring i vardagligt språk:
                Ett komplementbostadshus är en liten fristående bostad (t.ex. ett gäststuga, ett Attefallshus eller ett "tiny house") på tomten. Du får bygga ett sådant på max 30 kvm utan bygglov, men du behöver göra anmälan och få startbesked. Det räknas som en separat bostad och kan hyras ut. Reglerna gäller om du redan har ett en- eller tvåbostadshus på tomten.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 b §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 b § Plan- och bygglagen (2010:900) — Attefallsåtgärder, tillbyggnad
                Trots 2 § krävs det inte bygglov för att göra högst en tillbyggnad på ett en- eller tvåbostadshus, om tillbyggnaden
                1. har en bruttoarea om högst 15,0 kvadratmeter,
                2. inte sträcker sig högre än bostadshusets taknockshöjd,
                3. har ett avstånd till tomtgränsen om minst 4,5 meter om inte berörda grannar medger annat, och
                4. inte placeras inom ett område med detaljplan som utpekats som särskilt värdefullt.
                Åtgärden ska anmälas till byggnadsnämnden och ett startbesked krävs innan åtgärden påbörjas.

                Förklaring i vardagligt språk:
                Du får bygga till ditt en- eller tvåbostadshus med max 15 kvm utan bygglov. Tilbyggnaden får vara max en gång per fastighet och får inte vara högre än husets befintliga taknock. Du behöver anmäla och invänta startbesked. Vanliga användningsområden är att utöka kök, badrum eller vardagsrum.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 c §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 c § Plan- och bygglagen (2010:900) — Attefallsåtgärder, takkupor
                Trots 2 § krävs det inte bygglov för att på ett en- eller tvåbostadshus uppföra högst två takkupor, om takkuporna
                1. inte innebär ett ingrepp i en bärande konstruktion,
                2. sammanlagt upptar högst halva takfallets längd, och
                3. inte placeras på ett en- eller tvåbostadshus som har en takkupa sedan tidigare.
                Åtgärden ska anmälas till byggnadsnämnden och ett startbesked krävs innan åtgärden påbörjas.

                Förklaring i vardagligt språk:
                Du får sätta upp max två takkupor på ett en- eller tvåbostadshus utan bygglov, om kuporna inte bryter mot bärande konstruktioner och inte upptar mer än halva takets längd. Anmälan och startbesked krävs. Takkupor används ofta för att utnyttja vindsplanet bättre som sovrum eller kontor.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 d §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 d § Plan- och bygglagen (2010:900) — Attefallsåtgärder, ytterligare bostad
                Trots 2 § krävs det inte bygglov för att i ett enbostadshus inreda ytterligare en bostad, om
                1. åtgärden inte kräver att bärande delar berörs på ett sätt som påverkar husets bärförmåga,
                2. åtgärden inte avser ändring av planlösningen om huset innehåller bostadslägenheter, och
                3. åtgärden inte kräver att ventilationssystemet eller andra för saniteten, hälsan eller miljön väsentliga anordningar ändras på ett sätt som kan inverka på hälsa och miljö.
                Åtgärden ska anmälas till byggnadsnämnden och ett startbesked krävs innan åtgärden påbörjas.

                Förklaring i vardagligt språk:
                Du får dela upp ett enbostadshus i två bostäder utan bygglov. Det kräver anmälan och startbesked. Vanligast är att omvandla källare eller övervåning till en separat lägenhet som kan hyras ut som andrahandsbostad.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 e §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 e § Plan- och bygglagen (2010:900) — Attefallsåtgärder, skydd mot grannar
                Åtgärder enligt 4–4 d §§ får inte vidtas utan grannarnas medgivande om åtgärden ska placeras närmare tomtgränsen än 4,5 meter.
                Om de berörda grannarna inte medger att en sådan åtgärd vidtas eller om en tomt saknar direkt angränsande ägare, ska åtgärden prövas av byggnadsnämnden.

                Förklaring i vardagligt språk:
                Alla Attefallsåtgärder (4–4 d §§) kräver grannens medgivande om byggnaden ska placeras närmre än 4,5 meter från tomtgränsen. Vill grannen inte gå med på det, måste du ansöka om vanligt bygglov hos byggnadsnämnden. Det är alltså grannen som kan "veto-a" om du vill bygga alltför nära tomtgränsen.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 4 f §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 4 f § Plan- och bygglagen (2010:900) — Attefallsåtgärder, kulturhistoriskt värdefulla byggnader
                Åtgärder enligt 4–4 d §§ får inte vidtas
                1. på eller i anslutning till en byggnad eller inom ett bebyggelseområde som är särskilt värdefullt från historisk, kulturhistorisk, miljömässig eller konstnärlig synpunkt, eller
                2. inom eller i anslutning till ett område som är av riksintresse för totalförsvaret och inom vilket bostadsbebyggelse inte får uppföras.

                Förklaring i vardagligt språk:
                Om huset eller området är klassat som kulturhistoriskt värdefullt (t.ex. K-märkt, i ett riksintresseområde eller utpekat i detaljplanen som bevarandevärt) får du inte använda Attefalls-undantagen. Då måste du alltid ansöka om vanligt bygglov — och du kan inte alltid räkna med att det beviljas.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 5 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 5 § Plan- och bygglagen (2010:900) — Ekonomibyggnader på landsbygden
                Trots 2 § krävs det inte bygglov för att uppföra, bygga till eller ändra ekonomibyggnader för jordbruk, skogsbruk eller annan liknande näring, om byggnaden
                1. behövs för näringens drift,
                2. inte är en bostad,
                3. inte är avsedd att bli föremål för ny användning inom en överskådlig tid, och
                4. om åtgärden vidtas utanför detaljplan och sammanhållen bebyggelse.

                Förklaring i vardagligt språk:
                Om du bedriver jordbruk, skogsbruk eller liknande näring på landsbygden (utanför detaljplan) får du uppföra ekonomibyggnader — som ladugård, loge, maskinhall eller stall — utan bygglov. Byggnaden måste vara nödvändig för verksamheten och får inte vara en bostad. Kontakta din kommun för att bekräfta vad som gäller i ditt fall.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 6 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 6 § Plan- och bygglagen (2010:900) — Bygglovsfria åtgärder för en- och tvåbostadshus
                Trots 2 § krävs det inte bygglov för att
                1. inom en tomtplats som hör till ett en- eller tvåbostadshus uppföra eller bibehålla skärmtak över uteplatser, altaner, balkonger eller entréer, om skärmtaken tillsammans inte är större än 15,0 kvadratmeter,
                2. i omedelbar närhet av bostadshuset uppföra en friggebod med en bruttoarea om högst 15,0 kvadratmeter och en taknockshöjd om högst 3,0 meter,
                3. anordna en skyddad uteplats med mur eller plank, om muren eller planket mot grannefastigheterna är högst 1,8 meter och inte sträcker sig längre än 3,6 meter från husets fasad,
                4. på ett en- och tvåbostadshus uppföra en liten tillbyggnad i form av en veranda, balkong eller altan, om tillbyggnaden inte innebär att byggnadens bruttoarea ökar med mer än 15 kvadratmeter,
                5. på en- eller tvåbostadshus uppföra en altan eller terrass om den är belägen minst 4,5 m från tomtgränsen eller om närmast berörd granne medger det.

                Förklaring i vardagligt språk:
                För ett- och tvåbostadshus finns en rad bygglovsfria undantag utan krav på anmälan: du får t.ex. sätta upp en friggebod på max 15 kvm (max 3 m hög), ett skärmtak över altanen (max 15 kvm totalt), ett plank eller mur vid uteplats (max 1,8 m hög, max 3,6 m lång), samt bygga en altan eller veranda. Dessa åtgärder kräver inga tillstånd alls — till skillnad från Attefalls-åtgärderna som kräver anmälan.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 7 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 7 § Plan- och bygglagen (2010:900) — Övriga bygglovsfria åtgärder
                Trots 2 § krävs det inte bygglov för att
                1. utföra underhåll av en byggnad,
                2. utföra en åtgärd som avser att förnya eller byta ut ett befintligt fönster, en dörr eller en port, om förnyelsen eller bytet inte väsentligt ändrar fasadens utseende,
                3. uppföra en flaggstång,
                4. uppföra en liten anordning för alarmering och bevakning,
                5. uppföra en liten anordning för elektronisk kommunikation,
                6. uppföra en anordning för solenergianläggning, om anordningen monteras utanpå en byggnads fasad eller tak i ett område som inte är av riksintresse och om anordningen till färg och form anpassas till byggnaden, och
                7. uppföra ett staket, stängsel eller ett plank av annan typ om det är lägre än 1,0 meter.

                Förklaring i vardagligt språk:
                Underhåll av byggnader kräver inget bygglov. Du får byta fönster och dörrar om det inte förändrar fasadens karaktär väsentligt. Du kan sätta upp solpaneler (anpassade i färg och form till byggnaden), en flaggstång, larm och enkla staket under en meter. Kom ihåg att reglerna för antenner, paraboler och skyltar kan skilja sig åt beroende på var du bor.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 8 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 8 § Plan- och bygglagen (2010:900) — Bygglovspliktiga anläggningar
                Det krävs bygglov för att uppföra eller väsentligt ändra
                1. nöjesparker, djurparker, idrottsplatser, skidbackar med liftar, kabinbanor, campingplatser, skjutbanor, hamnar, kajanläggningar, materialgårdar, begravningsplatser, transformatorstationer och liknande anläggningar,
                2. master eller torn för elektronisk kommunikation eller vindkraftverk, och
                3. parkeringsplatser utomhus.

                Förklaring i vardagligt språk:
                Utöver byggnader kräver även en rad anläggningar bygglov — t.ex. stora parkeringsplatser, vindkraftverk, master, djurparker och camping. En parkeringsplats i privat syfte på tomten kräver ofta inte bygglov, men kontrollera alltid med kommunen.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 10 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 10 § Plan- och bygglagen (2010:900) — Rivningslov
                Inom ett område med detaljplan krävs det rivningslov för att riva en byggnad eller en del av en byggnad.
                Kommunen får i detaljplanen bestämma att rivningslov krävs även utanför ett område med detaljplan eller utanför sammanhållen bebyggelse.
                Det krävs inte rivningslov om byggnaden eller byggnadsdelen får uppföras utan bygglov.

                Förklaring i vardagligt språk:
                Om du ska riva ett hus eller en byggnadsdel inom detaljplanerat område behöver du rivningslov. Utanför detaljplan krävs det normalt inte rivningslov, men kommunen kan ha bestämt annat. Du behöver alltid ha ett startbesked och slutbesked, och rivningsmaterial ska omhändertas på rätt sätt.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 11–12 §§",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 11 § Plan- och bygglagen (2010:900) — Marklov (schaktning och fyllning)
                Inom ett område med detaljplan krävs det marklov för schaktning och fyllning, om åtgärden innebär att marknivån avsevärt förändras.

                9 kap. 12 § Plan- och bygglagen (2010:900) — Marklov (trädfällning m.m.)
                Inom ett område med detaljplan krävs det marklov för att fälla träd eller plantera eller fälla skog, om kommunen i detaljplanen har bestämt det.

                Förklaring i vardagligt språk:
                Marklov krävs om du inom ett detaljplanelagt område vill schakta, fylla upp eller väsentligt förändra marknivån. Kommunen kan även kräva marklov för trädfällning — kontrollera detaljplanen för din fastighet. Att bygga en pool eller anlägga en terrass kan kräva marklov beroende på hur mycket du behöver gräva.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 13 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 13 § Plan- och bygglagen (2010:900) — Anmälningsplikt
                Det krävs en anmälan för åtgärder som
                1. avser rivning av en byggnad eller en del av en byggnad som inte kräver rivningslov,
                2. avser en ändring av en byggnad som kräver att bärande delar berörs eller att planlösningen i en bostad påverkas,
                3. innebär installation eller väsentlig ändring av hissar, eldstäder, rökkanaler eller anordningar för ventilation i byggnader,
                4. avser åtgärder som vid nybyggnad kräver ett enkelt planförfarande,
                5. avser installation eller väsentlig ändring av anordningar för vatten och avlopp, och
                6. avser de åtgärder som anges i 4–4 d §§ (Attefallsåtgärder).

                Förklaring i vardagligt språk:
                Även om du inte behöver bygglov kan du behöva göra en anmälan. Anmälan krävs bl.a. för: Attefallsåtgärder, att riva byggnader utanför detaljplan, ändring av bärande konstruktioner, installation av kamin, eldstad eller ny ventilation, installation av vatten och avlopp. Du måste vänta på startbesked innan du börjar bygga.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 14 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 14 § Plan- och bygglagen (2010:900) — Anmälan och startbesked
                En anmälan ska göras skriftligen till byggnadsnämnden i god tid innan den anmälningspliktiga åtgärden påbörjas.
                Av anmälan ska framgå
                1. vem som avser att vidta åtgärden,
                2. vilken fastighet åtgärden avser, och
                3. vad åtgärden innebär.
                Åtgärden får inte påbörjas innan byggnadsnämnden gett ett startbesked.
                En anmälan är giltig i två år från den dag anmälan kom in till byggnadsnämnden.

                Förklaring i vardagligt språk:
                Innan du börjar med en anmälningspliktig åtgärd (t.ex. Attefall) måste du lämna in en skriftlig anmälan. Du får inte börja bygga förrän du har fått ett startbesked från kommunen. Anmälan är giltig i 2 år — om du inte börjat inom den tiden måste du göra en ny anmälan.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 16 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 16 § Plan- och bygglagen (2010:900) — Ansökan om bygglov
                En ansökan om lov ska vara skriftlig och innehålla de uppgifter och handlingar som är av betydelse för prövningen. Vilka uppgifter och handlingar som krävs för olika typer av lovansökningar framgår av föreskrifter meddelade med stöd av denna lag.
                En ansökan om bygglov för en åtgärd som avser ett en- eller tvåbostadshus eller en tillhörande åtgärd ska innehålla uppgift om vem som ska vara kontrollansvarig om en sådan ska utses.

                Förklaring i vardagligt språk:
                En bygglovsansökan ska vara skriftlig och innehålla ritningar, situationsplan, fasadritningar och planritningar. För småhus behöver du även ange vem som ska vara kontrollansvarig. Kommunen kan ha egna krav på vilka handlingar som ska lämnas in — titta på din kommuns hemsida för den exakta checklistan.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 17 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 17 § Plan- och bygglagen (2010:900) — Förhandsbesked
                Den som avser att vidta en bygglovsåtgärd får ansöka om ett förhandsbesked om åtgärden kan tillåtas på den sökta platsen. Ansökan om förhandsbesked ska vara skriftlig och uppfylla de krav som framgår av 16 §.
                Ett positivt förhandsbesked innebär att åtgärden kan tillåtas på den avsedda platsen. Förhandsbeskedet är bindande vid prövning av en ansökan om bygglov som görs inom två år från den dag förhandsbeskedet vann laga kraft.

                Förklaring i vardagligt språk:
                Förhandsbesked är ett "prova-dig-fram"-tillstånd: du kan fråga kommunen om ett projekt i princip kan godkännas på platsen, innan du lägger ner pengar på fullständiga ritningar. Ett positivt förhandsbesked är bindande i 2 år och innebär att du kan gå vidare med fullständig bygglovsansökan med rimlig säkerhet. Kostnaden för förhandsbesked är lägre än för ett fullständigt bygglov.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 20 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 20 § Plan- och bygglagen (2010:900) — Handläggningstid
                Byggnadsnämnden ska handlägga ärenden om lov och förhandsbesked skyndsamt. Nämnden ska meddela sitt beslut inom tio veckor från det att ansökan kom in till nämnden, om inte ansökan är ofullständig.
                Om ansökan är ofullständig ska nämnden snarast meddela sökanden om detta och om vilka kompletteringar som behövs. Tidsfristen på tio veckor börjar löpa från det att en fullständig ansökan kommit in.
                Tidsfristen kan förlängas med tio veckor, om ansökan kräver mer ingående utredning.

                Förklaring i vardagligt språk:
                Kommunen ska fatta beslut om bygglov inom 10 veckor från att du lämnat in en komplett ansökan. Om ansökan är ofullständig börjar tidsfristen inte löpa förrän du kompletterat. Vid mer komplicerade ärenden kan handläggningstiden förlängas med ytterligare 10 veckor — dvs. max 20 veckor totalt. Om kommunen inte håller tidsfristen kan du anmäla dröjsmålet.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 22 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 22 § Plan- och bygglagen (2010:900) — Komplettering av ansökan
                Om en ansökan om lov eller förhandsbesked är ofullständig, ska byggnadsnämnden förelägga sökanden att inom en viss tid komplettera ansökan.
                Om sökanden inte kompletterar ansökan inom angiven tid, får nämnden avvisa ansökan.

                Förklaring i vardagligt språk:
                Om kommunen anser att din bygglovsansökan är ofullständig ska de kontakta dig och berätta vilka handlingar som saknas. Du får då en tidsfrist för att komplettera. Om du inte kompletterar i tid kan ansökan avvisas — och du måste börja om med en ny ansökan och betala avgiften igen.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 25 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 25 § Plan- och bygglagen (2010:900) — Underrättelse till grannar
                Innan byggnadsnämnden beslutar om lov eller förhandsbesked ska nämnden i de fall som avses i 26 §, ge dem som avses i 26 § tillfälle att yttra sig, om åtgärden avviker från detaljplanen eller om den åtgärd som lovansökan avser kan antas påverka omgivningen utöver vad som är normalt för det aktuella ändamålet.
                Underrättelse behöver inte ske om berörda grannars medgivande till åtgärden har lämnats skriftligen.

                Förklaring i vardagligt språk:
                Om ditt byggprojekt avviker från detaljplanen eller kan påverka grannarna mer än normalt, måste kommunen underrätta berörda grannar och ge dem möjlighet att yttra sig. Grannarna har normalt 3–4 veckor på sig att komma med synpunkter. Om grannarna redan skriftligen har gett sitt medgivande behöver kommunen inte underrätta dem separat.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 30 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 30 § Plan- och bygglagen (2010:900) — Förutsättningar för bygglov inom detaljplan
                Bygglov ska ges för en åtgärd inom ett område med detaljplan, om åtgärden
                1. är förenlig med detaljplanen,
                2. inte strider mot sådana bestämmelser om utformning som finns i 8 kap. och inte heller mot sådana tekniska egenskapskrav som finns i lagen (1994:847) om tekniska egenskapskrav på byggnadsverk m.m.,
                3. uppfyller kraven i 2 kap. 6 § första stycket 1 och 5, 6 § tredje stycket, 8 § och 9 § i fråga om det som byggnadsverket ska användas till och i förhållande till dess omgivning, och
                4. uppfyller kraven i 8 kap. 1–3 §§.
                Om åtgärden avviker från detaljplanen ska ansökan avslås, om inte avvikelsen är liten (se 31 a §).

                Förklaring i vardagligt språk:
                Inom ett detaljplanelagt område ska bygglov beviljas om projektet följer detaljplanen och uppfyller tekniska krav och miljöhänsyn. Om ditt projekt strider mot detaljplanen (t.ex. bygger för högt eller för nära tomtgränsen jämfört med vad planen tillåter) ska ansökan avslås — om inte avvikelsen är liten och kommunen kan göra ett undantag (se 31 a §).
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 31 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 31 § Plan- och bygglagen (2010:900) — Förutsättningar för bygglov utanför detaljplan
                Bygglov ska ges för en åtgärd utanför ett område med detaljplan, om åtgärden
                1. uppfyller kraven i 2 kap. 2–5 §§ och 6 § första stycket 1 och 5, 6 § tredje stycket, 8 § och 9 §,
                2. inte strider mot områdesbestämmelser,
                3. inte innebär att ett olägligt byggnadsverk uppförs, och
                4. uppfyller kraven i 8 kap. 1–3 §§.
                Utanför sammanhållen bebyggelse krävs dessutom att platsen är lämplig för ändamålet med hänsyn till dess beskaffenhet och förhållandena i övrigt.

                Förklaring i vardagligt språk:
                Utanför detaljplanelagt område (t.ex. ute på landsbygden) ges bygglov om projektet är lämpligt på platsen, inte strider mot eventuella områdesbestämmelser och uppfyller tekniska krav. Bedömningen är mer individuell och tar hänsyn till platsens förutsättningar, infrastruktur, vatten och avlopp m.m.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 31 a–31 c §§",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 31 a § Plan- och bygglagen (2010:900) — Liten avvikelse från detaljplan
                Om en åtgärd avviker från en detaljplan, ska bygglov ges för åtgärden, om avvikelsen är liten och förenlig med detaljplanens syfte och om
                1. åtgärden uppfyller förutsättningarna i 30 § 2–4, och
                2. grannarna inte har berättigade invändningar mot avvikelsen.

                9 kap. 31 b § Plan- och bygglagen (2010:900)
                Om en åtgärd avviker från detaljplanen och avvikelsen inte kan anses liten ska bygglov vägras.

                9 kap. 31 c § Plan- och bygglagen (2010:900) — Sammantagen avvikelse
                Vid prövningen av om en avvikelse är liten ska hänsyn tas till samtliga avvikelser på fastigheten och i omgivningen som har medgetts för åtgärder som strider mot detaljplanen.

                Förklaring i vardagligt språk:
                Kommunen kan ibland ge bygglov trots att projektet strider mot detaljplanen, om avvikelsen är liten och grannarna inte har befogade invändningar. Exempel: bygga 10 cm för nära tomtgränsen jämfört med vad planen tillåter kan vara en liten avvikelse. Ju fler avvikelser som redan finns på fastigheten, desto svårare att få ny avvikelse beviljad (31 c §).
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 32 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 32 § Plan- och bygglagen (2010:900) — Förutsättningar för rivningslov
                Rivningslov ska ges, om det inte finns en bestämmelse i en detaljplan om att byggnaden inte får rivas och byggnaden inte är en sådan byggnad som avses i 8 kap. 13 §.
                Av bestämmelserna i 8 kap. 13 § framgår att byggnader inte får förvanskas.

                Förklaring i vardagligt språk:
                Rivningslov ska normalt beviljas om det inte finns ett bevarandekrav i detaljplanen och byggnaden inte är kulturhistoriskt värdefull (q-märkt eller liknande). Om kommunen har bestämt i detaljplanen att en byggnad ska bevaras får du inte riva den.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 33 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 33 § Plan- och bygglagen (2010:900) — Tidsbegränsat bygglov
                Bygglov får ges för en åtgärd som avviker från en detaljplan, om sökanden begär det och åtgärden ska pågå under en begränsad tid.
                Ett tidsbegränsat bygglov ska förenas med ett villkor om att åtgärden ska upphöra och att den mark och de anläggningar som använts för åtgärden ska återställas inom en viss angiven tid.
                Tillståndet får ges för högst 10 år. Tillståndet får förnyas, om den sammanlagda tillståndstiden inte överstiger 15 år.

                Förklaring i vardagligt språk:
                Tidsbegränsat bygglov är ett tillfälligt tillstånd — t.ex. för en tillfällig paviljong, ett marknads-tält eller en byggbod. Det kan ges trots att projektet avviker från detaljplanen, men du måste ta bort allting och återställa platsen när tillståndet löper ut. Maximal tid är 10 år med möjlighet till förlängning (totalt max 15 år).
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 34 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 34 § Plan- och bygglagen (2010:900) — Säsongslov
                Bygglov för säsongsanvändning av mark, byggnader och anläggningar får ges om det är lämpligt med hänsyn till de intressen som avses i 2 kap.

                Förklaring i vardagligt språk:
                Säsongslov är ett tidsbegränsat lov för säsongsbaserad verksamhet, t.ex. en utesäsong för en restaurang, ett säsongskafé eller en temporär anläggning. Tillståndet avser en återkommande period varje år och är mer flexibelt än ett tidsbegränsat bygglov.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 35 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 35 § Plan- och bygglagen (2010:900) — Bygglov för åtgärd som påbörjats utan lov
                Bygglov får ges i efterhand för en åtgärd som har vidtagits utan att bygglov beviljats, om förutsättningarna för lov är uppfyllda och åtgärden uppfyller de krav som gällde vid den tidpunkt då åtgärden vidtogs.

                Förklaring i vardagligt språk:
                Det är möjligt att i efterhand ansöka om bygglov för något som byggts utan tillstånd (s.k. "efterhandslov"), om åtgärden faktiskt uppfyller de krav som gällde när den utfördes. Observera att du riskerar sanktionsavgift för att ha börjat bygga utan tillstånd — efterhandslov undanröjer inte den avgiften automatiskt.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 40 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 40 § Plan- och bygglagen (2010:900) — Innehållet i beslut om bygglov
                I ett beslut om att ge bygglov ska det anges
                1. vad åtgärden avser och vilka handlingar som ligger till grund för beslutet,
                2. om det krävs en kontrollansvarig och i så fall vem som är utsedd,
                3. om det krävs tekniskt samråd,
                4. om lovet har beviljats med stöd av en avvikelse från en detaljplan,
                5. att lovet förfaller om åtgärden inte har påbörjats inom två år och avslutats inom fem år från den dag beslutet vann laga kraft, och
                6. att beslutet inte innebär en rätt att påbörja åtgärden innan startbesked har getts.

                Förklaring i vardagligt språk:
                Bygglovsbeslutet ska tydligt ange vad som lovats, vem som är kontrollansvarig, om tekniskt samråd krävs och hur länge lovet gäller. Det ska också stå att du inte får börja bygga innan startbesked ges — även om du har bygglovet i handen.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 41 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 41 § Plan- och bygglagen (2010:900) — Delgivning
                Byggnadsnämnden ska skicka sitt beslut om lov eller förhandsbesked till sökanden och till dem som har getts tillfälle att yttra sig. Nämnden ska kungöra beslutet i Post- och Inrikes Tidningar.
                Nämnden ska underrätta berörda fastighetsägare om beslutet.

                Förklaring i vardagligt språk:
                När kommunen fattat beslut om bygglov ska de skicka beslutet till dig och till alla grannar som har fått yttra sig. Beslutet kungörs också i Post- och Inrikes Tidningar, vilket gör att det kan överklagas under en viss tid. Grannarna kan alltså klaga på ditt bygglov inom överklagandetiden.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 42 a §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 42 a § Plan- och bygglagen (2010:900) — Verkställbarhet
                Ett beslut om bygglov som inte har överklagats och vunnit laga kraft får verkställas fyra veckor efter det att beslutet har kungjorts i Post- och Inrikes Tidningar.

                Förklaring i vardagligt språk:
                Även om ditt bygglov inte överklagats måste du vänta 4 veckor efter att beslutet har kungjorts i Post- och Inrikes Tidningar innan du kan börja bygga. Under dessa 4 veckor har grannar och andra möjlighet att överklaga beslutet. Om du börjar bygga för tidigt riskerar du att behöva riva det du byggt om beslutet överklagas och upphävs.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL 9 kap. 43 §",
            Municipality: null,
            Content: """
                Lagtext:
                9 kap. 43 § Plan- och bygglagen (2010:900) — Bygglovets giltighet
                Ett bygglov upphör att gälla, om den åtgärd som lovet avser
                1. inte har påbörjats inom två år från den dag beslutet vann laga kraft, eller
                2. inte har avslutats inom fem år från den dag beslutet vann laga kraft.

                Förklaring i vardagligt språk:
                Ditt bygglov gäller i max 5 år — men du måste börja bygga inom 2 år. Om du inte påbörjar arbetet inom 2 år förfaller lovet och du behöver ansöka om ett nytt. Om bygget är påbörjat men inte klart efter 5 år förfaller det också. Tänk på att du behöver slutbesked för att formellt avsluta bygget.
                """),
    };
}
