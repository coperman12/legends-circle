// Builds data/players.json and the player photos from data/selection.json.
// Facts come from Wikidata (CC0). Photos come from Wikimedia Commons and are kept only under a free licence.
// Usage, from the repository root:
//   dotnet run --project tools/LegendsCircle.Importer           players: data/selection.json -> data/players.json
//   dotnet run --project tools/LegendsCircle.Importer -- club   club photos: data/club.json -> data/media.json

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LegendsCircle.Core.Club;
using LegendsCircle.Core.Players;
using LegendsCircle.Importer;

const string Wikipedia = "https://en.wikipedia.org/w/api.php";
const string Wikidata = "https://www.wikidata.org/w/api.php";
const string Footballer = "Q937857";

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};
var selection = JsonSerializer.Deserialize<Selection>(File.ReadAllText("data/selection.json"), json)!;
using var wiki = new WikiClient(Environment.GetEnvironmentVariable("IMPORT_USER_AGENT") ?? "football-data-import/1.0");
var problems = new List<string>();
var importer = new PhotoImporter(wiki, problems);

if (args is ["club"])
{
    var club = JsonSerializer.Deserialize<ClubSnapshot>(File.ReadAllText("data/club.json"), json)!;
    var media = await importer.ImportAsync(
        club.Media.ToDictionary(m => m.Key, m => m.Value.Commons),
        club.Media.Where(m => m.Value.Author is not null).ToDictionary(m => m.Key, m => m.Value.Author!),
        "src/LegendsCircle.Web/wwwroot/media/club", 960);
    File.WriteAllText("data/media.json",
        JsonSerializer.Serialize(new SortedDictionary<string, PhotoEntry>(media, StringComparer.Ordinal), json) + "\n");
    Console.WriteLine($"{media.Count} club photos");
    return Report();
}

// 1. Article titles -> Wikidata ids
var ids = new Dictionary<string, string>();
foreach (var batch in selection.Players.Select(p => p.Article).Chunk(50))
{
    var pages = (await wiki.GetJsonAsync(Wikipedia, ("action", "query"), ("prop", "pageprops"), ("titles", string.Join('|', batch))))["query"]!["pages"]!;
    foreach (var page in pages.AsArray())
    {
        if (page!["pageprops"]?["wikibase_item"] is { } id && page["pageprops"]!["disambiguation"] is null)
        {
            ids[(string)page["title"]!] = (string)id!;
        }
    }
}

// 2. Players, then the teams they played for
var players = await EntitiesAsync(ids.Values, "labels|claims|sitelinks");
var teamIds = players.Values.SelectMany(p => Claims(p, "P54")).Select(ItemId).OfType<string>().Distinct();
var teamEntities = await EntitiesAsync(teamIds, "labels");

