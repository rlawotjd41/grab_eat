using System;
using System.Collections.Generic;

namespace GrabEatServer
{
    public class TurnGame
    {
        private const int MapSize = 5;
        private const int MaxHealth = 3;
        private const int MaxItems = 3;
        private const int AttackDamage = 1;

        private readonly List<GamePlayerState> players
            = new List<GamePlayerState>();

        private readonly List<GameItemState> items
            = new List<GameItemState>();

        private int currentPlayerIndex = 0;
        private int turnNumber = 1;
        private int winnerUserId = 0;

        public string GameId { get; } = Guid.NewGuid().ToString();

        public bool IsRunning { get; private set; } = true;

        // 게임 시작 및 초기 상태 설정
        public TurnGame(List<RoomMember> members)
        {
            int[,] startPositions =
            {
                { 0, 0 },
                { 4, 4 },
                { 4, 0 },
                { 0, 4 }
            };

            for (int index = 0;
                index < members.Count;
                index = index + 1)
            {
                players.Add(new GamePlayerState
                {
                    UserId = members[index].UserId,
                    Nickname = members[index].Nickname,
                    X = startPositions[index, 0],
                    Y = startPositions[index, 1],
                    Health = MaxHealth,
                    ItemCount = 0,
                    Score = 0
                });
            }

            // 초기 아이템 생성
            for (int index = 0;
                index < 4;
                index = index + 1)
            {
                SpawnItem();
            }
        }

        // 게임 요청 처리
        public GameResultPacket Handle(
            int userId, GameRequestPacket request)
        {
            GamePlayerState? player = FindPlayer(userId);

            if (player == null)
            {
                return new GameResultPacket
                {
                    Success = false,
                    Message = "경기 참여자가 아닙니다."
                };
            }

            if (request.Type == PacketType.GAME_INFO)
            {
                return GetResult(true, "현재 게임 상태입니다.");
            }

            if (IsRunning == false)
            {
                return GetResult(false, "종료된 게임입니다.");
            }

            if (player.Health <= 0)
            {
                return GetResult(false, "이미 탈락한 플레이어입니다.");
            }

            if (players[currentPlayerIndex].UserId == userId)
            {
                string message;

                if (request.Type == PacketType.GAME_MOVE)
                {
                    return MovePlayer(player, request.Direction);
                }
                else if (request.Type == PacketType.GAME_ATTACK)
                {
                    return AttackPlayer(player, request.TargetUserId);
                }
                else if (request.Type == PacketType.END_TURN)
                {
                    message = $"{player.Nickname}님이 턴을 넘겼습니다.";

                    NextTurn();

                    return GetResult(true, message);
                }

                return GetResult(false, "잘못된 요청입니다.");
            }

            return GetResult(false, "자신의 턴이 아닙니다.");
        }

        // 플레이어 이동
        private GameResultPacket MovePlayer(
            GamePlayerState player, string direction)
        {
            int nextX = player.X;
            int nextY = player.Y;

            switch ((direction ?? "").ToLowerInvariant())
            {
                case "w":
                    nextY = nextY + 1;
                    break;

                case "s":
                    nextY = nextY - 1;
                    break;

                case "a":
                    nextX = nextX - 1;
                    break;

                case "d":
                    nextX = nextX + 1;
                    break;

                default:
                    return GetResult(false, "잘못된 이동 방향입니다.");
            }

            if (nextX < 0 || nextX >= MapSize ||
                nextY < 0 || nextY >= MapSize)
            {
                return GetResult(false, "맵 밖으로 이동할 수 없습니다.");
            }

            foreach (GamePlayerState otherPlayer in players)
            {
                if (otherPlayer.Health > 0 &&
                    otherPlayer.X == nextX &&
                    otherPlayer.Y == nextY)
                {
                    return GetResult(false, "다른 플레이어가 있습니다.");
                }
            }

            player.X = nextX;
            player.Y = nextY;

            string message = $"{player.Nickname}님이 이동했습니다.";

            // 아이템 획득
            if (player.ItemCount < MaxItems)
            {
                GameItemState? item = items.Find(
                    itemState => itemState.X == player.X &&
                                 itemState.Y == player.Y);

                if (item == null)
                {
                    // 획득 가능한 아이템 없음
                }
                else
                {
                    player.ItemCount = player.ItemCount + 1;

                    items.Remove(item);

                    SpawnItem();

                    // MongoDB 아이템 획득 기록
                    GrabEatMongo.LogItem(
                        GameId,
                        turnNumber,
                        player.UserId,
                        "ACQUIRE",
                        player.ItemCount,
                        player.X,
                        player.Y,
                        0);

                    message = $"{player.Nickname}님이 아이템을 획득했습니다.";
                }
            }

            NextTurn();

            return GetResult(true, message);
        }

