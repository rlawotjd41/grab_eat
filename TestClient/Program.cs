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
                        await LoginAsync(stream);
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
        private static async Task LoginAsync(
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
                Console.WriteLine("로그인 상태를 유지합니다.");
                Console.WriteLine("종료하려면 Enter를 누르세요.");

                Console.ReadLine();
                stream.Close();
                Environment.Exit(0);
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

                    return success;
                }
            }
        }
    }
}
