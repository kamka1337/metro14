using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Metro.Roles;

/// <summary>
/// Enforces a simultaneous 14-player cap on Red Line and Metromacht fighter roles
/// and locks players who choose those roles to them until the end of the round.
/// </summary>
public sealed partial class MetroRoleLimitSystem : EntitySystem
{
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ServerStationJobsSystem _stationJobs = default!;

    private const int MaxFightersPerFaction = 14;

    private static readonly ProtoId<JobPrototype>[] LimitedFighterJobs =
    [
        "MetroRedLineFighter",
        "MetroMetromachtFighter",
    ];

    private readonly Dictionary<NetUserId, ProtoId<JobPrototype>> _lockedPlayers = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<StationJobsGetCandidatesEvent>(OnStationJobsGetCandidates);
        SubscribeLocalEvent<IsRoleAllowedEvent>(OnIsRoleAllowed);
        SubscribeLocalEvent<GetDisallowedJobsEvent>(OnGetDisallowedJobs);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (_lockedPlayers.ContainsKey(args.Session.UserId))
            _stationJobs.UpdateJobsAvailable();
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _lockedPlayers.Clear();
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (ev.JobId == null)
            return;

        var jobId = new ProtoId<JobPrototype>(ev.JobId);
        if (IsLimitedJob(jobId))
        {
            _lockedPlayers[ev.Player.UserId] = jobId;
            _stationJobs.UpdateJobsAvailable();
        }
    }

    private void OnStationJobsGetCandidates(ref StationJobsGetCandidatesEvent ev)
    {
        if (_lockedPlayers.TryGetValue(ev.Player, out var lockedJob))
        {
            var overCap = GetActiveCount(lockedJob) > MaxFightersPerFaction;
            for (var i = ev.Jobs.Count - 1; i >= 0; i--)
            {
                if (ev.Jobs[i] != lockedJob || overCap)
                    ev.Jobs.RemoveSwap(i);
            }

            return;
        }

        for (var i = ev.Jobs.Count - 1; i >= 0; i--)
        {
            var job = ev.Jobs[i];
            if (IsLimitedJob(job) && GetActiveCount(job) >= MaxFightersPerFaction)
                ev.Jobs.RemoveSwap(i);
        }
    }

    private void OnIsRoleAllowed(ref IsRoleAllowedEvent ev)
    {
        if (ev.Jobs is null)
            return;

        if (_lockedPlayers.TryGetValue(ev.Player.UserId, out var lockedJob))
        {
            if (GetActiveCount(lockedJob) > MaxFightersPerFaction)
            {
                ev.Cancelled = true;
                return;
            }

            foreach (var job in ev.Jobs)
            {
                if (job != lockedJob)
                {
                    ev.Cancelled = true;
                    return;
                }
            }

            return;
        }

        foreach (var job in ev.Jobs)
        {
            if (IsLimitedJob(job) && GetActiveCount(job) >= MaxFightersPerFaction)
            {
                ev.Cancelled = true;
                return;
            }
        }
    }

    private void OnGetDisallowedJobs(ref GetDisallowedJobsEvent ev)
    {
        if (_lockedPlayers.TryGetValue(ev.Player.UserId, out var lockedJob))
        {
            var overCap = GetActiveCount(lockedJob) > MaxFightersPerFaction;
            foreach (var job in _prototypeManager.EnumeratePrototypes<JobPrototype>())
            {
                if (job.ID != lockedJob.Id || overCap)
                    ev.Jobs.Add(job.ID);
            }

            return;
        }

        foreach (var limitedJob in LimitedFighterJobs)
        {
            if (GetActiveCount(limitedJob) >= MaxFightersPerFaction)
                ev.Jobs.Add(limitedJob);
        }
    }

    private int GetActiveCount(ProtoId<JobPrototype> job)
    {
        var count = 0;
        foreach (var (userId, lockedJob) in _lockedPlayers)
        {
            if (lockedJob != job)
                continue;

            if (_playerManager.TryGetSessionById(userId, out var session) &&
                session.Status != SessionStatus.Disconnected)
            {
                count++;
            }
        }

        return count;
    }

    public int GetRemainingSlots(ProtoId<JobPrototype> job)
    {
        return Math.Max(0, MaxFightersPerFaction - GetActiveCount(job));
    }

    public static bool IsLimitedJob(ProtoId<JobPrototype> job)
    {
        foreach (var limited in LimitedFighterJobs)
        {
            if (limited == job)
                return true;
        }

        return false;
    }
}
