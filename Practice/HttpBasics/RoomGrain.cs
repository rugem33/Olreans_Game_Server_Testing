using Orleans;

public interface IRoomGrain : IGrainWithStringKey
{
    // 게임 참가 / 준비 / 시작
    Task<bool> TryJoinAsync(string playerId);
    Task<bool> SetReadyAsync(string playerId, bool isReady);
    Task<bool> TryStartAsync(string playerId);
    
    // 턴 진행 / 카드 사용 / 손패
    Task<bool> TryEndTurnAsync(string playerId, int battleNumber, int turnCount, Guid requestId);
    
    Task<bool> TryPlayCardAsync(string playerId, int battleNumver, int turnCount, int cardId, Guid requestId);

    // 보상
    Task<bool> TryChooseRewardAsync(string playerId, int battleNumber, int choice, Guid requestId);
    

    
    // 상태반환
    Task<int> GetCountAsync();
    Task<RoomPhase> GetPhaseAsync();
    Task<string?> GetCurrentPlayerAsync();
    Task<int> GetTurnCountAsync();
    Task<int> GetEnergyAsync();
    Task<int> GetEnemyHealthAsync();
    Task<int[]> GetHandAsync(string playerId);
    Task<int> GetBlockAsync(string playerId);
    Task<int> GetHealthAsync(string playerId);
    Task<int> GetBattleNumberAsync();
    Task<DeckCardDto[]> GetDeckAsync(string playerId);
}

public enum RoomPhase
    {
        Waiting, 
        InBattle,
        Won,
        Lost,
        Reward,
    }

public class RoomGrain : Grain, IRoomGrain
{
    // 플레이어 / 턴 상태 관리 
        private const int MaxPlayers = 2;
    private readonly Dictionary<string, bool> _readyByPlayers = new();
    private readonly Dictionary<(string PlayerId, Guid RequestId), CardRequestResult> _cardRequests = new();
    private readonly Dictionary<(string PlayerId, Guid RequestId), EndTurnRequestResult> _endTurnRequest = new();
    private string? _hostId;
    private RoomPhase _phase = RoomPhase.Waiting;
    private string? _currentPlayerId;
    private int _turnCount;
    private record CardRequestResult(int BattleNumber, int TurnCount, int CardId, bool Played);

    private record EndTurnRequestResult(int BattleNumber, int TurnCount, bool Ended);




    // 전투 관리
    private readonly Dictionary<string, int> _healthByPlayer = new();
    private const int StartingPlayerHealth = 20;
    private const int StartingEnemyHealth = 24;
    private const int EnergyPerTurn = 3;
    private const int CardCost = 1;
    private const int AttackDamage = 6;
    private const int EnemyAttackDamage = 7;
    private int _enemyHealth;
    private int _energy;

    // 손패 / 덱 관리
    private sealed class DeckState
    {
        public Queue<int> DrawPile{ get; } = new();
        public Queue<int> DiscardPile{ get; } = new();
        public List<int> OwnedCards { get; } = new();
    }

    private enum CardKind
    {
        Attack,
        Defend,
        HeavyAttack,
    }

    private readonly List<int> _hand = new();
    private readonly Dictionary<string, DeckState> _decks = new();
    private readonly Dictionary<int, CardKind> _cardKinds = new();
    private readonly Dictionary<string, int> _blockByPlayer = new();
    private int _nextCardId = 1;
    private const int StartingDeckSize = 10;
    private const int CardsPerTurn = 3;
    private const int DefenseAmount = 5;

    // 보상
    private static readonly CardKind[] RewardCards =
    {
        CardKind.Attack,
        CardKind.Defend,
        CardKind.HeavyAttack,
    };

    private readonly HashSet<string> _rewardConfirmed = new();
    private readonly Dictionary<(string PlayerId, Guid RequestId), ChooseRewardRequestResult> _rewardRequest = new();
    private int _battleNumber = 1;

    private record ChooseRewardRequestResult(int BattleNumber, int Choice, bool Rewarded);
    

    

    
    // 게임 참가 / 준비 / 시작
    public async Task<bool> TryJoinAsync(string playerId)
    {
        if(_phase != RoomPhase.Waiting || _readyByPlayers.Count >= MaxPlayers) return false;

        bool joined = _readyByPlayers.TryAdd(playerId, false);
        if(joined) _hostId ??= playerId;

        return joined;
    }

    public async Task<bool> SetReadyAsync(string playerId, bool isReady)
    {
        if(_phase != RoomPhase.Waiting|| !_readyByPlayers.ContainsKey(playerId)) return false;
        _readyByPlayers[playerId] = isReady;
        return true;
    }
    
    public async Task<bool> TryStartAsync(string playerId)
    {
        if(_phase != RoomPhase.Waiting || playerId != _hostId || _readyByPlayers.Count != MaxPlayers) return false;
        
        foreach(bool isReady in _readyByPlayers.Values)
        {
            if(!isReady) return false;
        }

        _phase = RoomPhase.InBattle;
        _currentPlayerId = _hostId;
        _turnCount = 1;
        _enemyHealth = StartingEnemyHealth;
        InitializeDecks();
        StartTurn();
        return true;
    }



