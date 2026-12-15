using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TestClient
{
    public static class Program
    {
        public static async Task Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "Grab_Eat 테스트 클라이언트";

            using TcpClient client = new TcpClient();

            try
            {
                await client.ConnectAsync("127.0.0.1", 7777);

                using NetworkStream stream = client.GetStream();

                Console.WriteLine("Grab_Eat 서버 연결 성공");

                while (true)
                {
                    Console.WriteLine();
                    Console.WriteLine("===== Grab_Eat =====");
                    Console.WriteLine("1. 회원가입");
                    Console.WriteLine("2. 로그인");
                    Console.WriteLine("0. 종료");
                    Console.Write("선택: ");

                    string choice = Console.ReadLine() ?? "";

                    if (choice == "1")
                    {
                        await RegisterAsync(stream);
                    }
                    else if (choice == "2")
                    {
                        if (await LoginAsync(stream))
                        {
                            break;
                        }
                    }
                    else if (choice == "0")
                    {
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine(
                    $"[오류] {exception.Message}");
            }
        }

        // 회원가입 요청
        private static async Task RegisterAsync(
            NetworkStream stream)
        {
            Console.Write("아이디: ");
            string loginId = Console.ReadLine() ?? "";

            Console.Write("비밀번호: ");
            string password = Console.ReadLine() ?? "";

            Console.Write("닉네임: ");
            string nickname = Console.ReadLine() ?? "";

            await SendPacketAsync(stream, new
            {
                Type = 3,
                LoginId = loginId,
                Password = password,
                Nickname = nickname
            });

            await ReceiveResultAsync(stream, 13);
        }

        // 로그인 요청
        private static async Task<bool> LoginAsync(
     NetworkStream stream)
        {
            Console.Write("아이디: ");
            string loginId = Console.ReadLine() ?? "";

            Console.Write("비밀번호: ");
            string password = Console.ReadLine() ?? "";

            await SendPacketAsync(stream, new
            {
                Type = 1,
                LoginId = loginId,
                Password = password
            });

            bool success = await ReceiveResultAsync(stream, 14);

            if (success)
            {
                await RoomMenuAsync(stream);
            }

            return success;
        }



        private static async Task RoomMenuAsync(
            NetworkStream stream)
        {
            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("===== Grab_Eat =====");
                Console.WriteLine("1. 방 생성");
                Console.WriteLine("2. 방 입장");
                Console.WriteLine("3. 방 정보 확인");
                Console.WriteLine("4. 방 나가기");
                Console.WriteLine("5. 게임 시작");
                Console.WriteLine("6. 게임 상태 확인");
                Console.WriteLine("7. 이동");
                Console.WriteLine("8. 아이템 사용 및 공격");
                Console.WriteLine("9. 턴 넘기기");
                Console.WriteLine("0. 게임 종료");
                Console.Write("선택: ");

                string choice = Console.ReadLine() ?? "0";

                int expectedType = 60;

                if (choice == "1")
                {
                    await SendPacketAsync(stream, new
                    {
                        Type = 50
                    });
                }
                else if (choice == "2")
                {
                    Console.Write("방 코드: ");
                    string roomCode = Console.ReadLine() ?? "";

                    await SendPacketAsync(stream, new
                    {
                        Type = 51,
                        RoomCode = roomCode
                    });
                }
                else if (choice == "3")
                {
                    await SendPacketAsync(stream, new
                    {
                        Type = 53
                    });
                }
                else if (choice == "4")
                {
                    await SendPacketAsync(stream, new
                    {
                        Type = 52
                    });
                }
                else if (choice == "5")
                {
                    expectedType = 80;

                    await SendPacketAsync(stream, new
                    {
                        Type = 70
                    });
                }
                else if (choice == "6")
                {
                    expectedType = 80;

                    await SendPacketAsync(stream, new
                    {
                        Type = 71
                    });
                }
                else if (choice == "7")
                {
                    Console.Write("이동 방향 (W/A/S/D): ");
                    string direction = Console.ReadLine() ?? "";

                    expectedType = 80;

                    await SendPacketAsync(stream, new
                    {
                        Type = 72,
                        Direction = direction
                    });
                }
                else if (choice == "8")
                {
                    Console.Write("공격할 유저 ID: ");

                    if (int.TryParse(
                        Console.ReadLine(), out int targetUserId) == false)
                    {
                        Console.WriteLine("잘못된 유저 ID입니다.");
                        continue;
                    }

                    expectedType = 80;

                    await SendPacketAsync(stream, new
                    {
                        Type = 73,
                        TargetUserId = targetUserId
                    });
                }
                else if (choice == "9")
                {
                    expectedType = 80;

                    await SendPacketAsync(stream, new
                    {
                        Type = 74
                    });
                }
                else if (choice == "0")
                {
                    return;
                }
                else
                {
                    Console.WriteLine("잘못된 입력입니다.");
                    continue;
                }

                await ReceiveResultAsync(stream, expectedType);
            }
        }




        // 패킷 전송
        private static async Task SendPacketAsync(
            NetworkStream stream, object packet)
        {
            string json = JsonConvert.SerializeObject(packet);

            byte[] body = Encoding.UTF8.GetBytes(json);
            byte[] header = BitConverter.GetBytes(body.Length);

            await stream.WriteAsync(header);
            await stream.WriteAsync(body);
        }

        // 회원가입 또는 로그인 결과 수신
        private static async Task<bool> ReceiveResultAsync(
            NetworkStream stream, int expectedType)
        {
            using CancellationTokenSource timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

            while (true)
            {
                byte[] header = new byte[4];

                await stream.ReadExactlyAsync(
                    header, timeout.Token);

                int bodyLength = BitConverter.ToInt32(header, 0);

                if (bodyLength <= 0 || bodyLength > 65535)
                {
                    throw new Exception("잘못된 패킷 길이");
                }

                byte[] body = new byte[bodyLength];

                await stream.ReadExactlyAsync(
                    body, timeout.Token);

                string json = Encoding.UTF8.GetString(body);

                JObject packet = JObject.Parse(json);

                int packetType = packet.Value<int>("Type");

                if (packetType == expectedType)
                {
                    bool success = packet.Value<bool>("Success");

                    Console.WriteLine(packet.Value<string>("Message"));

                    if (success && expectedType == 14)
                    {
                        Console.WriteLine(
                            $"유저 ID: {packet.Value<int>("UserId")}");

                        Console.WriteLine(
                            $"닉네임: {packet.Value<string>("Nickname")}");
                    }

                    if (success && expectedType == 60)
                    {
                        string roomCode =
                            packet.Value<string>("RoomCode") ?? "";

                        if (string.IsNullOrEmpty(roomCode) == false)
                        {
                            Console.WriteLine($"방 코드: {roomCode}");

                            int hostUserId = packet.Value<int>("HostUserId");

                            if (packet["Members"] is JArray members)
                            {
                                Console.WriteLine($"현재 인원: {members.Count}/4");
                                Console.WriteLine("===== 참여자 목록 =====");

                                foreach (JToken member in members)
                                {
                                    int userId = member.Value<int>("UserId");

                                    string nickname =
                                        member.Value<string>("Nickname") ?? "";

                                    if (userId == hostUserId)
                                    {
                                        Console.WriteLine($"{nickname} (방장)");
                                    }
                                    else
                                    {
                                        Console.WriteLine(nickname);
                                    }
                                }
                            }
                        }
                    }

                    if (expectedType == 80)
                    {
                        PrintGameState(packet);
                    }

                    return success;
                }
            }
        }

        private static void PrintGameState(JObject packet)
        {
            string gameId =
                packet.Value<string>("GameId") ?? "";

            if (string.IsNullOrEmpty(gameId))
            {
                return;
            }

            bool isRunning = packet.Value<bool>("IsRunning");

            int turnNumber = packet.Value<int>("TurnNumber");
            int currentUserId = packet.Value<int>("CurrentUserId");
            int winnerUserId = packet.Value<int>("WinnerUserId");

            JArray players =
                packet["Players"] as JArray ?? new JArray();

            JArray items =
                packet["Items"] as JArray ?? new JArray();

            string[,] map = new string[5, 5];

            // 맵 초기화
            for (int y = 0; y < 5; y = y + 1)
            {
                for (int x = 0; x < 5; x = x + 1)
                {
                    map[x, y] = ".";
                }
            }

            // 아이템 위치 표시
            foreach (JToken item in items)
            {
                int x = item.Value<int>("X");
                int y = item.Value<int>("Y");

                map[x, y] = "I";
            }

            // 플레이어 위치 표시
            foreach (JToken player in players)
            {
                int health = player.Value<int>("Health");

                if (health > 0)
                {
                    int x = player.Value<int>("X");
                    int y = player.Value<int>("Y");
                    int userId = player.Value<int>("UserId");

                    map[x, y] = "P" + userId;
                }
            }

            Console.WriteLine();
            Console.WriteLine("===== 게임 상태 =====");
            Console.WriteLine($"현재 턴: {turnNumber}");

            if (isRunning)
            {
                Console.WriteLine($"행동 가능 유저 ID: {currentUserId}");
            }

            // 맵 출력
            Console.WriteLine();
            Console.WriteLine("===== 게임 맵 =====");

            for (int y = 4; y >= 0; y = y - 1)
            {
                for (int x = 0; x < 5; x = x + 1)
                {
                    Console.Write($"[{map[x, y],3}]");
                }

                Console.WriteLine();
            }

            Console.WriteLine();
            Console.WriteLine("P: 플레이어 / I: 아이템");

            // 플레이어 정보 출력
            Console.WriteLine();
            Console.WriteLine("===== 플레이어 정보 =====");

            foreach (JToken player in players)
            {
                int userId = player.Value<int>("UserId");

                string nickname =
                    player.Value<string>("Nickname") ?? "";

                int health = player.Value<int>("Health");
                int itemCount = player.Value<int>("ItemCount");
                int score = player.Value<int>("Score");

                Console.WriteLine($"유저 ID: {userId}");
                Console.WriteLine($"닉네임: {nickname}");
                Console.WriteLine($"체력: {health}/3");
                Console.WriteLine($"아이템: {itemCount}/3");
                Console.WriteLine($"점수: {score}");

                if (health <= 0)
                {
                    Console.WriteLine("상태: 탈락");
                }
                else if (isRunning && userId == currentUserId)
                {
                    Console.WriteLine("상태: 현재 턴");
                }
                else
                {
                    Console.WriteLine("상태: 생존");
                }

                Console.WriteLine();
            }

            // 게임 종료 및 승리 표시
            if (isRunning == false)
            {
                Console.WriteLine("===== 게임 종료 =====");
                Console.WriteLine($"승리한 유저 ID: {winnerUserId}");
            }
        }

    }
}
