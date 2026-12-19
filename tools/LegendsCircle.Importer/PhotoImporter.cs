using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LegendsCircle.Core.Players;

namespace LegendsCircle.Importer;

/// <summary>Downloads scaled-down photos from Wikimedia Commons with their credit. Only free licences are accepted.</summary>
public sealed class PhotoImporter(WikiClient wiki, List<string> problems)
{
    private const string Commons = "https://commons.wikimedia.org/w/api.php";

    /// <param name="files">Our name for each photo, and its file name on Commons.</param>
    /// <param name="authors">Author texts that replace the ones on Commons.</param>
    public async Task<Dictionary<string, PhotoEntry>> ImportAsync(
        IReadOnlyDictionary<string, string> files, IReadOnlyDictionary<string, string> authors, string folder, int width)
    {
        Directory.CreateDirectory(folder);
        var photos = new Dictionary<string, PhotoEntry>();
        foreach (var batch in files.Chunk(50))
        {
            var result = await wiki.GetJsonAsync(Commons, ("action", "query"), ("prop", "imageinfo"),
                ("iiprop", "url|extmetadata|mime"), ("iiurlwidth", $"{width}"), ("titles", string.Join('|', batch.Select(b => "File:" + b.Value))));
            var pages = result["query"]!["pages"]!.AsArray().ToDictionary(p => Normalize((string)p!["title"]!), p => p!);
            foreach (var (name, file) in batch)
            {
                if (!pages.TryGetValue(Normalize("File:" + file), out var page) || page["imageinfo"]?[0] is not { } info)
                {
                    problems.Add($"{name}: photo '{file}' not found on Commons");
                    continue;
                }

                var meta = info["extmetadata"]!;
                var license = PlainText(meta["LicenseShortName"]);
                var author = authors.GetValueOrDefault(name) ?? CleanAuthor(PlainText(meta["Artist"]));
                if (author.Length > 120)
                {
                    problems.Add($"{name}: the author text needs a short version");
                }

                if (!IsFree(license))
                {
                    problems.Add($"{name}: licence '{license}' is not accepted");
                    continue;
                }

                var extension = (string)info["mime"]! switch { "image/jpeg" or "image/tiff" => ".jpg", "image/png" => ".png", _ => null };
                if (extension is null)
                {
                    problems.Add($"{name}: unsupported photo type {info["mime"]}");
                    continue;
                }

                var target = Path.Combine(folder, name + extension);
                if (!File.Exists(target))
                {
                    await File.WriteAllBytesAsync(target, await wiki.GetBytesAsync((string)info["thumburl"]!));
                    await Task.Delay(300);
                }

                photos[name] = new PhotoEntry(name + extension, (string)info["descriptionurl"]!,
                    author.Length == 0 ? "Unknown author" : author, license, (string?)meta["LicenseUrl"]?["value"]);
            }
        }

        return photos;
    }

    private static string CleanAuthor(string author) =>
        Regex.Replace(author, @"^Unknown( author)?( Unknown( author)?)+$", "Unknown author").Replace(" ( talk )", "");

    private static bool IsFree(string license) =>
        Regex.IsMatch(license, @"^(CC0|CC BY(-SA)? \d|Public domain|PD|No restrictions|Attribution$|KOGL)", RegexOptions.IgnoreCase);

    private static string PlainText(JsonNode? field) => Regex.Replace(
        WebUtility.HtmlDecode(Regex.Replace((string?)field?["value"] ?? "", "<[^>]+>", " ")), @"\s+", " ").Trim();

    private static string Normalize(string title) => title.Replace('_', ' ').Normalize(NormalizationForm.FormC);
}
