#:property PublishAot=false
// Oli's Pinboard – Live-Board von der Kommandozeile lesen und ändern.
// Gleiche Verschlüsselung wie OlisPinboard-Live.html (Raum = SHA-256, Inhalt = AES-GCM, Schlüssel = PBKDF2).
//
//   dotnet run tools/pinboard/pinboard.cs -- list            Zettel lesbar auflisten
//   dotnet run tools/pinboard/pinboard.cs -- dump            alle Elemente als JSON
//   dotnet run tools/pinboard/pinboard.cs -- apply ops.json  Änderungen anwenden
//
// ops.json ist eine Liste:
//   { "op": "add", "item": { "type": "note", "text": "...", "x": 0, "y": 0, "color": "yellow", "check": false } }
//   { "op": "set", "id": "<id>", "props": { "text": "...", "check": true, "x": 100 } }   (null entfernt ein Feld)
//   { "op": "del", "id": "<id>" }
// Zugangsdaten stehen in .pinboard.json im Projektordner (nicht im Git): { "name": "...", "password": "..." }

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

const string Db = "https://olis-pinboard-default-rtdb.europe-west1.firebasedatabase.app";

var cfgPath = FindConfig();
var cfg = JsonNode.Parse(File.ReadAllText(cfgPath))!;
string name = cfg["name"]!.GetValue<string>().Trim().ToLowerInvariant();
string pw = cfg["password"]!.GetValue<string>();

string room = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"olis-pinboard/room/{name}/{pw}")));
byte[] key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pw), Encoding.UTF8.GetBytes("olis-pinboard/key/" + name),
    200000, HashAlgorithmName.SHA256, 32);
var http = new HttpClient();
string Url(string p) => $"{Db}/rooms/{room}/{p}.json";

var cmd = args.Length > 0 ? args[0] : "list";
var items = await LoadMap("items");
var links = await LoadMap("links");
var orderRaw = await GetJson("meta/order");
var order = orderRaw is JsonValue ov ? Open(ov.GetValue<string>()).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() : new List<string>();

switch (cmd)
{
    case "list": List(); break;
    case "dump": Console.WriteLine(new JsonObject { ["items"] = ToArr(Ordered()), ["links"] = ToArr(links.Values) }.ToJsonString(new JsonSerializerOptions { WriteIndented = true })); break;
    case "apply": await Apply(args[1]); break;
    default: Console.Error.WriteLine("Befehle: list | dump | apply <ops.json>"); return 1;
}
return 0;

// ---------------------------------------------------------------------------

void List()
{
    Console.WriteLine($"Board \"{cfg["name"]}\": {items.Count} Elemente, {links.Count} Verbindungen");
    foreach (var it in Ordered())
    {
        string type = it["type"]?.GetValue<string>() ?? "?";
        string chk = it["check"] is JsonValue c ? (c.GetValue<bool>() ? "[x] " : "[ ] ") : "";
        string text = (it["text"]?.GetValue<string>() ?? "").Replace("\n", " / ");
        Console.WriteLine($"{it["id"],-12} {type,-6} {it["color"],-7} x={Num(it["x"]),5} y={Num(it["y"]),5} w={Num(it["w"]),4} h={Num(it["h"]),4}  {chk}{text}");
    }
}

