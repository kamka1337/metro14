using System.Collections.Concurrent;
using System.Threading.Tasks;
using Content.Server.Database;
using Content.Shared.GameTicking;

namespace Content.Server._Stalker.StalkerDB;

public sealed partial class StalkerDbSystem : EntitySystem
{
    [Dependency] private IServerDbManager _dbManager = default!;

    public const string DefaultStalkerItems = "{\"AllItems\": []}";

    // login - json
    public ConcurrentDictionary<string, string> Stalkers = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerBeforeSpawnEvent>(BeforeSpawn);
    }

    public string GetInventoryJson(string login)
    {
        return !Stalkers.TryGetValue(login, out var value) ? "" : value;
    }

    public void SetInventoryJson(string login, string inputInventoryJson)
    {
        Stalkers[login] = inputInventoryJson;
        _dbManager.SetLoginItems(login, inputInventoryJson);
    }

    private void BeforeSpawn(PlayerBeforeSpawnEvent ev)
    {
        _ = LoadPlayer(ev.Player.Name);
    }

    public async Task LoadPlayer(string login, bool check = true)
    {
        if (Stalkers.ContainsKey(login))
            return;

        var items = await _dbManager.GetLoginItems(login);
        if (items == null)
        {
            items = DefaultStalkerItems;
            await _dbManager.SetLoginItems(login, DefaultStalkerItems);
        }

        Stalkers[login] = items;
    }

    public async Task LoadAllPlayers(string login)
    {
        await LoadPlayer(login);
    }

    public void ClearInventoryJson(string login)
    {
        Stalkers[login] = DefaultStalkerItems;
        _dbManager.SetLoginItems(login, DefaultStalkerItems);
    }

    public void ClearAllRepositories(string login)
    {
        ClearAllRegistries(login);
    }

    public void ClearAllRegistries(string login)
    {
        var prefixKeys = new List<string>();
        foreach (var key in Stalkers.Keys)
        {
            if (key.EndsWith(login))
                prefixKeys.Add(key);
        }

        foreach (var key in prefixKeys)
        {
            Stalkers[key] = DefaultStalkerItems;
            _dbManager.SetLoginItems(key, DefaultStalkerItems);
        }
    }
}
