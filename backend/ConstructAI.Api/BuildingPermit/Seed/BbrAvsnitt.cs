using ConstructAI.Domain.Enums;

namespace ConstructAI.Api.Seed.BuildingPermit;

/// <summary>
/// Seed-data för Boverkets byggregler (BBR), BFS 2011:6 med ändringar.
/// Innehåller sammanfattningar av relevanta avsnitt för bygglovsprövning.
/// Verifiera alltid aktuell lydelse på boverket.se.
/// </summary>
internal static class BbrAvsnitt
{
    public static IReadOnlyList<KnowledgeSeedItem> Items { get; } = new List<KnowledgeSeedItem>
    {
        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 3:1",
            Municipality: null,
            Content: """
                BBR avsnitt 3:1 — Tillgänglighet och användbarhet, allmänt
                (Boverkets byggregler, BFS 2011:6 med ändringar)

                Byggnader ska vara tillgängliga och användbara för personer med nedsatt rörelse- eller orienteringsförmåga. Kraven gäller nybyggnad och vid ändring av byggnader.

                Allmänna råd:
                Tillgänglighets- och användbarhetsreglerna syftar till att byggnader ska kunna användas av alla, oavsett funktionsförmåga. Reglerna anger krav på bl.a.:
                - Nivåskillnader och lutningar vid entréer
                - Dörröppningar med tillräcklig fri bredd (normalt minst 0,80 m)
                - Hissar och ramper vid nivåskillnader
                - Tydlig skyltning och kontrastmarkeringar för synskadade
                - Manöverdon och handtag på lämplig höjd

                Kraven i avsnitt 3 gäller nybyggnad. Vid ombyggnad tillämpas reglerna i den utsträckning som är skäligt med hänsyn till åtgärdens art och byggnadens förutsättningar (jfr PBL 8 kap. 7 §).

                Förklaring i vardagligt språk:
                Alla nya byggnader ska vara tillgängliga för rörelsehindrade och synskadade. Det innebär krav på ramper, hissar, tillräckligt breda dörrar och kontrastmarkeringar. Vid renovering av äldre byggnader gäller kraven i rimlig utsträckning — kommunen bedömer vad som är skäligt.
                """),

        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 3:2",
            Municipality: null,
            Content: """
                BBR avsnitt 3:2 — Tillgänglighet och användbarhet i bostäder
                (Boverkets byggregler, BFS 2011:6 med ändringar)

                Bostäder ska vara tillgängliga och användbara för personer med nedsatt rörelse- eller orienteringsförmåga. Kraven gäller för alla lägenheter i flerbostadshus och för entréplan i en- och tvåbostadshus.

                Krav:
                3:211 Bostadens entré: Entrén till en bostad ska utformas så att en rullstolsburen person kan komma in. Dörröppningen ska ha en fri bredd om minst 0,80 m.

                3:22 Hygienrum: I bostäder med fler än ett rum och kök ska minst ett hygienrum (badrum/toalett) vara tillgängligt. Hygienrummet ska ha tillräckligt rörelseutrymme för rullstol.

                3:23 Kök och allrum: Kök och allrum ska utformas så att det är möjligt att förflytta sig med rullstol.

                3:25 Manöverdon: Strömbrytare, dörrhandtag och liknande manöverdon ska placeras på en höjd av 0,80–1,10 m.

                Förklaring i vardagligt språk:
                Nya bostäder (och entréplan i småhus) ska vara tillgängliga för rullstolsanvändare. Det innebär breda dörrar (min 80 cm fri bredd), tillgängligt badrum och kök, och att strömbrytare sitter på rätt höjd. Dessa krav kontrolleras vid bygglovet och tekniska samrådet.
                """),

        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 3:5",
            Municipality: null,
            Content: """
                BBR avsnitt 3:5 — Rumshöjd
                (Boverkets byggregler, BFS 2011:6 med ändringar)

                Bostäder ska ha tillräcklig rumshöjd. Rumshöjden mäts som fri höjd från golv till tak.

                Krav:
                3:51 Bostäder: Rumshöjden i ett bostadsrum ska vara lägst 2,40 m. I rum med snedtak eller lutande tak ska minst hälften av golvytan ha denna minsta höjd.

                3:52 Lokaler: Rumshöjden i lokaler ska vara lägst 2,70 m eller den höjd som krävs med hänsyn till lokalens användning.

                3:53 Garage: Fri höjd i gångbanor och körfält ska vara lägst 2,00 m respektive 2,20 m.

                Allmänna råd:
                I samband med inredning av vindsplan (t.ex. Attefallstakkupor) bör minst hälften av golvytan i sovrummet ha en fri höjd om minst 2,40 m för att räknas som ett bostadsrum.

                Förklaring i vardagligt språk:
                Minsta rumshöjd i bostäder är 2,40 meter. Om du inreder ett vindsplan (t.ex. i samband med Attefall-takkupor) gäller att minst hälften av golvytan ska ha denna höjd. I lokaler för verksamhet är minimikravet 2,70 meter. Lägre takhöjd godkänns inte som bostadsrum.
                """),

        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 5:1",
            Municipality: null,
            Content: """
                BBR avsnitt 5:1 — Brandskydd, allmänna regler
                (Boverkets byggregler, BFS 2011:6 med ändringar)

                Byggnader ska utformas och placeras så att risken för uppkomst och spridning av brand begränsas och så att skäliga förutsättningar ges för att utrymning och räddningsinsatser kan genomföras.

                Brandtekniska klasser:
                Byggnader delas in i verksamhetsklasser (Vk) och brandklasser (Bk) beroende på användning och storlek.
                - Vk 1: Bostäder
                - Vk 2: Kontor, skolor, butiker
                - Vk 3: Samlingslokaler
                - Vk 5: Industri
                - Bk 1: Enbostadshus och flerbostadshus upp till 2 våningar
                - Bk 2–3: Större byggnader med höga krav

                Centrala krav:
                5:12 Utrymningsvägar: Varje brandcell ska ha minst en utrymningsväg som inte är direkt sämre än ingångsutrymningen.
                5:21 Brandspridning: Byggnaden ska utformas för att hindra spridning av brand och rök.
                5:25 Bärförmåga vid brand: Byggnadsdelar ska ha tillräcklig bärförmåga under den tid som behövs för utrymning.

                Förklaring i vardagligt språk:
                Brandreglerna styr hur du måste utforma en byggnad för att minska brandrisken och möjliggöra utrymning. För ett vanligt enbostadshus (Vk 1, Bk 1) är kraven grundläggande: rätt brandvarnare, utrymningsvägar och att byggnaden inte snabbt sprider brand till grannar. Vid nybyggnad prövas brandskyddet av en kontrollansvarig.
                """),

        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 6:1",
            Municipality: null,
            Content: """
                BBR avsnitt 6:1 — Hygien, hälsa och miljö, allmänna regler
                (Boverkets byggregler, BFS 2011:6 med ändringar)

                Byggnader ska utformas så att hygien, hälsa och miljö inte påverkas negativt. Kraven gäller ventilation, fuktskydd, avlopp, radon och buller.

                6:11 Ventilation: Byggnader ska ha en ventilation som ger ett godtagbart inomhusklimat. Luftomsättningen i bostäder ska vara minst 0,35 l/s per m² bostadsyta.

                6:12 Fuktsäkerhet: Byggnader ska utformas med hänsyn till fukt så att skador undviks. Fuktbelastade utrymmen (badrum, tvättstuga) ska ha ett fuktsäkert skikt.

                6:25 Radon: Bostäder ska utformas så att radonhalten i inomhusluften inte överstiger 200 Bq/m³ som årsmedelvärde.

                6:4 Buller: Bostäder ska skyddas mot buller från trafik, industri och grannar. Riktvärdena anges i Naturvårdsverkets allmänna råd.

                6:6 Avfall: Byggnader ska ha tillgång till utrymmen för avfallshantering som är anpassade för källsortering.

                Förklaring i vardagligt språk:
                Hälsokrav styr ventilation, fuktsäkerhet och radonnivåer. Badrum måste ha fuktsäkert golv och väggar. Ventilationen måste klara minst 0,35 l/s per kvm. Radonnivåer kan kräva åtgärder vid nybyggnad nära berggrund. Dessa krav kontrolleras av kontrollansvarig vid bygglovet.
                """),

        new(
            SourceType: KnowledgeSourceType.BBR,
            SourceReference: "BBR avsnitt 9",
            Municipality: null,
            Content: """
                BBR avsnitt 9 — Energihushållning
                (Boverkets byggregler, BFS 2011:6 med ändringar, senast reviderat 2020)

                Byggnader ska utformas och uppföras så att energianvändningen begränsas. Kraven anges som specifik energianvändning (kWh/m² och år) beroende på byggnadens klimatzon och uppvärmningssätt.

                Klimatzoner:
                Sverige är indelat i klimatzonerna I (norra), II (mellersta) och III (södra). Kraven är strängast i klimatzon I.

                9:1 Primärenergital: Byggnaders energiprestanda anges som primärenergital (kWh/m² Atemp och år). Bostäder med eluppvärmning i klimatzon III ska inte överstiga 55 kWh/m² Atemp och år.

                9:21 Klimatskärm: Byggnadsdelar ska isoleras och täthetsprovning (blower-door-test) ska genomföras.

                9:22 Installationer: Värme, varmvatten och ventilation ska ha hög verkningsgrad.

                9:3 Mätning: Energianvändningen ska kunna följas upp och mätas.

                Förklaring i vardagligt språk:
                Nya byggnader måste uppfylla energikrav som mäts i primärenergital (kWh per kvadratmeter per år). Kraven är strängare i norra Sverige och för eluppvärmda hus. Täthetstest (luftläckage), bra isolering och effektiv ventilation är avgörande. Energiprestandakraven gäller vid nybyggnad och vid vissa ombyggnader.
                """),
    };
}