    // 턴 진행 / 공격 
    public async Task<bool> TryEndTurnAsync(string playerId, int battleNumber, int turnCount, Guid requestId)
    {

        var key = (PlayerId: playerId, RequestId: requestId);

        if (_endTurnRequest.TryGetValue(key, out var previous))
        {
            return previous.BattleNumber == battleNumber
                && previous.TurnCount == turnCount
                && previous.Ended;
        }

        bool ended = await EndTurnCoreAsync(playerId, battleNumber, turnCount, requestId);
        _endTurnRequest.Add(key, new EndTurnRequestResult(battleNumber, turnCount, ended));
        
        return ended;
    }

    private async Task<bool> EndTurnCoreAsync(string playerId, int battleNumber, int turnCount, Guid requestId)
    {
        if(!IsCurrentTurn(playerId, battleNumber, turnCount) || _enemyHealth == 0) return false;

        foreach (int cardId in _hand)
        {
            _decks[playerId].DiscardPile.Enqueue(cardId);
        }

        _hand.Clear();

        string? nextPlayerId = null;

        if (playerId == _hostId)
        {
            foreach(string candidateId in _readyByPlayers.Keys)
            {
                if (candidateId != playerId && _healthByPlayer[candidateId] > 0)
                {
                    nextPlayerId = candidateId;
                    break;
                }
            }
        }

        if (nextPlayerId is null)
        {
            ResolveEnemyTurn();

            if (_hostId is string hostId && _healthByPlayer[hostId] > 0) nextPlayerId = hostId;
            else
            {
                foreach (string candidateId in _readyByPlayers.Keys)
                {
                    if(_healthByPlayer[candidateId] > 0)
                    {
                        nextPlayerId = candidateId;
                        break;
                    }
                }
            }
        }

        if (nextPlayerId is null)
        {
            FinishBattle(RoomPhase.Lost);
            return true;
        }
        
        _currentPlayerId = nextPlayerId;
        _turnCount++;
        StartTurn();
        
        return true;
    
    }

    public async Task<bool> TryPlayCardAsync(string playerId, int battleNumber, int turnCount, int cardId, Guid requestId)
    {
        var key = (PlayerId: playerId, RequestId: requestId);

        if (_cardRequests.TryGetValue(key, out var previous))
        {
            return previous.BattleNumber == battleNumber
                && previous.TurnCount == turnCount
                && previous.CardId == cardId
                && previous.Played;
        }

        bool played = await PlayCardCoreAsync(playerId, battleNumber, turnCount, cardId, requestId);
        _cardRequests.Add(key, new CardRequestResult(battleNumber, turnCount, cardId, played));

        return played;
    }
    
    private async Task<bool> PlayCardCoreAsync(string playerId, int battleNumber, int turnCount, int cardId, Guid requestId)
    {
        if(!IsCurrentTurn(playerId, battleNumber, turnCount) || _enemyHealth == 0 || _energy < CardCost) return false;

        if(!_cardKinds.TryGetValue(cardId, out CardKind kind) || !_hand.Remove(cardId)) return false;

        _decks[playerId].DiscardPile.Enqueue(cardId);
        _energy -= CardCost;

        switch(kind)
        {
            case CardKind.Attack:
                _enemyHealth = Math.Max(0, _enemyHealth - AttackDamage);
                break;
                
            case CardKind.Defend:
                _blockByPlayer[playerId] += DefenseAmount;
                break;
            case CardKind.HeavyAttack:
                _enemyHealth = Math.Max(0, _enemyHealth - 10);
                break;
        }       

        if(_enemyHealth == 0)
        {
            if(_battleNumber < 3)
            {
                _rewardConfirmed.Clear();
                FinishBattle(RoomPhase.Reward);
            }
            else FinishBattle(RoomPhase.Won);
        }

        return true;
    }

    private void StartTurn()
    {
        if (_currentPlayerId is not string playerId) return;

        _energy = EnergyPerTurn;
        DeckState deck = _decks[playerId];

        for (int i = 0; i < CardsPerTurn; i++)
        {
            if (deck.DrawPile.Count == 0)
            {
                while (deck.DiscardPile.TryDequeue(out int discardedCardId))
                {
                    deck.DrawPile.Enqueue(discardedCardId);
                }
            }

            if (!deck.DrawPile.TryDequeue(out int cardId)) break;
            _hand.Add(cardId);
        }
    }

    private void ResolveEnemyTurn()
    {
        foreach (string playerId in _readyByPlayers.Keys)
        {
            int health = _healthByPlayer[playerId];

            if (health == 0) continue;

            int blocked = Math.Min(_blockByPlayer[playerId], EnemyAttackDamage);
            int damageToHealth = EnemyAttackDamage - blocked;

            _healthByPlayer[playerId] = Math.Max(0, health - damageToHealth);
            _blockByPlayer[playerId] = 0;
        }
    }

