& {
    $room = "http://localhost:5080/rooms/lesson21-$([guid]::NewGuid().ToString('N'))"

    function Check-Post($path, $body, $expected, $label) {
        $json = $body | ConvertTo-Json -Compress
        $status = $json | curl.exe -sS -o NUL -w '%{http_code}' -H 'Content-Type: application/json' --data-binary '@-' "$room/$path"
        if ($LASTEXITCODE -ne 0 -or $status -ne "$expected") {
            throw "$label expected $expected, got $status"
        }
        Write-Host "PASS $label ($status)"
    }

    foreach ($player in 'p1', 'p2') {
        Check-Post 'join' @{ playerId = $player } 200 "$player join"
        Check-Post 'ready' @{ playerId = $player; isReady = $true } 200 "$player ready"
    }
    Check-Post 'start' @{ playerId = 'p1' } 200 'start'

    $turn = @{ playerId = 'p1'; battleNumber = 1; turnCount = 1 }
    Check-Post 'end-turn' $turn 400 'turn without ID'
    $turn.requestId = [guid]::NewGuid().ToString()
    Check-Post 'end-turn' $turn 200 'first turn end'
    Check-Post 'end-turn' $turn 200 'same turn request'
    $turn.turnCount = 2
    Check-Post 'end-turn' $turn 409 'same turn ID, different input'
    $state = Invoke-RestMethod $room
    if ($state.turnCount -ne 2 -or $state.currentPlayer -ne 'p2') { throw 'Unexpected turn state' }
    Write-Host 'PASS turn advanced once'

    for ($i = 0; $i -lt 4; $i++) {
        $state = Invoke-RestMethod $room
        if ($state.phase -eq 'Reward') { break }
        $player = $state.currentPlayer
        $hand = Invoke-RestMethod "$room/hand?playerId=$player"
        foreach ($card in ($hand.cardIds | Where-Object { $_ % 2 -eq 1 } | Select-Object -First 3)) {
            Check-Post 'play-card' @{ playerId = $player; battleNumber = 1; turnCount = $state.turnCount; cardId = $card; requestId = [guid]::NewGuid().ToString() } 200 'attack'
            if ((Invoke-RestMethod $room).phase -eq 'Reward') { break }
        }
        if ((Invoke-RestMethod $room).phase -eq 'Reward') { break }
        Check-Post 'end-turn' @{ playerId = $player; battleNumber = 1; turnCount = $state.turnCount; requestId = [guid]::NewGuid().ToString() } 200 'advance battle'
    }
    if ((Invoke-RestMethod $room).phase -ne 'Reward') { throw 'Reward phase not reached' }

    $reward = @{ playerId = 'p1'; battleNumber = 1; choice = 1 }
    Check-Post 'reward' $reward 400 'reward without ID'
    $reward.requestId = [guid]::NewGuid().ToString()
    Check-Post 'reward' $reward 200 'first reward'
    Check-Post 'reward' $reward 200 'same reward request'
    if ((Invoke-RestMethod $room).phase -ne 'Reward') { throw 'Battle advanced before p2 confirmed' }

    Check-Post 'reward' @{ playerId = 'p2'; battleNumber = 1; choice = 0; requestId = [guid]::NewGuid().ToString() } 200 'p2 confirms reward'
    Check-Post 'reward' $reward 200 'retry after battle advanced'
    $reward.choice = 2
    Check-Post 'reward' $reward 409 'same reward ID, different choice'
    if ((Invoke-RestMethod $room).battleNumber -ne 2) { throw 'Unexpected battle number' }
    Write-Host 'PASS Lesson 21'
}