using System;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GrabEatServer
{
    // MongoClient 하나를 공유하여 Grab_Eat 로그를 저장합니다.
    public static class MongoStore
    {
        private static IMongoDatabase? database;
        public static bool IsAvailable => database is not null;
        public static IMongoDatabase GrabEatDatabase => database!;

        public static async Task<bool> ConnectAsync()
        {
            if (string.IsNullOrWhiteSpace(Db.MongoConfig))
            {
                Console.WriteLine("[MongoDB] 연결 설정이 없습니다. 로그 저장을 생략합니다.");
                return false;
            }

            try
            {
                var client = new MongoClient(Db.MongoConfig);
                var grabEatDatabase = client.GetDatabase("grab_eat");
                await grabEatDatabase.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
                database = grabEatDatabase;
                Console.WriteLine("[MongoDB] 연결 성공 — grab_eat");
                return true;
            }
            catch (Exception exception)
            {
                database = null;
                Console.WriteLine($"[MongoDB] 연결 실패 — {exception.GetType().Name}");
                return false;
            }
        }
    }
}
