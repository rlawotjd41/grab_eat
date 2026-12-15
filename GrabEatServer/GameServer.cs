using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace GrabEatServer
{
    public class GameServer
    {
        public static GameServer Instance { get; private set; } = null!;

        private const int PORT = 7777;
        private int nextPlayerId = 0;
        private readonly ConcurrentDictionary<int, ClientSession> sessions = new();
        private readonly ConcurrentDictionary<int, int> accounts = new();

        public GameServer()
        {
            Instance = this;
        }

        public async Task StartAsync()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("===== Grab_Eat 게임 서버 =====");
            Console.WriteLine("TCP 7777 | 2~4인 턴제 게임");

            // MySQL 계정 인증에 필요한 DB를 먼저 확인합니다.
            if (await Db.CheckAsync() == false)
            {
                Console.WriteLine("[서버] MySQL 설정을 확인한 뒤 다시 실행하세요.");
                return;
            }

            // Redis는 임시 상태, MongoDB는 상세 기록을 관리합니다.
            await RedisCache.ConnectAsync();
            await MongoStore.ConnectAsync();

            using Socket listenSocket = new Socket(
                AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

            // 과제 로컬 테스트용: 외부 네트워크에는 노출하지 않습니다.
            listenSocket.Bind(new IPEndPoint(IPAddress.Loopback, PORT));
            listenSocket.Listen(100);

            Console.WriteLine($"[TCP] 127.0.0.1:{PORT}에서 접속을 기다립니다...");

            while (true)
            {
                Socket clientSocket = await listenSocket.AcceptAsync();
                int playerId = Interlocked.Increment(ref nextPlayerId);
                ClientSession session = new ClientSession(clientSocket, playerId);
                sessions.TryAdd(playerId, session);

                Console.WriteLine($"[현재 접속자] {sessions.Count}명");
                _ = session.RunAsync();
            }
        }

        public void RemoveSession(int playerId)
        {
            sessions.TryRemove(playerId, out _);
            Console.WriteLine($"[현재 접속자] {sessions.Count}명");
        }

        // 한 계정에 하나의 접속만 허용합니다.
        public bool TryClaimAccount(int userId, int playerId)
        {
            return accounts.TryAdd(userId, playerId);
        }

        public void ReleaseAccount(int userId, int playerId)
        {
            accounts.TryRemove(new KeyValuePair<int, int>(userId, playerId));
        }

        public static async Task Main()
        {
            GameServer server = new GameServer();
            try
            {
                await server.StartAsync();
            }
            catch (Exception exception)
            {
                Console.WriteLine($"[서버 오류] {exception.GetType().Name}: {exception.Message}");
            }
        }
    }
}
