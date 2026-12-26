using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace OtterBuddy.Core.Sync;

/// <param name="Rev">Stand des Dokuments; beim Schreiben muss er noch stimmen. null = darf noch nicht existieren.</param>
public sealed record RemoteDoc(string Id, string Blob, string? Rev);

public enum SyncProblem { Offline, Rules, NoDatabase, Quota, Other }
public sealed class SyncException(SyncProblem problem, string message) : Exception(message)
{
    public SyncProblem Problem => problem;
}

public interface IRemote
{
    /// <summary>Alles, was sich seit dem Lesezeichen geändert hat (null = von Anfang an).</summary>
    Task<(List<RemoteDoc> Docs, string? Cursor)> Pull(string? cursor, CancellationToken ct);
    /// <returns>false, wenn ein anderes Gerät schneller war. Dann wurde nichts geschrieben.</returns>
    Task<bool> Push(IReadOnlyList<RemoteDoc> docs, CancellationToken ct);
}

/// <summary>Cloud Firestore über die REST-Schnittstelle, ohne Anmeldung und ohne Zusatzbibliothek.</summary>
public sealed class Firestore(string project, string vault, HttpClient http, string host = "https://firestore.googleapis.com") : IRemote
{
    const int Page = 300;
    readonly string _root = $"projects/{project}/databases/(default)/documents";
    string Vault => $"{_root}/vaults/{vault}";

    public async Task<(List<RemoteDoc>, string?)> Pull(string? cursor, CancellationToken ct)
    {
        var docs = new List<RemoteDoc>();
        while (true)
        {
            var query = new JsonObject
            {
                ["from"] = new JsonArray(new JsonObject { ["collectionId"] = "items" }),
                ["orderBy"] = new JsonArray(Order("t"), Order("__name__")),
                ["limit"] = Page,
            };
            if (cursor?.Split('|') is [var time, var name])
                query["startAt"] = new JsonObject
                {
                    ["values"] = new JsonArray(new JsonObject { ["timestampValue"] = time }, new JsonObject { ["referenceValue"] = name }),
                    ["before"] = false,
                };
            var rows = (await Post($"{Vault}:runQuery", new JsonObject { ["structuredQuery"] = query }, ct)).AsArray();
            var n = 0;
            foreach (var row in rows)
            {
                if (row?["document"] is not { } d) continue;
                n++;
                var full = (string)d["name"]!;
                docs.Add(new RemoteDoc(full[(full.LastIndexOf('/') + 1)..], (string?)d["fields"]?["v"]?["stringValue"] ?? "", (string)d["updateTime"]!));
                cursor = (string)d["fields"]!["t"]!["timestampValue"]! + "|" + full;
            }
            if (n < Page) return (docs, cursor);
        }
    }

    static JsonObject Order(string field) => new() { ["field"] = new JsonObject { ["fieldPath"] = field }, ["direction"] = "ASCENDING" };

    public async Task<bool> Push(IReadOnlyList<RemoteDoc> docs, CancellationToken ct)
    {
        var writes = new JsonArray();
        foreach (var d in docs)
            writes.Add(new JsonObject
            {
                ["update"] = new JsonObject
                {
                    ["name"] = $"{Vault}/items/{d.Id}",
                    ["fields"] = new JsonObject { ["v"] = new JsonObject { ["stringValue"] = d.Blob } },
                },
                ["updateTransforms"] = new JsonArray(new JsonObject { ["fieldPath"] = "t", ["setToServerValue"] = "REQUEST_TIME" }),
                ["currentDocument"] = d.Rev is null ? new JsonObject { ["exists"] = false } : new JsonObject { ["updateTime"] = d.Rev },
            });
        try
        {
            await Post($"{_root}:commit", new JsonObject { ["writes"] = writes }, ct);
            return true;
        }
        catch (ConflictException) { return false; }
    }

    sealed class ConflictException : Exception;

    async Task<JsonNode> Post(string path, JsonObject body, CancellationToken ct)
    {
        HttpResponseMessage r;
        string text;
        try
        {
            using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            r = await http.PostAsync($"{host}/v1/{path}", content, ct);
            text = await r.Content.ReadAsStringAsync(ct);
        }
        catch (Exception e) when (e is HttpRequestException or IOException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new SyncException(SyncProblem.Offline, "Gerade keine Verbindung.");
        }
        using (r)
        {
            if (r.IsSuccessStatusCode) return JsonNode.Parse(text)!;
            if (r.StatusCode == HttpStatusCode.Conflict || text.Contains("FAILED_PRECONDITION") && text.Contains("stored version")
                || text.Contains("\"ABORTED\"") || text.Contains("\"ALREADY_EXISTS\"")) throw new ConflictException();
            throw r.StatusCode switch
            {
                HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized => new SyncException(SyncProblem.Rules, "Firebase lässt mich nicht rein. Sind die Regeln eingefügt und veröffentlicht?"),
                HttpStatusCode.NotFound => new SyncException(SyncProblem.NoDatabase, "Projekt oder Datenbank nicht gefunden. Stimmt die Projekt-ID?"),
                HttpStatusCode.TooManyRequests => new SyncException(SyncProblem.Quota, "Das Tageslimit von Firebase ist erreicht. Morgen geht es weiter."),
                >= HttpStatusCode.InternalServerError => new SyncException(SyncProblem.Offline, "Firebase antwortet gerade nicht."),
                _ => new SyncException(SyncProblem.Other, $"Firebase meldet Fehler {(int)r.StatusCode}."),
            };
        }
    }
}