var teams = new SortedDictionary<string, TeamEntry>(StringComparer.Ordinal);
var sameName = new Dictionary<TeamEntry, string>();
var entries = new List<PlayerEntry>();
var photoFiles = new Dictionary<string, string>();
foreach (var choice in selection.Players)
{
    if (!ids.TryGetValue(choice.Article, out var id))
    {
        problems.Add($"{choice.Article}: no such article");
        continue;
    }

    var entity = players[id];
    if (!Claims(entity, "P106").Any(c => ItemId(c) == Footballer) || Date(entity, "P569") is not { } born)
    {
        problems.Add($"{choice.Article}: {id} is not a footballer with a birth date");
        continue;
    }

    var nameEn = selection.Names.GetValueOrDefault(choice.Article)?.En ?? Label(entity, "en") ?? choice.Article;
    var nameHe = selection.Names.GetValueOrDefault(choice.Article)?.He ?? Label(entity, "he") ?? Missing(nameEn, "Hebrew name");
    var slug = SlugOf(choice.Article);
    var corrections = selection.Corrections.GetValueOrDefault(choice.Article) ?? [];
    var spells = new List<CareerEntry>();
    foreach (var claim in Claims(entity, "P54"))
    {
        // Youth football, beach football, and entries without years are left out.
        if (ItemId(claim) is not { } team || TeamName(team) is not { } name || IsNotSenior(name.En)
            || corrections.Any(c => c.Team == team)
            || Year(claim, "P580") is not { } from || from < born.Year + 16)
        {
            continue;
        }

        // Some clubs have two items with the same name; use one of them everywhere.
        sameName.TryAdd(name, team);
        spells.Add(new CareerEntry(sameName[name], from, Year(claim, "P582")));
    }

    // A correction replaces every spell at that team; one without years only removes them.
    spells.AddRange(corrections.Where(c => c.From is not null));
    var career = Merge(spells);
    foreach (var spell in career)
    {
        teams[spell.Team] = TeamName(spell.Team)!;
        if (teams[spell.Team].He == teams[spell.Team].En)
        {
            Missing($"{teams[spell.Team].En} ({spell.Team})", "Hebrew team name");
        }

        if (spell.To < spell.From)
        {
            problems.Add($"{nameEn}: {teams[spell.Team].En} ends before it starts");
        }
    }

    if (career.Count == 0)
    {
        problems.Add($"{nameEn}: no career");
    }

    var photo = selection.Photos.GetValueOrDefault(choice.Article);
    if ((photo?.File ?? Claims(entity, "P18").Select(c => (string?)Value(c)).FirstOrDefault(f => f is not null)) is { } file)
    {
        photoFiles[slug] = file;
    }
    else
    {
        problems.Add($"{nameEn}: no photo");
    }

    entries.Add(new PlayerEntry(id, slug, nameEn, nameHe, choice.Position, choice.Country, born, Date(entity, "P570"),
        ArticleUrl(entity, "en")!, ArticleUrl(entity, "he"), null,
        career,
        selection.Awards.SelectMany(a => (a.Value.Winners.GetValueOrDefault(choice.Article) ?? [])
            .Select(year => new AwardEntry(a.Key, year))).OrderBy(a => a.Year).ToList()));

    // The winners are listed by hand because Wikidata misses many; it must not contradict the list.
    foreach (var (award, year) in Claims(entity, "P166").Select(c => (ItemId(c), Year(c, "P585"))))
    {
        if (award is not null && year is not null && selection.Awards.TryGetValue(award, out var known)
            && known.Winners.GetValueOrDefault(choice.Article)?.Contains(year.Value) != true)
        {
            problems.Add($"{nameEn}: Wikidata also has {known.En} {year}");
        }
    }
}

// 3. Photos with author and licence
var authors = selection.Photos.Where(p => p.Value.Author is not null).ToDictionary(p => SlugOf(p.Key), p => p.Value.Author!);
var photos = await importer.ImportAsync(photoFiles, authors, "src/LegendsCircle.Web/wwwroot/media/players", 500);

var snapshot = new PlayerSnapshot(selection.Countries, teams, selection.Awards.ToDictionary(a => a.Key, a => new LocalizedName(a.Value.En, a.Value.He)),
    entries.Select(e => e with { Photo = photos.GetValueOrDefault(e.Slug) }).ToList());
File.WriteAllText("data/players.json", JsonSerializer.Serialize(snapshot, json) + "\n");

Console.WriteLine($"{entries.Count} players, {photos.Count} photos, {teams.Count} teams");
return Report();

int Report()
{
    problems.ForEach(p => Console.WriteLine("! " + p));
    return problems.Count == 0 ? 0 : 1;
}

async Task<Dictionary<string, JsonNode>> EntitiesAsync(IEnumerable<string> entityIds, string props)
{
    var found = new Dictionary<string, JsonNode>();
    foreach (var batch in entityIds.Distinct().Chunk(props.Contains("claims") ? 25 : 50))
    {
        var result = await wiki.GetJsonAsync(Wikidata, ("action", "wbgetentities"), ("props", props),
            ("languages", "en|he|mul"), ("sitefilter", "enwiki|hewiki"), ("ids", string.Join('|', batch)));
        foreach (var (id, entity) in result["entities"]!.AsObject())
        {
            found[id] = entity!;
        }
    }

    // An id that was merged comes back under its new id; keep the one that was asked for.
    return found;
}

