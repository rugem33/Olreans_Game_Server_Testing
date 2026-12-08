using Orleans;

public interface IRoomGrain : IGrainWithStringKey
{
    Task<bool> TryJoinAsync(string playerId);
    Task<int> GetCountAsync();
    Task<bool> SetReadyAsync(string playerId, bool isReady);
    Task<bool> TryStartAsync(string playerId);
    Task<bool> HasStartedAsync();
}

public class RoomGrain : Grain, IRoomGrain
{
    private const int MaxPlayers = 2;
    private readonly Dictionary<string, bool> _readyByPlayers = new();
    private string? _hostId;
    private bool _started;

    public async Task<bool> TryJoinAsync(string playerId)
    {
        if(_started || _readyByPlayers.Count >= MaxPlayers) return false;

        bool joined = _readyByPlayers.TryAdd(playerId, false);
        if(joined) _hostId ??= playerId;

        return joined;
    }

    public async Task<int> GetCountAsync()
    {
        return _readyByPlayers.Count;
    }

    public async Task<bool> SetReadyAsync(string playerId, bool isReady)
    {
        if(_started || !_readyByPlayers.ContainsKey(playerId)) return false;
        _readyByPlayers[playerId] = isReady;
        return true;
    }
    
    public async Task<bool> TryStartAsync(string playerId)
    {
        if(_started || playerId != _hostId || _readyByPlayers.Count != MaxPlayers) return false;
        
        foreach(bool isReady in _readyByPlayers.Values)
        {
            if(!isReady) return false;
        }

        _started = true;
        return true;
    }

    public async Task<bool> HasStartedAsync()
    {
        return _started;
    }
}

