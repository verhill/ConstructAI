using ConstructAI.Domain.Enums;

namespace ConstructAI.Api.BuildingPermit.Seed;

/// <summary>
/// Seed-data med pedagogiska översikter av bygglovsprocessen och relaterade regler.
/// Hjälper semantisk sökning att matcha vardagliga frågor mot formell lagtext.
/// </summary>
internal static class PblAllmant
{
    public static IReadOnlyList<KnowledgeSeedItem> Items { get; } = new List<KnowledgeSeedItem>
    {
        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — bygglovsprocess",
            Municipality: null,
            Content: """
                Bygglovsprocessen — så går det till
                (Källa: Plan- och bygglagen 2010:900, kap. 9)

                Steg 1: Kontrollera om åtgärden kräver bygglov, anmälan eller inget alls
                Alla åtgärder faller i en av tre kategorier:
                a) Kräver bygglov (PBL 9 kap. 2 §) — t.ex. ny byggnad, tillbyggnad, ändrad användning
                b) Kräver bara anmälan (PBL 9 kap. 13 §) — t.ex. Attefallsåtgärder, inre ombyggnad
                c) Kräver varken lov eller anmälan — t.ex. friggebod, underhåll, byte av fönster

                Steg 2: Kontrollera detaljplanen
                Ta fram din fastighets detaljplan på kommunens webbplats eller via lantmäteriet.se.
                Kontrollera: tillåten bygghöjd, tillåten byggnadsarea (%), avstånd till tomtgräns,
                eventuella rivningsförbud (q-märkning) och skyddsbestämmelser.

                Steg 3: Förbered ansökan
                En fullständig bygglovsansökan innehåller normalt:
                - Situationsplan (tomt uppifrån med befintliga och planerade byggnader)
                - Planritning (våningsplan)
                - Fasadritning (alla fasader)
                - Sektionsritning (genomskärning)
                - Eventuellt: markplaneringsritning, konstruktionsritning
                - Angivande av kontrollansvarig (för de flesta åtgärder på småhus)

                Steg 4: Lämna in ansökan
                Lämna in till kommunens byggnadsnämnd. De flesta kommuner har e-tjänst för detta.

                Steg 5: Handläggning
                Kommunen ska fatta beslut inom 10 veckor (PBL 9 kap. 20 §).
                Grannar underrättas om projektet avviker från plan eller påverkar omgivningen (PBL 9 kap. 25 §).

                Steg 6: Startbesked
                Även med beviljat bygglov får du inte börja bygga förrän du fått startbesked.
                Tekniskt samråd kan krävas för att gå igenom kontrollplanen.

                Steg 7: Bygg
                Du kan börja bygga efter startbesked. Kommunen kan kräva kontrollbesök under bygget.

                Steg 8: Slutbesked
                När bygget är klart ska kontrollansvarig intyga att allt är utfört enligt planen.
                Kommunen ger slutbesked — du får inte använda byggnaden (flytta in) förrän slutbesked är utfärdat.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — bygglov anmälan eller varken",
            Municipality: null,
            Content: """
                När behövs bygglov, anmälan eller varken eller?
                (Källa: Plan- och bygglagen 2010:900, kap. 9)

                KRÄVER BYGGLOV (PBL 9 kap. 2 §):
                - Uppföra ny byggnad (hus, garage, carport om det är en byggnad)
                - Bygga till befintlig byggnad mer än vad Attefall tillåter
                - Ändra användning (t.ex. kontor till bostad, bostad till restaurang)
                - Ändra fasad, tak eller yttre utseende i kulturhistoriskt område
                - Sätta upp skyltar och ljusanordningar (i de flesta fall)
                - Parkering för mer än några fordon (ej privatbostad)
                - Vindkraftverk och master

                KRÄVER ANMÄLAN (PBL 9 kap. 13 §) — INGET BYGGLOV, MEN STARTBESKED KRÄVS:
                - Attefallsåtgärder: komplementbyggnad upp till 15 kvm (4 §)
                - Attefallsåtgärder: komplementbostadshus upp till 30 kvm (4 a §)
                - Attefallsåtgärder: tillbyggnad upp till 15 kvm (4 b §)
                - Attefallsåtgärder: takkupor max 2 st (4 c §)
                - Attefallsåtgärder: inreda ytterligare bostad (4 d §)
                - Installation av eldstad/kamin (9 kap. 13 §)
                - Installation av ventilationsanläggning (9 kap. 13 §)
                - Installation av vatten och avlopp (9 kap. 13 §)
                - Ändring av bärande konstruktion (9 kap. 13 §)
                - Rivning utanför detaljplan (9 kap. 13 §)

                KRÄVER VARKEN LOV ELLER ANMÄLAN (PBL 9 kap. 6-7 §§):
                - Friggebod max 15 kvm och max 3,0 m hög, nära huvudbyggnaden
                - Skärmtak vid altan, balkong eller entré upp till 15 kvm
                - Mur eller plank vid uteplats (max 1,8 m hög, max 3,6 m lång)
                - Solpaneler på fasad eller tak (anpassade till byggnaden)
                - Underhåll och målning i samma färg
                - Byte av fönster/dörrar om utseendet inte väsentligt ändras
                - Flaggstång
                - Staket/stängsel under 1,0 m
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — bygglov marklov rivningslov",
            Municipality: null,
            Content: """
                Skillnaden mellan bygglov, marklov och rivningslov
                (Källa: Plan- och bygglagen 2010:900, kap. 9)

                BYGGLOV (PBL 9 kap. 2 §):
                Behövs för att uppföra, bygga till eller ändra en byggnad eller anläggning.
                Även för ändring av användningsändamål.
                Exempel: nybyggnad av hus, tillbyggnad av garage, omvandla bostad till lokal.

                RIVNINGSLOV (PBL 9 kap. 10 §):
                Behövs för att riva en byggnad eller del av byggnad inom detaljplan.
                Kommunen kan begränsa rivning om byggnaden är kulturhistoriskt värdefull (q-märkt).
                Utanför detaljplan behövs normalt inte rivningslov men anmälan kan krävas.
                Obs: Du behöver alltid startbesked och slutbesked även för rivning.

                MARKLOV (PBL 9 kap. 11–12 §§):
                Behövs för schaktning, fyllning och markförändringar som avsevärt ändrar marknivån.
                Gäller inom detaljplan. Kommunen kan i detaljplan kräva marklov för trädfällning.
                Exempel: Schaktning för pool, terrass, eller stora markarbeten i samband med nybyggnad.

                FÖRHANDSBESKED (PBL 9 kap. 17 §):
                Inte ett lov i sig, men en förprövning om ett projekt i princip kan godkännas.
                Bindande i 2 år om positivt. Bra att söka vid obebyggda tomter utanför detaljplan.

                Ofta behövs FLERA lov för samma projekt:
                - Rivningslov för att riva det gamla
                - Marklov för att schakta
                - Bygglov för det nya
                Kommunen kan normalt handlägga dessa ihop.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — Attefallsåtgärder",
            Municipality: null,
            Content: """
                Attefallsåtgärder — vad är det och vad får man göra?
                (Källa: Plan- och bygglagen 9 kap. 4–4 f §§, gäller en- och tvåbostadshus)

                Attefallsåtgärder är en grupp åtgärder som inte kräver bygglov men kräver anmälan och startbesked.
                Reglerna gäller ENBART för en- och tvåbostadshus (villor, parhus, radhus, kedjehus).
                De gäller INTE för flerbostadshus, fritidshus med fler ägare eller kommersiella fastigheter.

                1. KOMPLEMENTBYGGNAD — max 15 kvm (PBL 9:4)
                   Förråd, garage, carport, gäststuga utan fast boende, verkstad.
                   Krav: max 4,0 m nockhöjd, 4,5 m från tomtgräns (grannens medgivande annars).
                   Obs: Friggeboden (max 15 kvm, max 3 m) kräver INTE ens anmälan.

                2. KOMPLEMENTBOSTADSHUS — max 30 kvm (PBL 9:4 a)
                   Fristående bostad — "Attefallshus", gäststuga med fast boende, andrahandslägenhet.
                   Krav: max 4,0 m nockhöjd, 4,5 m från tomtgräns, bara ett komplementbostadshus per fastighet.

                3. TILLBYGGNAD — max 15 kvm (PBL 9:4 b)
                   Utöka befintligt hus med ett rum, ett utökat kök, ett garage etc.
                   Krav: inte högre än befintlig taknock, 4,5 m från tomtgräns, max EN tillbyggnad.

                4. TAKKUPOR — max 2 st (PBL 9:4 c)
                   Kupor i taket, t.ex. för att inreda vind som sovrum.
                   Krav: inte röra bärande konstruktion, kuporna upptar max halva takets längd.

                5. YTTERLIGARE BOSTAD (PBL 9:4 d)
                   Dela upp enbostadshus i 2 bostäder, t.ex. källare eller övervåning.
                   Krav: inte röra bärande konstruktion, ingen ändring av lägenhetsindelning.

                GEMENSAMMA KRAV FÖR ALLA ATTEFALLSÅTGÄRDER:
                - Anmälan till byggnadsnämnden (du måste skicka in handlingar)
                - Invänta startbesked — får INTE börja bygga utan det
                - Gäller INTE i kulturhistoriskt värdefulla byggnader eller riksintresseområden (4 f §)
                - Grannens medgivande krävs om närmre än 4,5 m från tomtgräns (4 e §)
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — kostnad bygglov",
            Municipality: null,
            Content: """
                Vad kostar ett bygglov?
                (Källa: Plan- och bygglagen 2010:900, kommunernas taxor)

                Bygglovsavgifterna sätts av varje kommun och varierar kraftigt. Det finns INGA nationella priser — varje kommunfullmäktige beslutar om sin taxa.

                Principerna för beräkning:
                Avgiften baseras normalt på:
                1. Åtgärdens art och komplexitet
                2. Bruttoarean (BTA) på det som byggs
                3. Kommunens timtaxa för handläggning

                Typiska kostnadsintervall (ungefärliga riktmärken, varierar kraftigt):
                - Attefall-anmälan (t.ex. friggebod, takkupa): 2 000–7 000 kr
                - Tillbyggnad enbostadshus (15–50 kvm): 5 000–20 000 kr
                - Nytt enbostadshus (ca 150 kvm): 15 000–60 000 kr
                - Rivningslov: 2 000–8 000 kr
                - Förhandsbesked: 3 000–15 000 kr
                - Marklov: 2 000–10 000 kr

                Andra kostnadsposter:
                - Kontrollansvarig (KA): 10 000–40 000 kr beroende på projekt
                - Konstruktionsritningar: 5 000–30 000 kr
                - Tekniska samråd och slutbesked ingår normalt i bygglovsavgiften

                Viktigt: Be din kommun om en prisuppskattning innan du ansöker.
                Kontrollera din kommuns taxedokument på kommunens hemsida.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — bygga utan bygglov",
            Municipality: null,
            Content: """
                Vad händer om man bygger utan bygglov?
                (Källa: Plan- och bygglagen 2010:900, kap. 11)

                Att vidta bygglovspliktiga åtgärder utan tillstånd är ett brott mot plan- och bygglagen.
                Kommunen (byggnadsnämnden) ska agera och kan vidta följande åtgärder:

                1. SANKTIONSAVGIFT (PBL 11 kap. 51–60 §§)
                Kommunen ska ta ut en byggsanktionsavgift. Avgiften är schablonmässigt beräknad
                och kan uppgå till mångdubbel den normala bygglovsavgiften.
                Sanktionsavgiften ska betalas oavsett om du visste om kravet eller inte.
                Betalningsansvaret kan även gälla fastighetsägare som köpt huset i efterhand.

                2. FÖRELÄGGANDE OM RÄTTELSE (PBL 11 kap. 20 §)
                Kommunen kan förelägga om att riva byggnaden eller återställa platsen.
                Du kan föreläggas att ansöka om bygglov i efterhand — om kraven är uppfyllda kan lovet ges (PBL 9:35).
                Om du inte följer föreläggandet kan kommunen ansöka om handräckning hos kronofogden.

                3. FÖRBUD MOT FORTSATT ARBETE
                Kommunen kan stoppa pågående byggnation som saknar tillstånd.

                EFTERHANDSLOV:
                Du kan ansöka om bygglov i efterhand (PBL 9 kap. 35 §) om projektet uppfyller gällande krav.
                Sanktionsavgiften undanröjs INTE av att du beviljats efterhandslov — du måste betala den ändå.

                PRAKTISK KONSEKVENS:
                En olovlig byggnad (s.k. "svartbygge") kan orsaka problem vid försäljning av fastigheten.
                Banker kan vägra belåna en fastighet med olovliga byggnader.
                Mäklare är skyldiga att upplysa om kända olovliga byggnader.
                """),

        new(
            SourceType: KnowledgeSourceType.PBL,
            SourceReference: "PBL allmän översikt — handläggningstid",
            Municipality: null,
            Content: """
                Hur lång tid tar ett bygglov?
                (Källa: Plan- och bygglagen 2010:900, 9 kap. 20 §)

                LAGSTADGAD TIDSGRÄNS:
                Kommunen ska fatta beslut om bygglov inom 10 veckor från det att en fullständig ansökan kommit in (PBL 9 kap. 20 §). Om ansökan är ofullständig börjar fristen inte löpa förrän du kompletterat.

                FÖRLÄNGNING:
                Om ärendet kräver mer ingående utredning får kommunen förlänga fristen med ytterligare 10 veckor — alltså max 20 veckor totalt.

                VÄNTETIDER UTÖVER HANDLÄGGNINGSTIDEN:
                - Grannar har normalt 3–4 veckor på sig att yttra sig
                - Efter beslut: 4 veckors väntetid innan verkställbarhet (PBL 9 kap. 42 a §)
                - Under överklagandetiden kan beslut inte verkställas om överklagande inkommer

                REALISTISK TIDSPLAN FÖR ETT TYPISKT ENBOSTADSHUS-PROJEKT:
                1. Ansökan inkommer → komplett → frist börjar (dag 0)
                2. Grannremiss om nödvändigt (vecka 2–5)
                3. Beslut om bygglov (vecka 6–10)
                4. Kungöring i Post- och Inrikes Tidningar + 4 veckors väntetid
                5. Startbesked efter tekniskt samråd (ytterligare 1–2 veckor)
                Total tid från ansökan till startbesked: ofta 3–5 månader

                OM KOMMUNEN MISSAR FRISTEN:
                Du kan begära att länsstyrelsen prövar om dröjsmålet är oacceptabelt.
                Kommunen kan behöva betala avgifter vid onödigt dröjsmål.

                ATTEFALLSANMÄLAN:
                Anmälan ska handläggas skyndsamt. Startbesked inom 4–6 veckor är normalt.
                """),
    };
}
