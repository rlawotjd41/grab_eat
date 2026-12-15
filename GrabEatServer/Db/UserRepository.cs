
using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using MySqlConnector;

namespace GrabEatServer
{
    public class UserRecord
    {
        public int UserId { get; set; }
        public string LoginId { get; set; } = "";
        public string Nickname { get; set; } = "";
    }

    public static class UserRepository
    {
        // 회원가입
        public static async Task<bool> RegisterAsync(
            string loginId, string password, string nickname)
        {
            if (string.IsNullOrWhiteSpace(loginId) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(nickname))
            {
                return false;
            }

            if (loginId.Length > 50 ||
                nickname.Length > 20 ||
                password.Length < 8 ||
                password.Length > 128)
            {
                return false;
            }

            string passwordHash = CreatePasswordHash(password);

            await using MySqlConnection connection = await Db.OpenGrabEatAsync();

            await using var command = new MySqlCommand(
                "INSERT INTO users (login_id, password_hash, nickname) " +
                "VALUES (@loginId, @passwordHash, @nickname)",
                connection);

            command.Parameters.AddWithValue("@loginId", loginId);
            command.Parameters.AddWithValue("@passwordHash", passwordHash);
            command.Parameters.AddWithValue("@nickname", nickname);

            try
            {
                await command.ExecuteNonQueryAsync();
                return true;
            }
            catch (MySqlException exception)
                when (exception.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
            {
                return false;
            }
        }

        // 로그인
        public static async Task<UserRecord?> LoginAsync(
            string loginId, string password)
        {
            await using MySqlConnection connection = await Db.OpenGrabEatAsync();

            await using var command = new MySqlCommand(
                "SELECT user_id, login_id, nickname, password_hash " +
                "FROM users WHERE login_id = @loginId",
                connection);

            command.Parameters.AddWithValue("@loginId", loginId);

            await using MySqlDataReader reader =
                await command.ExecuteReaderAsync();

            if (await reader.ReadAsync() == false)
            {
                return null;
            }

            string storedPasswordHash = reader.GetString(3);

            if (VerifyPassword(password, storedPasswordHash) == false)
            {
                return null;
            }

            return new UserRecord
            {
                UserId = reader.GetInt32(0),
                LoginId = reader.GetString(1),
                Nickname = reader.GetString(2)
            };
        }

        // 비밀번호 해시 생성
        private static string CreatePasswordHash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);

            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                600000,
                HashAlgorithmName.SHA256,
                32);

            return Convert.ToBase64String(salt) + ":" +
                   Convert.ToBase64String(hash);
        }

        // 비밀번호 확인
        private static bool VerifyPassword(
            string password, string storedPasswordHash)
        {
            string[] hashParts = storedPasswordHash.Split(':');

            if (hashParts.Length == 2)
            {
                byte[] salt = Convert.FromBase64String(hashParts[0]);
                byte[] storedHash = Convert.FromBase64String(hashParts[1]);

                byte[] inputHash = Rfc2898DeriveBytes.Pbkdf2(
                    password,
                    salt,
                    600000,
                    HashAlgorithmName.SHA256,
                    32);

                return CryptographicOperations.FixedTimeEquals(
                    inputHash, storedHash);
            }

            return false;
        }
    }
}
