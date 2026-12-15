using System;
using System.Threading.Tasks;
using MySqlConnector;

namespace GrabEatServer
{
    public static class GameResultRepository
    {
        // 경기 결과 저장
        public static async Task SaveAsync(GameResultPacket gameResult)
        {
            // 진행 중인 게임은 저장하지 않음
            if (gameResult.IsRunning ||
                string.IsNullOrEmpty(gameResult.GameId) ||
                gameResult.WinnerUserId <= 0)
            {
                return;
            }

            await using MySqlConnection connection =
                await Db.OpenGrabEatAsync();

            await using MySqlTransaction transaction =
                await connection.BeginTransactionAsync();

            try
            {
                foreach (GamePlayerState player in gameResult.Players)
                {
                    string result = "LOSE";

                    if (player.UserId == gameResult.WinnerUserId)
                    {
                        result = "WIN";
                    }

                    await using var command = new MySqlCommand(
                        "INSERT INTO game_results " +
                        "(game_id, user_id, final_score, result) " +
                        "VALUES " +
                        "(@gameId, @userId, @finalScore, @result) " +
                        "ON DUPLICATE KEY UPDATE " +
                        "final_score = @finalScore, result = @result",
                        connection, transaction);

                    command.Parameters.AddWithValue(
                        "@gameId", gameResult.GameId);

                    command.Parameters.AddWithValue(
                        "@userId", player.UserId);

                    command.Parameters.AddWithValue(
                        "@finalScore", player.Score);

                    command.Parameters.AddWithValue(
                        "@result", result);

                    await command.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                Console.WriteLine(
                    $"[MySQL] 경기 결과 저장 완료: {gameResult.GameId}");
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }
}
