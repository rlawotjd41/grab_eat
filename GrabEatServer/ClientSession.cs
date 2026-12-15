using System;
using System.Net.Sockets;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace GrabEatServer
{
    public class ClientSession
    {
        public int    PlayerId { get; private set; }
        public string Nickname { get; private set; } = "Unknown";
        public int UserId { get; private set; }
        public bool IsLoggedIn { get; private set; }

        public int X { get; set; }
        public int Y { get; set; }

        
        public System.Net.EndPoint? UdpEndPoint { get; set; }

        
        public int LastSeq { get; set; }

        
        public int AckSeq { get; set; }

    
        public long NextStepTick { get; set; }

        public int Score { get; set; }

        
        public int DbPlayerId { get; set; }
        public int BestScore { get; set; }

        public int Coins { get; set; }
        public int Gems  { get; set; }

        public const int MAX_NICKNAME = 20;

        private readonly Socket _socket;
        private bool _isConnected = true;

        public ClientSession(Socket socket, int playerId)
        {
            _socket   = socket;
            PlayerId  = playerId;
        }

        // ═══════════════════════════════════════
        // 수신 루프 — 클라이언트가 보낸 패킷을 계속 받음
        // ═══════════════════════════════════════
        public async Task RunAsync()
        {
            Console.WriteLine($"[접속] ID:{PlayerId}  {_socket.RemoteEndPoint}");

            try
            {
                while (_isConnected)
                {
                    // 패킷 하나 받기
                    string? json = await PacketHelper.ReceiveAsync(_socket);

                    // null이면 연결이 끊긴 것
                    if (json == null) break;

                    Console.WriteLine($"[수신] ID:{PlayerId}");

                    // 패킷 처리
                    await HandlePacketAsync(json);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[에러] ID:{PlayerId}  {ex.Message}");
            }
            finally
            {
                Disconnect();
            }
        }

        // 게임 종료 시 MySQL에 경기 결과 저장
        private static async Task SaveFinishedGameAsync(
            GameResultPacket? gameResult)
        {
            if (gameResult == null)
            {
                return;
            }

            if (gameResult.IsRunning ||
                string.IsNullOrEmpty(gameResult.GameId) ||
                gameResult.WinnerUserId <= 0)
            {
                return;
            }

            try
            {
                await GameResultRepository.SaveAsync(gameResult);
            }
            catch (Exception exception)
            {
                Console.WriteLine(
                    $"[MySQL] 경기 결과 저장 실패: {exception.Message}");

                GrabEatMongo.LogError(
                    "GameResultRepository",
                    exception.GetType().Name);
            }
        }

        private async Task HandleGameAsync(string json, int type)
        {
            if (IsLoggedIn == false)
            {
                await SendAsync(new GameResultPacket
                {
                    Success = false,
                    Message = "로그인이 필요합니다."
                });

                return;
            }

            GameRequestPacket? request =
                JsonConvert.DeserializeObject<GameRequestPacket>(json);

            if (request == null)
            {
                return;
            }

            request.Type = type;

            GameResultPacket result =
                   RoomManager.HandleGame(UserId, request);

            if (result.Success && type == PacketType.GAME_ATTACK)
            {
                await SaveFinishedGameAsync(result);
            }

            await SendAsync(result);
        }


        private async Task HandleRoomAsync(string json, int type)
        {
            if (IsLoggedIn == false)
            {
                await SendAsync(new RoomResultPacket
                {
                    Success = false,
                    Message = "로그인이 필요합니다."
                });

                return;
            }

            RoomRequestPacket? request =
                JsonConvert.DeserializeObject<RoomRequestPacket>(json);

            if (request == null)
            {
                return;
            }

            RoomResultPacket result = RoomManager.Handle(
                type,
                UserId,
                Nickname, 
                request.RoomCode ?? "",
                out GameResultPacket? finishedGame);

            await SaveFinishedGameAsync(finishedGame);

            await SendAsync(result);
        }

        private async Task HandleRegisterAsync(string json)
        {
            RegisterPacket? register =
                JsonConvert.DeserializeObject<RegisterPacket>(json);

            if (register == null || IsLoggedIn)
            {
                return;
            }

            bool success = false;
            string message;

            try
            {
                success = await UserRepository.RegisterAsync(
                    register.LoginId,
                    register.Password,
                    register.Nickname);

                if (success)
                {
                    message = "회원가입에 성공했습니다.";
                    Console.WriteLine("[회원가입] 성공");
                }
                else
                {
                    message = "중복된 계정이거나 입력 정보가 올바르지 않습니다.";
                }
            }
            catch (Exception exception)
            {
                message = "회원가입 처리 중 오류가 발생했습니다.";
                Console.WriteLine($"[회원가입 오류] {exception.GetType().Name}");
            }

            await SendAsync(new RegisterResultPacket
            {
                Success = success,
                Message = message
            });
        }

        // ═══════════════════════════════════════
        // 패킷 처리
        // ═══════════════════════════════════════
        private async Task HandlePacketAsync(string json)
        {
            // JSON에서 Type만 먼저 꺼내기
            dynamic? packet = JsonConvert.DeserializeObject(json);
            if (packet == null) return;

            int type = (int)packet.Type;

            switch (type)
            {
                case PacketType.REGISTER:
                    await HandleRegisterAsync(json);
                    break;

                case PacketType.LOGIN:
                    await HandleLoginAsync(json);
                    break;

              
                case PacketType.CREATE_ROOM:
                case PacketType.JOIN_ROOM:
                case PacketType.LEAVE_ROOM:
                case PacketType.ROOM_INFO:
                    await HandleRoomAsync(json, type);
                    break;

                case PacketType.START_GAME:
                case PacketType.GAME_INFO:
                case PacketType.GAME_MOVE:
                case PacketType.GAME_ATTACK:
                case PacketType.END_TURN:
                    await HandleGameAsync(json, type);
                    break;

                default:
                    Console.WriteLine($"[경고] 모르는 패킷 타입: {type}");
                    break;

            }
        }

        /// <summary>
        /// 로그인 처리
        ///
        /// ── 8주차 : DB 에서 플레이어를 찾거나 만듭니다 ──
        ///
        ///   여기서는 await 로 DB 를 기다려도 됩니다.
        ///   이 함수는 "이 사람 전용" 수신 루프에서 돌기 때문에
        ///   기다리는 동안 멈추는 건 이 사람의 로그인뿐입니다.
        ///   게임 루프(GameLoop)는 계속 돕니다.
        /// </summary>

        private async Task HandleLoginAsync(string json)
        {
            LoginPacket? login =
                JsonConvert.DeserializeObject<LoginPacket>(json);

            if (login == null || IsLoggedIn)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(login.LoginId) ||
                string.IsNullOrWhiteSpace(login.Password) ||
                login.LoginId.Length > 50 ||
                login.Password.Length > 128)
            {
                await SendAsync(new LoginResultPacket
                {
                    Success = false,
                    Message = "로그인 정보를 확인해 주세요."
                });

                return;
            }

            UserRecord? user;

            try
            {
                user = await UserRepository.LoginAsync(
                    login.LoginId,
                    login.Password);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[로그인 오류] {exception.GetType().Name}");

                await SendAsync(new LoginResultPacket
                {
                    Success = false,
                    Message = "데이터베이스 연결 오류입니다."
                });

                return;
            }

            if (user == null)
            {
                await SendAsync(new LoginResultPacket
                {
                    Success = false,
                    Message = "아이디 또는 비밀번호가 올바르지 않습니다."
                });

                return;
            }

            if (GameServer.Instance.TryClaimAccount(
                user.UserId, PlayerId) == false)
            {
                await SendAsync(new LoginResultPacket
                {
                    Success = false,
                    Message = "이미 접속 중인 계정입니다."
                });

                return;
            }

            UserId = user.UserId;
            Nickname = user.Nickname;
            IsLoggedIn = true;

            // Redis 로그인 세션 저장
            GrabEatRedis.SaveSession(UserId, PlayerId);

            // MongoDB 로그인 기록
            GrabEatMongo.LogLogin("LOGIN", UserId, Nickname);

            Console.WriteLine(
                $"[로그인 성공] {Nickname} (UserId: {UserId})");

            await SendAsync(new LoginResultPacket
            {
                Success = true,
                PlayerId = PlayerId,
                UserId = UserId,
                Nickname = Nickname,
                Message = "로그인에 성공했습니다."
            });
        }

        // ═══════════════════════════════════════
        // 전송
        // ═══════════════════════════════════════
        /// <summary>
        /// [9주차] 인사말 뒤에 붙일 전체 순위 — " · 전체 2위"
        ///
        /// Redis 가 없거나, 랭킹에 없거나(판을 안 해 봄), 실패하면 빈 문자열.
        /// ★ 순위 하나 못 읽었다고 로그인이 실패하면 안 됩니다.
        /// </summary>
        private static async Task<string> RankTextAsync(string nickname)
        {
            if (!RedisCache.IsAvailable) return "";

            try
            {
                // ═══════════════════════════════════════
                // [9주차 TODO 7 · 완성] 로그인 인사에 전체 순위
                //
                //   int? rank = await RankingCache.RankOfAsync(nickname);
                //   rank 가 있으면 " · 전체 N위", 없으면 ""
                // ═══════════════════════════════════════
                int? rank = await RankingCache.RankOfAsync(nickname);
                return rank == null ? "" : $" · 전체 {rank}위";
            }
            catch (Exception)
            {
                return "";
            }
        }


        private static async Task<string> LastMatchTextAsync(string nickname)
        {
            if (!MongoStore.IsAvailable) return "";

            try
            {
                // ═══════════════════════════════════════
                // TODO 6 : 로그인 인사에 지난 판 기록
                //
                //   1. var recent = await MatchLogRepository.RecentByNicknameAsync(nickname, 1);   ← TODO 3
                //   2. 없으면 ""
                //   3. 있으면 그 판의 players 중 내 것을 찾아서
                //        LogPlayer me = recent[0].Players.Find(p => p.Nickname == nickname)!;
                //        return $" · 지난 판 {me.Ranking}위 ({me.Score}점 · 보석 {me.Gems}개)";
                // ═══════════════════════════════════════
                var recent = await MatchLogRepository.RecentByNicknameAsync(nickname, 1);
                if (recent.Count == 0) return "";

                LogPlayer? me = recent[0].Players.Find(p => p.Nickname == nickname);
                return me == null ? "" : $" · 지난 판 {me.Ranking}위 ({me.Score}점 · 보석 {me.Gems}개)";
            }
            catch (Exception)
            {
                return "";
            }
        }

        public async Task SendAsync(object packet)
        {
            if (!_isConnected) return;

            try
            {
                await PacketHelper.SendAsync(_socket, packet);
            }
            catch
            {
                Disconnect();
            }
        }

        // ═══════════════════════════════════════
        // 연결 종료
        // ═══════════════════════════════════════
        public void Disconnect()
        {
            if (!_isConnected) return;
            _isConnected = false;

            Console.WriteLine($"[퇴장] {Nickname} (ID:{PlayerId})");

            try
            {
                _socket.Shutdown(SocketShutdown.Both);
                _socket.Close();
            }
            catch { }

            // 서버에서 제거
            GameServer.Instance.RemoveSession(PlayerId);

            if (IsLoggedIn == true)
            {
                RoomManager.Handle(
                    PacketType.LEAVE_ROOM,
                    UserId,
                    Nickname,
                    "",
                    out GameResultPacket? finishedGame);

                _ = SaveFinishedGameAsync(finishedGame);

                // Redis 로그인 세션 삭제
                GrabEatRedis.DeleteSession(UserId);

                // MongoDB 로그아웃 기록
                GrabEatMongo.LogLogin("LOGOUT", UserId, Nickname);

                GameServer.Instance.ReleaseAccount(UserId, PlayerId);
                IsLoggedIn = false;
            }
        }
    }
}
