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
                Console.WriteLine("===== Grab_Eat 대기실 =====");
                Console.WriteLine("1. 방 생성");
                Console.WriteLine("2. 방 입장");
                Console.WriteLine("3. 방 정보 확인");
                Console.WriteLine("4. 방 나가기");
                Console.WriteLine("0. 게임 종료");
                Console.Write("선택: ");

                string choice = Console.ReadLine() ?? "0";

                if (choice == "1")
                {
                    await SendPacketAsync(stream, new
                    {
                        Type = 50,
                        RoomCode = ""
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
                        Type = 53,
                        RoomCode = ""
                    });
                }
                else if (choice == "4")
                {
                    await SendPacketAsync(stream, new
                    {
                        Type = 52,
                        RoomCode = ""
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

                await ReceiveResultAsync(stream, 60);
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

                    return success;
                }
            }
        }
    }
}
