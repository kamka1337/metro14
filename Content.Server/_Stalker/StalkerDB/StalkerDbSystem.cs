using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.GameTicking;

namespace Content.Server._Stalker.StalkerDB;

public sealed partial class StalkerDbSystem : EntitySystem
{
    [Dependency] private IServerDbManager _dbManager = default!;

    public const string DefaultStalkerItems = "{\"AllItems\": []}";

    private static readonly string[] KnownPrefixes =
    [
        "MetroStalker",
        "MetroBandit",
        "MetroRedLine",
        "MetroMetromacht",
    ];

    // login - json
    public ConcurrentDictionary<string, string> Stalkers = new();
    private readonly ConcurrentDictionary<string, Task> _loadTasks = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _writeLocks = new();
    private readonly ConcurrentDictionary<string, byte> _registeredPrefixes = new();
    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        base.Initialize();
        _sawmill = Logger.GetSawmill("stalker.db");
        foreach (var prefix in KnownPrefixes)
        {
            _registeredPrefixes[prefix] = 0;
        }

        SubscribeLocalEvent<PlayerBeforeSpawnEvent>(BeforeSpawn);
    }

    public void RegisterPrefix(string prefix)
    {
        if (!string.IsNullOrEmpty(prefix))
            _registeredPrefixes[prefix] = 0;
    }

    public bool IsLoaded(string login)
    {
        return Stalkers.ContainsKey(login);
    }

    public string GetInventoryJson(string login)
    {
        return !Stalkers.TryGetValue(login, out var value) ? "" : value;
    }

    public bool TryGetInventoryJson(string login, out string value)
    {
        return Stalkers.TryGetValue(login, out value!);
    }

    public void SetInventoryJson(string login, string inputInventoryJson)
    {
        if (!Stalkers.ContainsKey(login))
        {
            _sawmill.Warning($"Refused to overwrite unloaded stash key '{login}' before DB load completed.");
            return;
        }

        Stalkers[login] = inputInventoryJson;
        _ = PersistSerializedAsync(login, inputInventoryJson);
    }

    private async Task PersistSerializedAsync(string login, string json)
    {
        var gate = _writeLocks.GetOrAdd(login, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            // Persist latest value so out-of-order tasks cannot regress saved data.
            var latest = Stalkers.TryGetValue(login, out var current) ? current : json;
            await _dbManager.SetLoginItems(login, latest);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to persist stash '{login}': {e}");
        }
        finally
        {
            gate.Release();
        }
    }

    private void BeforeSpawn(PlayerBeforeSpawnEvent ev)
    {
        var name = ev.Player.Name;
        _ = LoadPlayer(name);
        foreach (var prefix in _registeredPrefixes.Keys)
        {
            _ = LoadPlayer(prefix + name);
        }
    }

    public Task LoadPlayer(string login, bool check = true)
    {
        if (Stalkers.ContainsKey(login))
            return Task.CompletedTask;

        return _loadTasks.GetOrAdd(login, key => LoadPlayerCoreAsync(key));
    }

    private async Task LoadPlayerCoreAsync(string login)
    {
        try
        {
            if (Stalkers.ContainsKey(login))
                return;

            var items = await _dbManager.GetLoginItems(login);
            if (items == null)
            {
                items = DefaultStalkerItems;
                await _dbManager.SetLoginItems(login, DefaultStalkerItems);
            }

            Stalkers.TryAdd(login, items);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to load stash '{login}': {e}");
        }
        finally
        {
            _loadTasks.TryRemove(login, out _);
        }
    }

    public async Task LoadAllPlayers(string login)
    {
        await LoadPlayer(login);
        foreach (var prefix in _registeredPrefixes.Keys)
        {
            await LoadPlayer(prefix + login);
        }
    }

    public void ClearInventoryJson(string login)
    {
        Stalkers[login] = DefaultStalkerItems;
        _ = PersistSerializedAsync(login, DefaultStalkerItems);
    }

    public void ClearAllRepositories(string login)
    {
        ClearAllRegistries(login);
    }

    public bool MatchesLogin(string storageKey, string login)
    {
        if (storageKey == login)
            return true;

        foreach (var prefix in _registeredPrefixes.Keys)
        {
            if (storageKey == prefix + login)
                return true;
        }

        return false;
    }

    public void ClearAllRegistries(string login)
    {
        var matchedKeys = new List<string>();
        foreach (var key in Stalkers.Keys)
        {
            if (MatchesLogin(key, login))
                matchedKeys.Add(key);
        }

        foreach (var key in matchedKeys)
        {
            Stalkers[key] = DefaultStalkerItems;
            _ = PersistSerializedAsync(key, DefaultStalkerItems);
        }
    }
}
