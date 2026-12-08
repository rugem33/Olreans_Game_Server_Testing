// See https://aka.ms/new-console-template for more information
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

IRoom room = new Room("A");

Console.WriteLine($"B 입장: {await room.TryJoinAsync("B")}");
Console.WriteLine($"A 준비: {room.SetReady("A", true)}");
Console.WriteLine($"A 시작 시도: {room.TryStart("A")}");

Console.WriteLine($"B 준비: {room.SetReady("B", true)}");
Console.WriteLine($"B 준비 해제: {room.SetReady("B", false)}");
Console.WriteLine($"B 시작 시도: {room.TryStart("B")}");
Console.WriteLine($"A 시작 시도: {room.TryStart("A")}");
Console.WriteLine($"현재 단계: {room.Phase}");
Console.WriteLine($"A 다시 시작 시도: {room.TryStart("A")}");
Console.WriteLine($"현재 플레이어 수: {room.PlayerCount}");

enum RoomPhase
{
    Waiting,
    InBattle,
}

interface IRoom
{
    RoomPhase Phase {get;}
    int PlayerCount {get;}

    Task<bool> TryJoinAsync(string playerId);
    bool SetReady(string playerId, bool isReady);
    bool TryStart(string playerId);
    
    
}
class Room : IRoom
{
    private const int MaxCapacity = 2;

    private readonly string _hostId;
    private readonly Dictionary<string, bool> _readyByPlayers = new();
    
    public RoomPhase Phase {get; private set;} = RoomPhase.Waiting;

    public Room(string hostId)
    {
        _hostId = hostId;
        _readyByPlayers.Add(hostId, false); 
    }

    public int PlayerCount => _readyByPlayers.Count;
    public async Task<bool> TryJoinAsync(string playerId)
    {
        if (Phase != RoomPhase.Waiting || _readyByPlayers.Count >= MaxCapacity) return false;

        bool joined = _readyByPlayers.TryAdd(playerId, false);
        return joined;
    }

    public bool SetReady(string playerId, bool isReady)
    {
        if(Phase != RoomPhase.Waiting || !_readyByPlayers.ContainsKey(playerId)) return false;

        _readyByPlayers[playerId] = isReady;
        return true;
    }

    public bool TryStart(string playerId)
    {
        if(Phase != RoomPhase.Waiting || playerId != _hostId) return false;

        if(_readyByPlayers.Count != MaxCapacity) return false;
        
        foreach(bool isReady in _readyByPlayers.Values)
        {
            if(!isReady) return false;
        }
        Phase = RoomPhase.InBattle;
        return true;
    }
    /*
    public bool TryLeave(string playerId)
    {
        if(_players.Count == 0) return false;
        return _players.Remove(playerId);
    }
    */
}