async Task Apply(string file)
{
    var ops = JsonNode.Parse(File.ReadAllText(file))!.AsArray();
    var up = new JsonObject();
    foreach (var op in ops)
    {
        string kind = op!["op"]!.GetValue<string>();
        if (kind == "add")
        {
            var it = op["item"]!.AsObject().DeepClone().AsObject();
            string type = it["type"]?.GetValue<string>() ?? "note";
            var def = type switch
            {
                "frame" => (w: 660, h: 440, color: "gray", fs: 16),
                "text" => (w: 260, h: 46, color: "white", fs: 26),
                _ => (w: 180, h: 130, color: "yellow", fs: 16),
            };
            it["type"] = type;
            it["id"] ??= Uid();
            it["w"] ??= def.w; it["h"] ??= def.h; it["color"] ??= def.color; it["fs"] ??= def.fs; it["text"] ??= "";
            it["x"] ??= 0; it["y"] ??= 0;
            string id = it["id"]!.GetValue<string>();
            items[id] = it;
            if (type == "frame") order.Insert(0, id); else order.Add(id);
            up["items/" + id] = Seal(it.ToJsonString());
            Console.WriteLine($"+ {id} {type} {it["text"]}");
        }
        else if (kind == "set")
        {
            string id = op["id"]!.GetValue<string>();
            if (!items.TryGetValue(id, out var it)) { Console.Error.WriteLine($"! {id} nicht gefunden"); continue; }
            foreach (var (k, v) in op["props"]!.AsObject())
            {
                if (v is null) it.Remove(k); else it[k] = v.DeepClone();
                if (k == "text") it.Remove("html");       // Formatierung passt nicht mehr zum neuen Text
            }
            up["items/" + id] = Seal(it.ToJsonString());
            Console.WriteLine($"~ {id} {it["text"]}");
        }
        else if (kind == "del")
        {
            string id = op["id"]!.GetValue<string>();
            items.Remove(id); order.Remove(id);
            up["items/" + id] = null;
            foreach (var (lid, l) in links.ToList())
                if (l["from"]?.GetValue<string>() == id || l["to"]?.GetValue<string>() == id) { links.Remove(lid); up["links/" + lid] = null; }
            Console.WriteLine($"- {id}");
        }
    }
    // Reihenfolge: bekannte zuerst, fehlende hinten anhängen
    foreach (var id in items.Keys) if (!order.Contains(id)) order.Add(id);
    order.RemoveAll(id => !items.ContainsKey(id));
    up["meta/order"] = Seal(string.Join(",", order));
    var res = await http.PatchAsync($"{Db}/rooms/{room}.json", new StringContent(up.ToJsonString(), Encoding.UTF8, "application/json"));
    res.EnsureSuccessStatusCode();
    Console.WriteLine($"OK: {ops.Count} Änderung(en) gesendet.");
}

IEnumerable<JsonObject> Ordered()
{
    var pos = order.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
    return items.Values.OrderBy(it => pos.TryGetValue(it["id"]!.GetValue<string>(), out var p) ? p : int.MaxValue)
        .ThenBy(it => Num(it["y"])).ThenBy(it => Num(it["x"]));
}

async Task<Dictionary<string, JsonObject>> LoadMap(string path)
{
    var d = new Dictionary<string, JsonObject>();
    if (await GetJson(path) is JsonObject o)
        foreach (var (id, v) in o)
            if (v is JsonValue s) d[id] = JsonNode.Parse(Open(s.GetValue<string>()))!.AsObject();
    return d;
}

async Task<JsonNode?> GetJson(string path)
{
    var res = await http.GetAsync(Url(path));
    res.EnsureSuccessStatusCode();
    return JsonNode.Parse(await res.Content.ReadAsStringAsync());
}

string Seal(string plain)
{
    var iv = RandomNumberGenerator.GetBytes(12);
    var pt = Encoding.UTF8.GetBytes(plain);
    var ct = new byte[pt.Length]; var tag = new byte[16];
    using var aes = new AesGcm(key, 16);
    aes.Encrypt(iv, pt, ct, tag);
    return Convert.ToBase64String([.. iv, .. ct, .. tag]);   // wie WebCrypto: IV + Ciphertext + Tag
}

string Open(string b64)
{
    var u = Convert.FromBase64String(b64);
    var iv = u[..12]; var ct = u[12..^16]; var tag = u[^16..];
    var pt = new byte[ct.Length];
    using var aes = new AesGcm(key, 16);
    aes.Decrypt(iv, ct, tag, pt);
    return Encoding.UTF8.GetString(pt);
}

static string Uid()
{
    const string a = "0123456789abcdefghijklmnopqrstuvwxyz";
    var r = new string(Enumerable.Range(0, 7).Select(_ => a[RandomNumberGenerator.GetInt32(36)]).ToArray());
    long t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); var s = "";
    do { s = a[(int)(t % 36)] + s; t /= 36; } while (t > 0);
    return r + s[^4..];
}

static double Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
static JsonArray ToArr(IEnumerable<JsonObject> xs) => new(xs.Select(x => (JsonNode)x.DeepClone()).ToArray());

static string FindConfig()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
    {
        var p = Path.Combine(dir.FullName, ".pinboard.json");
        if (File.Exists(p)) return p;
    }
    throw new FileNotFoundException(".pinboard.json nicht gefunden (Projektordner).");
}
