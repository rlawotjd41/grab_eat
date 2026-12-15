using System;
using System.Threading.Channels;
using System.Threading.Tasks;
using Newtonsoft.Json;
using StackExchange.Redis;

namespace GrabEatServer
{
    public static class GrabEatRedis
    {
        private static readonly TimeSpan dataLifetime =
            TimeSpan.FromHours(24);

        private static readonly Channel<Func<IDatabase, Task>>
            redisQueue =
                Channel.CreateUnbounded<Func<IDatabase, Task>>();

        static GrabEatRedis()
        {
            _ = Task.Run(ProcessQueueAsync);
        }

        // Redis 작업을 순서대로 처리
        private static async Task ProcessQueueAsync()
        {
            await foreach (var operation in
                redisQueue.Reader.ReadAllAsync())
            {
                if (RedisCache.IsAvailable == false)
                {
                    continue;
                }

                try
                {
                    await operation(RedisCache.Db0);
                }
                catch (Exception exception)
                {
                    Console.WriteLine(
                        $"[Redis 오류] {exception.Message}");
                }
            }
        }

        // 로그인 세션 저장
        public static void SaveSession(int userId, int playerId)
        {
            redisQueue.Writer.TryWrite(async database =>
            {
                string key = $"grab_eat:session:{userId}";

                await database.StringSetAsync(
                    key, playerId.ToString(), dataLifetime);

                Console.WriteLine($"[Redis] 세션 저장: {userId}");
            });
        }

        // 로그인 세션 삭제
        public static void DeleteSession(int userId)
        {
            redisQueue.Writer.TryWrite(async database =>
            {
                string key = $"grab_eat:session:{userId}";

                await database.KeyDeleteAsync(key);

                Console.WriteLine($"[Redis] 세션 삭제: {userId}");
            });
        }

        // 방 정보 및 참여자 저장
        public static void SaveRoom(
            string roomCode, RoomMember[] members)
        {
            redisQueue.Writer.TryWrite(async database =>
            {
                string roomKey =
                    $"grab_eat:room:{roomCode}";

                string memberKey =
                    $"grab_eat:room:{roomCode}:members";

                await database.HashSetAsync(roomKey,
                    new HashEntry[]
                    {
                        new HashEntry("RoomCode", roomCode),
                        new HashEntry("HostUserId", members[0].UserId),
                        new HashEntry("PlayerCount", members.Length),
                        new HashEntry("MaxPlayers", 4)
                    });

                await database.KeyDeleteAsync(memberKey);

                foreach (RoomMember member in members)
                {
                    await database.SetAddAsync(
                        memberKey, member.UserId);
                }

                await database.KeyExpireAsync(
                    roomKey, dataLifetime);

                await database.KeyExpireAsync(
                    memberKey, dataLifetime);

                Console.WriteLine(
                    $"[Redis] 방 정보 저장: {roomCode}");
            });
        }

        // 빈 방 삭제
        public static void DeleteRoom(string roomCode)
        {
            redisQueue.Writer.TryWrite(async database =>
            {
                await database.KeyDeleteAsync(
                    $"grab_eat:room:{roomCode}");

                await database.KeyDeleteAsync(
                    $"grab_eat:room:{roomCode}:members");

                Console.WriteLine(
                    $"[Redis] 방 정보 삭제: {roomCode}");
            });
        }

        // 게임 진행 상태 저장
        public static void SaveGame(GameResultPacket game)
        {
            if (string.IsNullOrEmpty(game.GameId))
            {
                return;
            }

            redisQueue.Writer.TryWrite(async database =>
            {
                string gameKey =
                    $"grab_eat:game:{game.GameId}";

                string playerKey = gameKey + ":players";
                string itemKey = gameKey + ":inventory";
                string scoreKey = gameKey + ":scores";

                // 현재 턴 및 게임 상태
                await database.HashSetAsync(gameKey,
                    new HashEntry[]
                    {
                        new HashEntry(
                            "TurnNumber", game.TurnNumber),

                        new HashEntry(
                            "CurrentUserId", game.CurrentUserId),

                        new HashEntry(
                            "IsRunning", game.IsRunning.ToString()),

                        new HashEntry(
                            "WinnerUserId", game.WinnerUserId),

                        new HashEntry(
                            "MapItems",
                            JsonConvert.SerializeObject(game.Items))
                    });

                foreach (GamePlayerState player in game.Players)
                {
                    string userId = player.UserId.ToString();

                    // 위치 및 체력
                    await database.HashSetAsync(
                        playerKey,
                        userId,
                        JsonConvert.SerializeObject(player));

                    // 보유 아이템 수량
                    await database.HashSetAsync(
                        itemKey,
                        userId,
                        player.ItemCount);

                    // 실시간 점수
                    await database.SortedSetAddAsync(
                        scoreKey,
                        userId,
                        player.Score);
                }

                TimeSpan lifetime = dataLifetime;

                if (game.IsRunning == false)
                {
                    lifetime = TimeSpan.FromMinutes(10);
                }

                await database.KeyExpireAsync(gameKey, lifetime);
                await database.KeyExpireAsync(playerKey, lifetime);
                await database.KeyExpireAsync(itemKey, lifetime);
                await database.KeyExpireAsync(scoreKey, lifetime);

                Console.WriteLine(
                    $"[Redis] 게임 상태 저장: 턴 {game.TurnNumber}");
            });
        }
    }
}
