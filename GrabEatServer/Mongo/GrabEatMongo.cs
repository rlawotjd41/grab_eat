using System;
using System.Threading.Channels;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using Newtonsoft.Json;

namespace GrabEatServer
{
    public static class GrabEatMongo
    {
        private static readonly Channel<
            (string CollectionName, BsonDocument Document)>
            logQueue = Channel.CreateUnbounded<
                (string CollectionName, BsonDocument Document)>();

        static GrabEatMongo()
        {
            _ = Task.Run(ProcessQueueAsync);
        }

        // MongoDB 로그를 순서대로 저장
        private static async Task ProcessQueueAsync()
        {
            await foreach (var log in
                logQueue.Reader.ReadAllAsync())
            {
                if (MongoStore.IsAvailable == false)
                {
                    continue;
                }

                try
                {
                    var collection =
                        MongoStore.GrabEatDatabase
                        .GetCollection<BsonDocument>(
                            log.CollectionName);

                    await collection.InsertOneAsync(log.Document);

                    Console.WriteLine(
                        $"[MongoDB] 로그 저장: {log.CollectionName}");
                }
                catch (Exception exception)
                {
                    Console.WriteLine(
                        $"[MongoDB 오류] {exception.GetType().Name}");
                }
            }
        }

        // 로그 저장 요청
        private static void SaveLog(
            string collectionName, BsonDocument document)
        {
            document.Add("created_at", DateTime.UtcNow);

            logQueue.Writer.TryWrite(
                (collectionName, document));
        }

        // 로그인 및 로그아웃 기록
        public static void LogLogin(
            string action, int userId, string nickname)
        {
            BsonDocument document = new BsonDocument
            {
                { "action", action },
                { "user_id", userId },
                { "nickname", nickname }
            };

            SaveLog("login_logs", document);
        }

        // 게임 진행 기록
        public static void LogGame(
            int packetType, int userId,
            GameResultPacket game)
        {
            string action = "";

            switch (packetType)
            {
                case PacketType.START_GAME:
                    action = "GAME_START";
                    break;

                case PacketType.GAME_MOVE:
                    action = "MOVE";
                    break;

                case PacketType.GAME_ATTACK:
                    action = "ATTACK";
                    break;

                case PacketType.END_TURN:
                    action = "END_TURN";
                    break;

                case PacketType.LEAVE_ROOM:
                    action = "PLAYER_LEFT";
                    break;

                default:
                    action = "UNKNOWN";
                    break;
            }

            BsonDocument document = new BsonDocument
            {
                { "game_id", game.GameId },
                { "action", action },
                { "user_id", userId },
                { "turn_number", game.TurnNumber },
                { "message", game.Message },
                { "is_running", game.IsRunning },
                { "winner_user_id", game.WinnerUserId },

                {
                    "state",
                    BsonDocument.Parse(
                        JsonConvert.SerializeObject(game))
                }
            };

            if (game.IsRunning == false)
            {
                document.Add("event_type", "GAME_END");

                BsonDocument matchDocument =
                    document.DeepClone().AsBsonDocument;

                matchDocument.Add("_id", game.GameId);

                SaveLog("match_logs", matchDocument);
            }

            SaveLog("game_logs", document);
        }

        // 아이템 획득 및 사용 기록
        public static void LogItem(
            string gameId, int turnNumber,
            int userId, string action,
            int itemCount, int x, int y,
            int targetUserId)
        {
            BsonDocument document = new BsonDocument
            {
                { "game_id", gameId },
                { "turn_number", turnNumber },
                { "user_id", userId },
                { "action", action },
                { "item_count", itemCount },
                { "x", x },
                { "y", y },
                { "target_user_id", targetUserId }
            };

            SaveLog("item_logs", document);
        }

        // 서버 오류 기록
        public static void LogError(
            string location, string errorType)
        {
            BsonDocument document = new BsonDocument
            {
                { "location", location },
                { "error_type", errorType }
            };

            SaveLog("error_logs", document);
        }
    }
}
