using System.Text;
using System.Text.RegularExpressions;
using ConstructAI.Application.BuildingPermit.Interfaces;
using HtmlAgilityPack;

namespace ConstructAI.Infrastructure.BuildingPermit.Riksdagen;

/// <summary>
/// Parsar HTML-innehåll från riksdagens SFS-API till strukturerade paragrafer.
///
/// Förväntad HTML-struktur (data.riksdagen.se SFS-format):
///   Kapitelrubrik:   &lt;h3 name="K9"&gt;&lt;a name="K9"&gt;9 kap. ...&lt;/a&gt;&lt;/h3&gt;
///   Underrubrik:     &lt;h4 name="..."&gt;&lt;a name="..."&gt;Bygglov&lt;/a&gt;&lt;/h4&gt;
///   Paragraf:        &lt;a class="paragraf" name="K9P3"&gt;&lt;b&gt;3 §&lt;/b&gt;&lt;/a&gt; paragraftext...
///   Versionsmark.:   &lt;i&gt;Lag (2025:974)&lt;/i&gt; i slutet av varje paragraf
///
/// HTML-strängen är redan avescapead av System.Text.Json vid deserialisering
/// (d.v.s. \u003c är redan &lt; när denna klass tar emot den).
/// </summary>
public static class LawTextParser
{
    // Matchar paragraf-ankaret: name="K9P3" eller name="K9P4a"
    private static readonly Regex ParagrafNameRegex = new(
        @"^K(\d+)P(\d+[a-z]?)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Matchar "Lag (XXXX:NNN)" i valfri position
    private static readonly Regex LagAmendmentRegex = new(
        @"Lag\s*\((\d{4}):(\d+)\)\.?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Matchar ett h3-element med name="K{n}" (exakt kapitelmatch)
    // Attributen kan ha olika ordning: name= kan komma före eller efter andra attribut
    private static readonly Regex H3ChapterPattern = new(
        @"<h3\b[^>]*>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Matchar ett h4-element (underrubrik)
    private static readonly Regex H4Pattern = new(
        @"<h4\b[^>]*>.*?</h4>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    /// <summary>
    /// Parsar ett specifikt kapitel ur riksdagens SFS HTML-format.
    /// </summary>
    /// <param name="rawHtml">
    /// HTML-sträng direkt från riksdagen.se (redan avescapead av JSON-deserializern).
    /// </param>
    /// <param name="chapterNumber">Kapitelnummer att extrahera, t.ex. 9.</param>
    /// <returns>
    /// Lista med parsade paragrafer. Upphävda paragrafer och paragrafer utan
    /// innehåll exkluderas automatiskt.
    /// </returns>
    public static IReadOnlyList<LawParagraph> ParseChapter(string rawHtml, int chapterNumber)
    {
        if (string.IsNullOrWhiteSpace(rawHtml))
            return Array.Empty<LawParagraph>();

        // ── Steg 1: Extrahera kapitelsektion ────────────────────────────────
        var chapterHtml = ExtractChapterSection(rawHtml, chapterNumber);
        if (string.IsNullOrEmpty(chapterHtml))
            return Array.Empty<LawParagraph>();

        // ── Steg 2: Bygg ordnad lista av strukturella element i kapitlet ────
        //   Varje element har en position (index i chapterHtml) och en typ
        var structural = CollectStructuralElements(chapterHtml, chapterNumber);

        if (structural.Count == 0)
            return Array.Empty<LawParagraph>();

        // ── Steg 3: Processa element i ordning ──────────────────────────────
        var result           = new List<LawParagraph>();
        string currentHeading = string.Empty;

        for (int i = 0; i < structural.Count; i++)
        {
            var elem = structural[i];

            if (elem.Kind == ElementKind.Heading)
            {
                // Underrubrik — uppdatera aktuell rubrik
                var h4Doc = new HtmlDocument();
                h4Doc.LoadHtml(elem.RawHtml);
                currentHeading = CleanInnerText(h4Doc.DocumentNode).Trim();
                continue;
            }

            // Paragrafankar — extrahera innehåll till nästa strukturella element
            int contentStart = elem.Position + elem.RawHtml.Length;
            int contentEnd   = i + 1 < structural.Count
                ? structural[i + 1].Position
                : chapterHtml.Length;

            if (contentEnd < contentStart) continue;

            var contentHtml = chapterHtml.Substring(contentStart, contentEnd - contentStart);

            var contentDoc = new HtmlDocument();
            contentDoc.LoadHtml(contentHtml);

            // Extrahera versionsmarkering från <i>-noder
            var lastAmendment = FindLastAmendmentNode(contentDoc.DocumentNode);

            // Bygg ren text (exkluderar versionsmarkerings-<i>-noder)
            var sb = new StringBuilder();
            CollectText(contentDoc.DocumentNode, sb);
            var plainText = NormalizeWhitespace(sb.ToString());

            if (string.IsNullOrWhiteSpace(plainText)) continue;

            // Hoppa över upphävda paragrafer
            if (plainText.StartsWith("Har upphävts", StringComparison.OrdinalIgnoreCase))
                continue;

            result.Add(new LawParagraph(
                ChapterNumber:   chapterNumber.ToString(),
                ParagraphNumber: elem.ParagraphNumber,
                Heading:         currentHeading,
                Content:         plainText,
                SourceReference: $"PBL {chapterNumber} kap. {elem.ParagraphNumber}",
                LastAmendment:   lastAmendment));
        }

        return result;
    }

    // ─── Privata hjälpmetoder ─────────────────────────────────────────────────

    /// <summary>
    /// Extraherar HTML-sektionen för angivet kapitel.
    /// Hittar &lt;h3 name="K{n}"&gt; som startmarkör och nästa &lt;h3&gt; som slutmarkör.
    /// </summary>
    private static string? ExtractChapterSection(string html, int chapterNumber)
    {
        // Matcha <h3 ...> vars name-attribut är exakt "K{n}"
        var startPattern = new Regex(
            $@"<h3\b[^>]*\bname\s*=\s*""K{chapterNumber}""[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        var startMatch = startPattern.Match(html);

        if (!startMatch.Success)
        {
            // Försök alternativt format: <h3><a name="K9">
            var altPattern = new Regex(
                $@"<h3\b[^>]*>.*?<a\b[^>]*\bname\s*=\s*""K{chapterNumber}""",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            startMatch = altPattern.Match(html);
            if (!startMatch.Success) return null;
        }

        int start = startMatch.Index;
        int searchFrom = start + startMatch.Length;

        // Hitta nästa <h3> (nästa kapitel)
        var nextH3 = H3ChapterPattern.Match(html, searchFrom);
        int end = nextH3.Success ? nextH3.Index : html.Length;

        return html.Substring(start, end - start);
    }

    /// <summary>
    /// Samlar alla strukturella element (h4-rubriker och paragraf-ankaren) i
    /// kapitelsektion, sorterade efter position i HTML-strängen.
    /// </summary>
    private static List<StructuralElement> CollectStructuralElements(
        string chapterHtml, int chapterNumber)
    {
        var elements = new List<StructuralElement>();

        // ── H4-underrubriker ────────────────────────────────────────────────
        foreach (Match m in H4Pattern.Matches(chapterHtml))
        {
            elements.Add(new StructuralElement(
                Position:        m.Index,
                RawHtml:         m.Value,
                Kind:            ElementKind.Heading,
                ParagraphNumber: string.Empty));
        }

        // ── Paragraf-ankaren för detta kapitel ──────────────────────────────
        // Matchar <a class="paragraf" name="K9P3"> och varianter med omvänd attributordning
        var paragrafPattern = new Regex(
            $@"<a\b[^>]*name\s*=\s*""(K{chapterNumber}P[^""]+)""[^>]*>.*?</a>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        foreach (Match m in paragrafPattern.Matches(chapterHtml))
        {
            // Verifiera att det är ett paragraf-ankar (class="paragraf")
            if (!m.Value.Contains(@"class=""paragraf""", StringComparison.OrdinalIgnoreCase) &&
                !m.Value.Contains(@"class='paragraf'",  StringComparison.OrdinalIgnoreCase))
                continue;

            var nameAttr = m.Groups[1].Value;
            var nameMatch = ParagrafNameRegex.Match(nameAttr);
            if (!nameMatch.Success) continue;

            // Paragrafnumret hämtas från <b>-taggen inuti ankaret
            var anchorDoc = new HtmlDocument();
            anchorDoc.LoadHtml(m.Value);
            var bNode  = anchorDoc.DocumentNode.SelectSingleNode(".//b");
            var paraNum = bNode != null
                ? CleanInnerText(bNode).Trim()
                : nameMatch.Groups[2].Value + " §";

            if (string.IsNullOrEmpty(paraNum)) continue;

            elements.Add(new StructuralElement(
                Position:        m.Index,
                RawHtml:         m.Value,
                Kind:            ElementKind.Paragraph,
                ParagraphNumber: paraNum));
        }

        // Sortera på position i HTML-strängen
        elements.Sort((a, b) => a.Position.CompareTo(b.Position));
        return elements;
    }

    /// <summary>
    /// Traverserar nodträdet rekursivt och samlar text.
    /// Exkluderar &lt;i&gt;Lag (XXXX:NNN)&lt;/i&gt;-noder (versionsmarkeringar).
    /// Konverterar &lt;br&gt; och block-element till radbrytningar.
    /// </summary>
    private static void CollectText(HtmlNode node, StringBuilder sb)
    {
        // Skippa versionsmarkerande <i>-noder (hela delträdet)
        if (node.Name == "i" && IsAmendmentMarker(node))
            return;

        if (node.NodeType == HtmlNodeType.Text)
        {
            var text = HtmlEntity.DeEntitize(node.InnerHtml);
            sb.Append(text);
            return;
        }

        if (node.Name == "br")
        {
            sb.Append('\n');
            return; // void-element, inga barn
        }

        // Block-element ger radbrytning
        if (node.Name is "p" or "div" or "li" or "h4" or "h5")
            sb.Append('\n');

        foreach (var child in node.ChildNodes)
            CollectText(child, sb);
    }

    /// <summary>
    /// Hittar senaste &lt;i&gt;Lag (XXXX:NNN)&lt;/i&gt; i nodträdet.
    /// Returnerar "SFS XXXX:NNN" eller null.
    /// </summary>
    private static string? FindLastAmendmentNode(HtmlNode root)
    {
        var iNodes = root.SelectNodes(".//i");
        if (iNodes == null) return null;

        string? last = null;
        foreach (var iNode in iNodes)
        {
            var m = LagAmendmentRegex.Match(iNode.InnerText.Trim());
            if (m.Success)
                last = $"SFS {m.Groups[1].Value}:{m.Groups[2].Value}";
        }
        return last;
    }

    /// <summary>Kontrollerar om en &lt;i&gt;-nod är en versionsmarkering.</summary>
    private static bool IsAmendmentMarker(HtmlNode iNode)
        => LagAmendmentRegex.IsMatch(iNode.InnerText.Trim());

    /// <summary>
    /// Hämtar InnerText med entitetsavkodning och trimning.
    /// Används för korta textnoder (ankar-texter, rubriker).
    /// </summary>
    private static string CleanInnerText(HtmlNode node)
        => HtmlEntity.DeEntitize(node.InnerText);

    /// <summary>
    /// Normaliserar whitespace i den slutliga paragraftexten:
    /// - Non-breaking spaces → vanliga mellanslag
    /// - Multipla radbrytningar → max två
    /// - Multipla mellanslag per rad → ett
    /// - Trimmar per rad och hela strängen
    /// </summary>
    private static string NormalizeWhitespace(string text)
    {
        text = text.Replace('\u00a0', ' ');
        text = Regex.Replace(text, @"\r", string.Empty);
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        text = Regex.Replace(text, @"[ \t]{2,}", " ");
        text = string.Join('\n',
            text.Split('\n').Select(l => l.Trim()));
        return text.Trim();
    }

    // ─── Privata typer ────────────────────────────────────────────────────────

    private enum ElementKind { Heading, Paragraph }

    private readonly record struct StructuralElement(
        int         Position,
        string      RawHtml,
        ElementKind Kind,
        string      ParagraphNumber);
}