TeamEntry? TeamName(string id)
{
    var entity = teamEntities.GetValueOrDefault(id);
    if (entity is null || Label(entity, "en") is not { } en)
    {
        return null;
    }

    var he = selection.Teams.GetValueOrDefault(id)?.He ?? Label(entity, "he");
    // National teams are shown by country: "Brazil", "נבחרת ברזיל".
    var national = en.Contains(" national ", StringComparison.Ordinal);
    en = Regex.Replace(selection.Teams.GetValueOrDefault(id)?.En ?? en, @" (men's )?national (association )?football team$", "");
    return new TeamEntry(en, Regex.Replace(he ?? en, @" בכדורגל$", ""), national);
}

// Wikidata often lists one stay twice, for example as a loan and as a transfer.
static List<CareerEntry> Merge(IEnumerable<CareerEntry> spells)
{
    var merged = new List<CareerEntry>();
    foreach (var spell in spells.OrderBy(s => s.From).ThenBy(s => s.To ?? 9999))
    {
        var index = merged.FindLastIndex(m => m.Team == spell.Team && spell.From <= (m.To ?? 9999));
        if (index < 0)
        {
            merged.Add(spell);
        }
        else if (merged[index].To is { } to)
        {
            merged[index] = merged[index] with { To = spell.To is null ? null : Math.Max(to, spell.To.Value) };
        }
    }

    return merged;
}

string Missing(string subject, string what)
{
    var problem = $"{subject}: no {what}";
    if (!problems.Contains(problem))
    {
        problems.Add(problem);
    }

    return subject;
}

// Claims without the ones Wikidata marks as wrong; preferred ones first.
static IEnumerable<JsonNode> Claims(JsonNode entity, string property) =>
    (entity["claims"]?[property]?.AsArray() ?? [])
        .Where(c => (string)c!["rank"]! != "deprecated")
        .OrderBy(c => (string)c!["rank"]! == "preferred" ? 0 : 1)!;

static JsonNode? Value(JsonNode claim) => claim["mainsnak"]!["datavalue"]?["value"];

static string? ItemId(JsonNode claim) => (string?)Value(claim)?["id"];

static int? Year(JsonNode claim, string qualifier) =>
    claim["qualifiers"]?[qualifier]?[0]?["datavalue"]?["value"]?["time"] is { } time
        ? int.Parse(((string)time!)[1..5], CultureInfo.InvariantCulture)
        : null;

static DateOnly? Date(JsonNode entity, string property)
{
    // Precision 11 is a full date.
    var value = Claims(entity, property).Select(Value).FirstOrDefault(v => v is not null && (int)v["precision"]! == 11);
    return value is null ? null : DateOnly.ParseExact(((string)value["time"]!)[1..11], "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

static string? Label(JsonNode entity, string language) =>
    (string?)(entity["labels"]?[language] ?? (language == "en" ? entity["labels"]?["mul"] : null))?["value"];

static string? ArticleUrl(JsonNode entity, string language) =>
    (string?)entity["sitelinks"]?[language + "wiki"]?["title"] is { } title
        ? $"https://{language}.wikipedia.org/wiki/{Uri.EscapeDataString(title.Replace(' ', '_'))}"
        : null;

static bool IsNotSenior(string team) => Regex.IsMatch(team,
    @"under-\d+|youth|reserves|academy|juvenil|castilla|olympic football|amateur football|schools|beach|national (association )?football B|\bB national|\b(II|B|C)$|atlètic$",
    RegexOptions.IgnoreCase);

static string SlugOf(string article) => Slug(Regex.Replace(article, @"\s*\(.*\)$", ""));

static string Slug(string name)
{
    var ascii = new string(name.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    return Regex.Replace(ascii.ToLowerInvariant().Replace("'", "").Replace("ć", "c"), "[^a-z0-9]+", "-").Trim('-');
}

internal sealed record Selection(
    Dictionary<string, LocalizedName> Countries,
    Dictionary<string, AwardChoice> Awards,
    Dictionary<string, NameChoice> Teams,
    Dictionary<string, NameChoice> Names,
    Dictionary<string, PhotoChoice> Photos,
    Dictionary<string, List<CareerEntry>> Corrections,
    List<Choice> Players);

internal sealed record Choice(string Article, string Position, string Country);

internal sealed record AwardChoice(string En, string He, Dictionary<string, List<int>> Winners);

internal sealed record NameChoice(string? En, string? He);

internal sealed record PhotoChoice(string? File, string? Author);
