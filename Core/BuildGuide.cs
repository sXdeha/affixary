using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Lens;

public enum GuideFetchIssue
{
    None,
    InvalidUrl,
    UnsupportedHost,
    BlockedOrChallenge,
    Unreachable,
    EmptyOrDynamic,
    TooLarge
}

public sealed record GuideUrlValidation(bool Ok, GuideFetchIssue Issue, string SourceKind, string NormalizedUrl);

public sealed record GuideCoverage(
    bool HasOverview,
    bool HasSkills,
    bool HasGear,
    bool HasStats,
    bool HasUniques,
    bool HasDefenses,
    bool HasLeveling,
    bool HasEndgame,
    bool HasVariants,
    bool DynamicTabsDetected)
{
    public IReadOnlyList<string> CapturedKeys()
    {
        var list = new List<string>(9);
        if (HasOverview) list.Add("overview");
        if (HasSkills) list.Add("skills");
        if (HasGear) list.Add("gear");
        if (HasStats) list.Add("stats");
        if (HasUniques) list.Add("uniques");
        if (HasDefenses) list.Add("defenses");
        if (HasLeveling) list.Add("leveling");
        if (HasEndgame) list.Add("endgame");
        if (HasVariants) list.Add("variants");
        return list;
    }

    public IReadOnlyList<string> MissingCoreKeys()
    {
        var list = new List<string>(6);
        if (!HasSkills) list.Add("skills");
        if (!HasGear) list.Add("gear");
        if (!HasStats) list.Add("stats");
        if (!HasDefenses) list.Add("defenses");
        if (!HasLeveling && !HasEndgame) list.Add("progression");
        return list;
    }

    public bool PossiblyIncomplete => DynamicTabsDetected || MissingCoreKeys().Count >= 2;
}

public sealed record GuideFetchResult(
    bool Ok,
    GuideFetchIssue Issue,
    string SourceKind,
    string SourceUrl,
    string CleanText,
    bool InjectionFiltered = false,
    GuideCoverage? Coverage = null,
    bool Clipped = false);

