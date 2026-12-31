using System.Text.Json;

namespace NytaarsBingo.Api.Storage;

// One small JSON document in App_Data (the login log), kept in memory and written
// through like PlantStore: change a copy, write it to a temp file, move it into place, then swap.
public class JsonDoc<T>(string path) where T : class, new()
{
    readonly SemaphoreSlim _lock = new(1, 1);
    T? _doc;

    public async Task<T> ReadAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try { return Clone(await LoadAsync(ct)); }
        finally { _lock.Release(); }
    }

    public async Task<TResult> UpdateAsync<TResult>(Func<T, TResult> change, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var copy = Clone(await LoadAsync(ct));
            var result = change(copy);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            await using (var stream = File.Create(temp))
                await JsonSerializer.SerializeAsync(stream, copy, AppJson.Options, ct);
            File.Move(temp, path, overwrite: true);
            _doc = copy;
            return result;
        }
        finally { _lock.Release(); }
    }

    async Task<T> LoadAsync(CancellationToken ct)
    {
        if (_doc is not null) return _doc;
        if (!File.Exists(path)) return _doc = new T();
        await using var stream = File.OpenRead(path);
        return _doc = await JsonSerializer.DeserializeAsync<T>(stream, AppJson.Options, ct) ?? new T();
    }

    static T Clone(T doc) => JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(doc, AppJson.Options), AppJson.Options)!;
}