        // 아이템을 사용하여 상대방 공격
        private GameResultPacket AttackPlayer(
            GamePlayerState attacker, int targetUserId)
        {
            if (attacker.ItemCount <= 0)
            {
                return GetResult(false, "보유한 아이템이 없습니다.");
            }

            if (attacker.UserId == targetUserId)
            {
                return GetResult(false, "자신을 공격할 수 없습니다.");
            }

            GamePlayerState? target = FindPlayer(targetUserId);

            if (target == null || target.Health <= 0)
            {
                return GetResult(false, "공격할 수 없는 대상입니다.");
            }

            attacker.ItemCount = attacker.ItemCount - 1;

            target.Health = Math.Max(
                0, target.Health - AttackDamage);

            attacker.Score = attacker.Score + AttackDamage;

            // MongoDB 아이템 사용 기록
            GrabEatMongo.LogItem(
                GameId,
                turnNumber,
                attacker.UserId,
                "USE",
                attacker.ItemCount,
                attacker.X,
                attacker.Y,
                target.UserId);

            string message =
                $"{attacker.Nickname}님이 {target.Nickname}님을 공격했습니다.";

            if (target.Health == 0)
            {
                message = message + $" {target.Nickname}님 탈락!";
            }

            CheckWinner();

            if (IsRunning)
            {
                NextTurn();
            }
            else
            {
                message = message + $" {attacker.Nickname}님 승리!";
            }

            return GetResult(true, message);
        }

        // 아이템 생성
        private void SpawnItem()
        {
            while (true)
            {
                int x = Random.Shared.Next(MapSize);
                int y = Random.Shared.Next(MapSize);

                bool playerExists = players.Exists(
                    player => player.Health > 0 &&
                              player.X == x && player.Y == y);

                bool itemExists = items.Exists(
                    item => item.X == x && item.Y == y);

                if (playerExists == false &&
                    itemExists == false)
                {
                    items.Add(new GameItemState
                    {
                        X = x,
                        Y = y
                    });

                    return;
                }
            }
        }

        // 다음 생존자의 턴으로 변경
        private void NextTurn()
        {
            if (IsRunning == false)
            {
                return;
            }

            for (int count = 0;
                count < players.Count;
                count = count + 1)
            {
                currentPlayerIndex =
                    (currentPlayerIndex + 1) % players.Count;

                if (players[currentPlayerIndex].Health > 0)
                {
                    turnNumber = turnNumber + 1;
                    return;
                }
            }
        }

        // 승리 조건 확인
        private void CheckWinner()
        {
            int aliveCount = 0;
            int lastAliveUserId = 0;

            foreach (GamePlayerState player in players)
            {
                if (player.Health > 0)
                {
                    aliveCount = aliveCount + 1;
                    lastAliveUserId = player.UserId;
                }
            }

            if (aliveCount <= 1)
            {
                IsRunning = false;
                winnerUserId = lastAliveUserId;
            }
        }

        // 경기 중 퇴장 처리
        public void RemovePlayer(int userId)
        {
            if (IsRunning == false)
            {
                return;
            }

            GamePlayerState? player = FindPlayer(userId);

            if (player == null || player.Health <= 0)
            {
                return;
            }

            player.Health = 0;

            CheckWinner();

            if (IsRunning &&
                players[currentPlayerIndex].UserId == userId)
            {
                NextTurn();
            }
        }

        // 플레이어 검색
        private GamePlayerState? FindPlayer(int userId)
        {
            return players.Find(
                player => player.UserId == userId);
        }

        // 현재 게임 상태 반환
        public GameResultPacket GetResult(
            bool success, string message)
        {
            int currentUserId = 0;

            if (IsRunning)
            {
                currentUserId =
                    players[currentPlayerIndex].UserId;
            }

            List<GamePlayerState> playerSnapshot
                = new List<GamePlayerState>();

            foreach (GamePlayerState player in players)
            {
                playerSnapshot.Add(new GamePlayerState
                {
                    UserId = player.UserId,
                    Nickname = player.Nickname,
                    X = player.X,
                    Y = player.Y,
                    Health = player.Health,
                    ItemCount = player.ItemCount,
                    Score = player.Score
                });
            }

            return new GameResultPacket
            {
                Success = success,
                Message = message,
                GameId = GameId,
                TurnNumber = turnNumber,
                CurrentUserId = currentUserId,
                IsRunning = IsRunning,
                WinnerUserId = winnerUserId,
                Players = playerSnapshot.ToArray(),
                Items = items.ToArray()
            };
        }
    }
}