public static class BuildGuide
{
    // Fill gaps in a draft only. The user still reviews and confirms the import.
    public static void MergeExplicitGoals(BuildBlueprint draft,string source)
    {
        var lines=SanitizeUntrustedText(source,out _).Split('\n');
        string Read(params string[] labels){
            var values=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in lines){
                int colon=line.IndexOf(':');
                if(colon<0||!labels.Contains(line[..colon].Trim(),StringComparer.OrdinalIgnoreCase))continue;
                string raw=line[(colon+1)..].Trim();
                string value=BuildBlueprint.CleanText(raw,160,out bool bad);
                if(bad||raw.Length>160||value=="")return "";
                values.Add(value);
            }
            return values.Count==1?values.Single():"";
        }
        if(draft.LevelingGoal=="")draft.LevelingGoal=Read("Leveling goal","Leveling hedefi");
        if(draft.EndgameGoal=="")draft.EndgameGoal=Read("Endgame goal","Endgame hedefi");
    }

    // Room for every tab of a long guide. Whole pages of real guides had 17,000 and 21,500 characters.
    public const int MaxGuideChars = 60000;
    public const int MaxDownloadBytes = 1572864; // 1.5 MiB
    public const int MaxSavedFileBytes = 2621440; // 2.5 MiB for Ctrl+S saved HTML/MHTML files

    // A page is text of somebody else. Thousands of tags that never close would keep the window busy for more than a minute.
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);
    static readonly Regex ScriptOrStyle = new(@"<(script|style|noscript|svg|iframe|nav|footer|aside)\b[^>]*>[\s\S]*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Compiled, Patience);
    static readonly Regex MainContent = new(@"<(main|article)\b[^>]*>([\s\S]*?)</\1>", RegexOptions.IgnoreCase | RegexOptions.Compiled, Patience);
    static readonly Regex HtmlComment = new(@"<!--[\s\S]*?-->", RegexOptions.Compiled, Patience);
    static readonly Regex BlockTag = new(@"</?(?:p|div|li|tr|h[1-6]|br|section|article|header|footer|ul|ol|table|td|th)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled, Patience);
    static readonly Regex AnyTag = new(@"<(?:/?[a-z]|[!?])[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled, Patience);
    // A copied text has no tags, but it may say "Life < 1200" and "Spirit > 90". Only a real page is cleaned of them.
    static readonly Regex Page = new(@"<!doctype\b|<!--|</(?:html|head|body|div|main|article|section|table|ul|ol|li|h[1-6]|p|span|strong|em|b|i|u|a)>|<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex MultiSpace = new(@"[ \t]{2,}", RegexOptions.Compiled);
    static readonly Regex MultiNewline = new(@"\n{3,}", RegexOptions.Compiled);

    static readonly string[] AntiBotMarkers =
    [
        "cf-browser-verification", "challenge-platform", "cdn-cgi/challenge-platform",
        "Attention Required! | Cloudflare", "Verify you are human", "Just a moment...",
        "Enable JavaScript and cookies to continue", "Access denied | ", "g-recaptcha", "hcaptcha"
    ];

    // Site navigation, cookie consent, ads and cross-game portal boilerplate lines to strip.
    static readonly Regex BoilerplateLine = new(
        @"(?i)^(?:" +
        @"(?:home|getting started|build guides|tier lists|meta|currency|resources|tools|community builds|news|planner|poe2planner|leaderboards|blog|about us|contact|careers|support|advertise|privacy policy|terms of service|cookie settings|cookie policy|do not sell.*|manage preferences|accept all(?: cookies)?|reject all(?: cookies)?|sign in|log in|sign up|create account|register|subscribe|upgrade to plus|go ad[- ]?free|advertisement|sponsored|share this guide|copy link|join our discord|follow us.*|download app|table of contents|scroll to top|back to top|all rights reserved.*|©\s*\d{4}.*)" +
        @"|(?:home\s+home|getting started\s+getting started|build guides\s+build guides|tier lists\s+tier lists|meta\s+meta|currency\s+currency|resources\s+resources|tools\s+tools|poe2planner\s+poe2planner|farming strategy planner\s+farming strategy planner)" +
        @")$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    static readonly Regex CrossGameNav = new(
        @"(?i)\b(?:Diablo IV|Diablo III|Diablo II: Resurrected|Last Epoch|Lost Ark|World of Warcraft|Borderlands 4|Titan Quest II|League of Legends|Valorant|Teamfight Tactics|Marvel Rivals)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    static readonly Regex CookieNotice = new(
        @"(?i)(?:we use cookies|this (?:website|site) uses cookies|your privacy choices|by clicking [""']?accept|consent preferences|personalized ads)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static GuideUrlValidation ValidateUrl(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return new(false, GuideFetchIssue.InvalidUrl, "", "");
        string trimmed = input.Trim();
        if (trimmed.Length > 512 || trimmed.Any(char.IsControl) || trimmed.Any(char.IsWhiteSpace))
            return new(false, GuideFetchIssue.InvalidUrl, "", "");
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return new(false, GuideFetchIssue.InvalidUrl, "", "");
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
            return new(false, GuideFetchIssue.InvalidUrl, "", "");
        string host = uri.Host.ToLowerInvariant();
        string sourceKind = host == "mobalytics.gg" || host.EndsWith(".mobalytics.gg", StringComparison.Ordinal)
            ? "mobalytics"
            : host == "maxroll.gg" || host.EndsWith(".maxroll.gg", StringComparison.Ordinal)
                ? "maxroll"
                : "";
        if (sourceKind == "")
            return new(false, GuideFetchIssue.UnsupportedHost, "", "");
        if (uri.AbsolutePath.Length <= 1)
            return new(false, GuideFetchIssue.InvalidUrl, sourceKind, "");
        return new(true, GuideFetchIssue.None, sourceKind, uri.GetLeftPart(UriPartial.Path));
    }

    // Decode MHTML (Ctrl+S single-file webpage) HTML section safely when present.
    static string ExtractMhtmlHtml(string raw)
    {
        if (!raw.Contains("MIME-Version:", StringComparison.OrdinalIgnoreCase) ||
            !raw.Contains("Content-Type: text/html", StringComparison.OrdinalIgnoreCase))
            return raw;

        int ctIndex = raw.IndexOf("Content-Type: text/html", StringComparison.OrdinalIgnoreCase);
        if (ctIndex < 0) return raw;
        string tail = raw[ctIndex..];
        int sep = tail.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        int sepLen = 4;
        if (sep < 0) { sep = tail.IndexOf("\n\n", StringComparison.Ordinal); sepLen = 2; }
        if (sep < 0) return raw;

        string headers = tail[..sep];
        string body = tail[(sep + sepLen)..];
        int nextBoundary = body.IndexOf("\n------", StringComparison.Ordinal);
        if (nextBoundary > 0) body = body[..nextBoundary];

        if (headers.Contains("quoted-printable", StringComparison.OrdinalIgnoreCase))
        {
            body = DecodeQuotedPrintable(body);
        }
        return body;
    }

    static string DecodeQuotedPrintable(string input)
    {
        // One letter can be written as several bytes, so the bytes are read as UTF-8 only at the end.
        var bytes = new MemoryStream(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c == '=' && i + 1 < input.Length)
            {
                if (input[i + 1] == '\r' && i + 2 < input.Length && input[i + 2] == '\n') { i += 2; continue; }
                if (input[i + 1] == '\n') { i += 1; continue; }
                if (i + 2 < input.Length &&
                    Uri.IsHexDigit(input[i + 1]) && Uri.IsHexDigit(input[i + 2]))
                {
                    int val = Convert.ToInt32(input.Substring(i + 1, 2), 16);
                    bytes.WriteByte((byte)val);
                    i += 2;
                    continue;
                }
            }
            if (c < 128) { bytes.WriteByte((byte)c); continue; }
            int length = char.IsHighSurrogate(c) && i + 1 < input.Length ? 2 : 1;
            bytes.Write(Encoding.UTF8.GetBytes(input.Substring(i, length)));
            i += length - 1;
        }
        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    static string WithoutTags(string text)
    {
        if (!Page.IsMatch(text)) return text;
        text = HtmlComment.Replace(text, " ");
        // Prefer <main> or <article> block when it contains substantial content to drop global site nav.
        var mainMatches = MainContent.Matches(text);
        if (mainMatches.Count > 0)
        {
            var best = mainMatches.Cast<Match>().OrderByDescending(m => m.Groups[2].Length).First();
            string candidate = ScriptOrStyle.Replace(best.Groups[2].Value, " ");
            string stripped = AnyTag.Replace(BlockTag.Replace(candidate, "\n"), " ");
            if (stripped.Trim().Length >= 300)
                text = best.Groups[2].Value;
        }
        text = ScriptOrStyle.Replace(text, " ");
        text = BlockTag.Replace(text, "\n");
        text = AnyTag.Replace(text, " ");
        return WebUtility.HtmlDecode(text);
    }

    public static string SanitizeUntrustedText(string? raw, out bool injectionFiltered, int maxChars = MaxGuideChars) => SanitizeUntrustedText(raw, out injectionFiltered, out _, maxChars);
    public static string SanitizeUntrustedText(string? raw, out bool injectionFiltered, out bool clipped, int maxChars = MaxGuideChars)
    {
        injectionFiltered = clipped = false;
        if (string.IsNullOrWhiteSpace(raw)) return "";

        string text = ExtractMhtmlHtml(raw);
        try { text = WithoutTags(text); }
        // Told like a page without text, with the advice to copy it by hand.
        catch (RegexMatchTimeoutException) { return ""; }

        text = text.ReplaceLineEndings("\n");
        var lines = text.Split('\n');
        var sb = new StringBuilder(Math.Min(text.Length, maxChars));
        string before = "";

        foreach (var rawLine in lines)
        {
            var cleanLine = new StringBuilder(rawLine.Length);
            foreach (char c in rawLine)
            {
                if (c is '\u200B' or '\u200C' or '\u200D' or '\uFEFF' or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069'))
                    continue;
                if (char.IsControl(c))
                {
                    if (c == '\t') cleanLine.Append(' ');
                    continue;
                }
                cleanLine.Append(c);
            }
            string line = MultiSpace.Replace(cleanLine.ToString(), " ").Trim();
            if (line.Length == 0) continue;

            if (BuildBlueprint.ContainsInjection(line))
            {
                injectionFiltered = true;
                continue;
            }

            // Strip site navigation, cookie notices, ad banners, and cross-game portal switchers.
            if (BoilerplateLine.IsMatch(line) || CookieNotice.IsMatch(line)) continue;
            if (CrossGameNav.Matches(line).Count >= 2) continue;

            // A picture and its caption give the same name twice in a row. Further apart the line may belong to another stage or list.
            if (line.Length <= 42 && line.Equals(before, StringComparison.OrdinalIgnoreCase)) continue;
            before = line;

            if (sb.Length > 0) sb.Append('\n');
            if (sb.Length + line.Length > maxChars)
            {
                sb.Append(Cut(line, maxChars - sb.Length));
                clipped = true;
                break;
            }
            sb.Append(line);
        }

        return MultiNewline.Replace(sb.ToString(), "\n\n").Trim();
    }

    // The start of a text that has to end somewhere. Never half a word, which could read as another name or number.
    static string Cut(string text, int room)
    {
        if (text.Length <= room) return text;
        int end = room < 20 ? -1 : text.LastIndexOfAny([' ', '\n'], room);
        return end <= 0 ? "" : text[..end].TrimEnd();
    }

    const int Headings = 3;
    // Add a newly copied tab. It stays whole while there is room, because a line that was there before can mean something else under its new heading.
    public static string MergeSections(string existing, string incoming, out bool injectionFiltered, out int addedChars) => MergeSections(existing, incoming, out injectionFiltered, out addedChars, out _);
    public static string MergeSections(string existing, string incoming, out bool injectionFiltered, out int addedChars, out bool clipped)
    {
        string cleanNew = SanitizeUntrustedText(incoming, out injectionFiltered, out clipped, MaxGuideChars);
        addedChars = 0;
        if (string.IsNullOrWhiteSpace(cleanNew)) return existing;
        if (string.IsNullOrWhiteSpace(existing))
        {
            addedChars = cleanNew.Length;
            return cleanNew;
        }

        const string line = "\n\n---\n";
        bool Known() => ("\n" + existing.ReplaceLineEndings("\n") + "\n").Contains("\n" + cleanNew + "\n", StringComparison.OrdinalIgnoreCase);
        if (Known()) return existing;
        // Every tab of a page starts with the same title and menu. The last lines of it can be the headings of what follows, so they stay.
        string[] first = existing.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), tab = cleanNew.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int shared = 0;
        while (shared < first.Length && shared < tab.Length && first[shared].Equals(tab[shared], StringComparison.OrdinalIgnoreCase)) shared++;
        if (shared > Headings)
        {
            cleanNew = string.Join('\n', tab[(shared - Headings)..]);
            if (Known()) return existing;
        }
        if (existing.TrimEnd().Length + line.Length + cleanNew.Length <= MaxGuideChars)
        {
            addedChars = cleanNew.Length;
            return existing.TrimEnd() + line + cleanNew;
        }

        // No room for all of it. What is new comes first, and the player is told.
        clipped = true;
        var existingLines = new HashSet<string>(
            existing.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        var added = new StringBuilder();
        foreach (var next in cleanNew.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (existingLines.Contains(next)) continue;
            existingLines.Add(next);
            if (added.Length > 0) added.Append('\n');
            added.Append(next);
        }

        if (added.Length == 0) return existing;
        string fits = Cut(added.ToString(), MaxGuideChars - existing.TrimEnd().Length - line.Length);
        // Only what is really there counts as added.
        addedChars = fits.Length;
        return fits == "" ? existing : existing.TrimEnd() + line + fits;
    }

    // Inspect extracted text to report captured sections and detect potentially missing dynamic tabs honestly.
    public static GuideCoverage AnalyzeCoverage(string? cleanText)
    {
        if (string.IsNullOrWhiteSpace(cleanText))
            return new(false, false, false, false, false, false, false, false, false, false);

        string t = cleanText;
        static bool Has(string s, string pattern) => Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        bool overview = Has(t, @"\b(?:overview|playstyle|mechanics?|how it works|rotation|pros\s*(?:&|and)\s*cons|summary)\b");
        bool skills = Has(t, @"\b(?:skill gems?|support gems?|gem setup|gem links?|main skill|active skills?|spirit gems?)\b") ||
                      (Has(t, @"\bskills?\b") && Has(t, @"\bsupports?\b"));
        bool gear = Has(t, @"\b(?:gear|equipment|itemization|weapon|helmet|body armour|amulet|gloves|boots|rings?|belt|quiver|focus|dagger|wand|bow|staff)\b") &&
                    Has(t, @"\b(?:slot|roll|mod|affix|prefix|suffix|rare|unique|stat|base|bis|recommended)\b");
        bool stats = Has(t, @"\b(?:stat priorit|priority|attributes?|strength|dexterity|intelligence|crit(?:ical)?|attack speed|cast speed|spell damage|chaos damage|physical damage|elemental damage)\b");
        bool uniques = Has(t, @"\b(?:unique|uniques|mandatory unique|core unique|chase item|astramentis|everlasting gaze|ingenuity|pillar of the caged god)\b");
        bool defenses = Has(t, @"\b(?:defen[cs]e|resistance|energy shield|chaos inoculation|\bCI\b|evasion|armour|maximum life|mind over matter|block|ailment)\b");
        bool leveling = Has(t, @"\b(?:leveling|campaign|act\s*[1-6]|cruel|early game|league start(?:er)?|acts)\b");
        bool endgame = Has(t, @"\b(?:endgame|mapping|maps|atlas|waystone|pinnacle|t15|t16|late game|uber|bossing)\b");
        bool variants = Has(t, @"\b(?:variant|budget|starter|midgame|late[- ]?game|swap|version|alternative setup)\b");

        // Detect tab-bar labels (e.g. Mobalytics/Maxroll dynamic tabs) present as standalone short lines when their body is absent.
        var lines = t.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int tabLabels = lines.Count(l => l.Length <= 24 && Regex.IsMatch(l,
            @"^(?:Overview|Skills|Skill Gems|Gear|Equipment|Passive Tree|Passives|Atlas|Leveling|Endgame|Variants|FAQ|Changelog|Video)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        bool dynamicTabs = tabLabels >= 3 && (!skills || !gear || (!leveling && !endgame));

        return new(overview, skills, gear, stats, uniques, defenses, leveling, endgame, variants, dynamicTabs);
    }

    public static bool LooksLikeAntiBotChallenge(string body) =>
        AntiBotMarkers.Any(marker => body.Contains(marker, StringComparison.OrdinalIgnoreCase));

    // A complete page may carry the scripts of a barrier too. Only a page without a guide is one.
    static bool Barrier(string raw, string clean) => LooksLikeAntiBotChallenge(raw) && clean.Length < 1200 && !(AnalyzeCoverage(clean) is { HasSkills: true, HasGear: true });

    // Read a user-chosen saved webpage file (.html, .htm, .mhtml, .txt) safely as untrusted data.
    public static GuideFetchResult LoadSavedFile(string filePath, string sourceKindHint = "manual", string sourceUrlHint = "")
    {
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists) return new(false, GuideFetchIssue.Unreachable, sourceKindHint, sourceUrlHint, "");
            if (info.Length > MaxSavedFileBytes) return new(false, GuideFetchIssue.TooLarge, sourceKindHint, sourceUrlHint, "");
            string raw = File.ReadAllText(filePath, Encoding.UTF8);
            string clean = SanitizeUntrustedText(raw, out bool filtered, out bool clipped, MaxGuideChars);
            if (Barrier(raw, clean))
                return new(false, GuideFetchIssue.BlockedOrChallenge, sourceKindHint, sourceUrlHint, "");
            if (clean.Length < 80)
                return new(false, GuideFetchIssue.EmptyOrDynamic, sourceKindHint, sourceUrlHint, "", filtered);
            return new(true, GuideFetchIssue.None, sourceKindHint, sourceUrlHint, clean, filtered, AnalyzeCoverage(clean), clipped);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(false, GuideFetchIssue.Unreachable, sourceKindHint, sourceUrlHint, "");
        }
    }

    // Permitted HTTPS GET only: no cookies, no anti-bot bypass, no redirect following across unknown hosts.
    public static async Task<GuideFetchResult> FetchAsync(HttpClient client, string url, CancellationToken token)
    {
        var check = ValidateUrl(url);
        if (!check.Ok) return new(false, check.Issue, check.SourceKind, "", "");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, check.NormalizedUrl);
            request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,text/plain;q=0.9");
            request.Headers.TryAddWithoutValidation("User-Agent", "Affixary/"+typeof(Store).Assembly.GetName().Version!.ToString(3));

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                return new(false, GuideFetchIssue.BlockedOrChallenge, check.SourceKind, check.NormalizedUrl, "");
            if (!response.IsSuccessStatusCode)
                return new(false, GuideFetchIssue.Unreachable, check.SourceKind, check.NormalizedUrl, "");

            if (response.Content.Headers.ContentLength is long len && len > MaxDownloadBytes)
                return new(false, GuideFetchIssue.TooLarge, check.SourceKind, check.NormalizedUrl, "");

            await response.Content.LoadIntoBufferAsync(MaxDownloadBytes, token).ConfigureAwait(false);
            var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
            if (bytes.Length == 0)
                return new(false, GuideFetchIssue.EmptyOrDynamic, check.SourceKind, check.NormalizedUrl, "");

            string raw = Encoding.UTF8.GetString(bytes);
            string clean = SanitizeUntrustedText(raw, out bool filtered, out bool clipped, MaxGuideChars);
            if (Barrier(raw, clean))
                return new(false, GuideFetchIssue.BlockedOrChallenge, check.SourceKind, check.NormalizedUrl, "");
            if (clean.Length < 120)
                return new(false, GuideFetchIssue.EmptyOrDynamic, check.SourceKind, check.NormalizedUrl, "", filtered);

            return new(true, GuideFetchIssue.None, check.SourceKind, check.NormalizedUrl, clean, filtered, AnalyzeCoverage(clean), clipped);
        }
        catch (HttpRequestException)
        {
            return new(false, GuideFetchIssue.Unreachable, check.SourceKind, check.NormalizedUrl, "");
        }
        catch (TaskCanceledException)
        {
            return new(false, GuideFetchIssue.Unreachable, check.SourceKind, check.NormalizedUrl, "");
        }
        catch (IOException)
        {
            return new(false, GuideFetchIssue.Unreachable, check.SourceKind, check.NormalizedUrl, "");
        }
        catch (InvalidOperationException)
        {
            return new(false, GuideFetchIssue.TooLarge, check.SourceKind, check.NormalizedUrl, "");
        }
    }
}
