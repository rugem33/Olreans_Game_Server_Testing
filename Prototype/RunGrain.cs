using Orleans;

public interface IRunGrain : IGrainWithGuidKey
{
    Task CreateAsync();
    Task<int> JoinAsync();
    Task<int> GetPlayerCountAsync();
}

public class RunGrain : Grain, IRunGrain
{
    private int _players;

    public Task CreateAsync()
    {
        if (_players == 0)
            _players = 1;

        return Task.CompletedTask;
    }

    public Task<int> JoinAsync()
    {
        if (_players == 0)
            return Task.FromResult(0);

        if (_players == 2)
            return Task.FromResult(-1);

        _players++;
        return Task.FromResult(_players);
    }

    public Task<int> GetPlayerCountAsync() => Task.FromResult(_players);
}