    private void FinishBattle(RoomPhase result)
    {
        _phase = result;
        _currentPlayerId = null;
        _energy = 0;
    }

    private bool IsCurrentTurn(string playerId, int battleNumber, int turnCount)
    {
        return _phase == RoomPhase.InBattle
            && playerId == _currentPlayerId
            && battleNumber == _battleNumber
            && turnCount == _turnCount;
    }


    // 손패 / 덱
    public async Task<int[]> GetHandAsync(string playerId)
    {
        if(_phase != RoomPhase.InBattle || playerId != _currentPlayerId || _enemyHealth == 0) return Array.Empty<int>();

        return _hand.ToArray();
    }

    private void InitializeDecks()
    {
        foreach(string playerId in _readyByPlayers.Keys)
        {
            var deck = new DeckState();

            _blockByPlayer.Add(playerId, 0);
            _healthByPlayer.Add(playerId, StartingPlayerHealth);

            for (int i = 0; i < StartingDeckSize; i++)
            {
                int cardId = _nextCardId++;
                CardKind kind = i % 2 == 0 ? CardKind.Attack : CardKind.Defend;
                _cardKinds.Add(cardId, kind);
                deck.OwnedCards.Add(cardId);
                deck.DrawPile.Enqueue(cardId);
            }

            _decks.Add(playerId, deck);
        }
    }


    // 보상 
    public async Task<bool> TryChooseRewardAsync(string playerId, int battleNumber, int choice, Guid requestId)
    {
        var key = (PlayerId: playerId, RequestId: requestId);

        if (_rewardRequest.TryGetValue(key, out var previous))
        {
            return previous.BattleNumber == battleNumber
                && previous.Choice == choice
                && previous.Rewarded;
        }

        bool rewarded = await ChooseRewardCoreAsync(playerId, battleNumber, choice, requestId);
        _rewardRequest.Add(key, new ChooseRewardRequestResult(battleNumber, choice, rewarded));

        return rewarded;
    }

    private async Task<bool> ChooseRewardCoreAsync(string playerId, int battleNumber, int choice, Guid requestId)
    {
        if (_phase != RoomPhase.Reward || battleNumber != _battleNumber || 
        !_decks.TryGetValue(playerId, out DeckState? deck) || 
        choice < 0 || choice > RewardCards.Length) return false;

        if (!_rewardConfirmed.Add(playerId)) return false;

        if (choice > 0)
        {
            int cardId = _nextCardId++;
            _cardKinds.Add(cardId, RewardCards[choice - 1]);
            deck.OwnedCards.Add(cardId);
        }

        if(_rewardConfirmed.Count == _decks.Count) StartNextBattle();

        return true;
    }

    private void StartNextBattle()
    {
        _battleNumber++;
        _hand.Clear();

        foreach (var (playerId, deck) in _decks)
        {
            deck.DrawPile.Clear();
            deck.DiscardPile.Clear();

            foreach (int cardId in deck.OwnedCards)
            {
                deck.DrawPile.Enqueue(cardId);
            }

            _blockByPlayer[playerId] = 0;

            if (_healthByPlayer[playerId] == 0) _healthByPlayer[playerId] = StartingPlayerHealth / 2;
        }

        _enemyHealth = _battleNumber == 2 ? 40 : 60;
        _currentPlayerId = _hostId;
        _turnCount = 1;
        _phase = RoomPhase.InBattle;

        StartTurn();
    }

    private DeckCardDto[] SearchDecks(string playerId)
    {
        if (!_decks.TryGetValue(playerId, out var deck))
            return Array.Empty<DeckCardDto>();
        var cards = new DeckCardDto[deck.OwnedCards.Count];
        for (int i = 0; i < deck.OwnedCards.Count; i++)
        {
            int cardId = deck.OwnedCards[i];
            string kind = _cardKinds[cardId].ToString();
            cards[i] = new DeckCardDto(cardId, kind);
        }

        return cards;
    }


    // 상태반환
    public async Task<int> GetCountAsync()
    {
        return _readyByPlayers.Count;
    }

    public async Task<RoomPhase> GetPhaseAsync()
    {
        return _phase;
    }

    public async Task<string?> GetCurrentPlayerAsync()
    {
        return _currentPlayerId;
    }

    public async Task<int> GetTurnCountAsync()
    {
        return _turnCount;
    }

    public async Task<int> GetEnergyAsync()
    {
        return _energy;
    }

    public async Task<int> GetEnemyHealthAsync()
    {
        return _enemyHealth;
    } 
    
    public async Task<int> GetBlockAsync(string playerId)
    {
        return _blockByPlayer.GetValueOrDefault(playerId);
    }

    public async Task<int> GetHealthAsync(string playerId)
    {
        return _healthByPlayer.GetValueOrDefault(playerId);
    }

    public async Task<int> GetBattleNumberAsync()
    {
        return _battleNumber;
    }

    public async Task<DeckCardDto[]> GetDeckAsync(string playerId)
    {
        return SearchDecks(playerId);
    }
}

