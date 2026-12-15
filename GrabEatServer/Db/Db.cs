using System;
using System.IO;
using System.Threading.Tasks;
using MySqlConnector;
using Newtonsoft.Json;

namespace GrabEatServer
{
    // 설정 파일과 MySQL 연결 관리
    public static class Db
    {
        private const string SETTINGS_FILE = "dbsettings.json";

        /// <summary>dbsettings.json 에서 읽은 연결 문자열</summary>
        public static string ConnectionString { get; private set; } = "";

        /// <summary>DB 를 쓸 수 있는 상태인가 (시작할 때 확인)</summary>
        public static bool IsAvailable { get; private set; }

        /// <summary>
        /// [9주차] dbsettings.json 의 Redis 주소
        ///   "127.0.0.1:6379"  — 주소:포트 (Redis 기본 포트 6379)
        /// </summary>
        public static string RedisConfig { get; private set; } = "";

        /// <summary>
        /// [10주차] dbsettings.json 의 MongoDB 주소
        ///   "mongodb://127.0.0.1:27017/?serverSelectionTimeoutMS=3000"
        ///   serverSelectionTimeoutMS : 서버를 못 찾으면 몇 ms 만에 포기할지 (기본 30000 = 30초!)
        /// </summary>
        public static string MongoConfig { get; private set; } = "";

        private class Settings
        {
            public string ConnectionString { get; set; } = "";
            public string Redis            { get; set; } = "";   // 9주차 추가
            public string Mongo            { get; set; } = "";   // 10주차 추가
        }

        /// <summary>설정 파일 읽기</summary>
        public static bool LoadSettings()
        {
            string path = Path.Combine(AppContext.BaseDirectory, SETTINGS_FILE);

            if (!File.Exists(path))
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"[DB] {SETTINGS_FILE} 가 없습니다.");
                Console.WriteLine("     dbsettings.sample.json 을 복사해서 dbsettings.json 으로 만들고");
                Console.WriteLine("     비밀번호를 적은 뒤 다시 빌드하세요.");
                Console.ResetColor();
                return false;
            }

            Settings? s = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(path));
            ConnectionString = s?.ConnectionString ?? "";
            RedisConfig      = s?.Redis ?? "";
            MongoConfig      = s?.Mongo ?? "";
            return ConnectionString.Length > 0;
        }

        // Grab_Eat 데이터베이스 연결
        public static async Task<MySqlConnection> OpenGrabEatAsync()
        {
            var connectionSettings =
                new MySqlConnectionStringBuilder(ConnectionString);

            connectionSettings.Database = "grab_eat";

            var connection =
                new MySqlConnection(connectionSettings.ConnectionString);

            try
            {
                await connection.OpenAsync();
                return connection;
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }


        /// <summary>
        /// 서버 시작 때 DB 가 살아 있는지 확인
        ///
        /// 7주차 00_install_check.sql 의 첫 줄을 C# 으로 옮긴 것입니다.
        ///     SELECT VERSION();
        /// </summary>
        public static async Task<bool> CheckAsync()
        {
            if (!LoadSettings())
            {
                IsAvailable = false;
                return false;
            }

            try
            {
                await using MySqlConnection conn = await OpenGrabEatAsync();
                await using var cmd = new MySqlCommand("SELECT VERSION()", conn);
                object? version = await cmd.ExecuteScalarAsync();

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[DB] 연결 성공 — MySQL {version}");
                Console.ResetColor();

                IsAvailable = true;
            }
            catch (MySqlException ex)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"[DB] 연결 실패 ({ex.Number}) {ex.Message}");
                Console.WriteLine(ex.Number switch
                {
                    1045 => "     → 아이디나 비밀번호가 틀렸습니다. dbsettings.json 을 확인하세요.",
                    1049 => "     → DB 가 없습니다. Database/schema.sql 과 permissions.sql 을 확인하세요.",
                    1042 => "     → MySQL 서버가 꺼져 있습니다. 서비스(MySQL84)를 확인하세요.",
                    _    => "     → MySQL 오류 내용을 확인하세요.",
                });
                Console.WriteLine("     MySQL 연결이 필요합니다. 설정을 확인하세요.");
                Console.ResetColor();

                IsAvailable = false;
            }

            return IsAvailable;
        }
    }
}
