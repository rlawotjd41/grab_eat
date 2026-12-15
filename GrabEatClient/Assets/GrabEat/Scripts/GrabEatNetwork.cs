using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace GrabEatClient
{
    // 한 요청에 대한 응답을 받은 다음에만 다른 요청을 전송합니다.
    public sealed class GrabEatNetwork : IDisposable
    {
        private TcpClient client;
        private NetworkStream stream;
        public bool IsConnected { get { return stream != null; } }

        public async Task ConnectAsync()
        {
            if (IsConnected) return;
            client = new TcpClient();
            try
            {
                Task connection = client.ConnectAsync("127.0.0.1", 7777);
                await WithTimeout(connection);
                stream = client.GetStream();
                client.NoDelay = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public async Task<ResponsePacket> RequestAsync(RequestPacket request, int expectedType)
        {
            if (stream == null) throw new IOException("서버에 연결되어 있지 않습니다.");
            try
            {
                Task<ResponsePacket> exchange = ExchangeAsync(stream, request, expectedType);
                await WithTimeout(exchange);
                return await exchange;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static async Task<ResponsePacket> ExchangeAsync(NetworkStream connection, RequestPacket request, int expectedType)
        {
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
            byte[] header = BitConverter.GetBytes(body.Length);
            if (BitConverter.IsLittleEndian == false) Array.Reverse(header);
            await connection.WriteAsync(header, 0, header.Length);
            await connection.WriteAsync(body, 0, body.Length);

            header = await ReadExactlyAsync(connection, 4);
            if (BitConverter.IsLittleEndian == false) Array.Reverse(header);
            int length = BitConverter.ToInt32(header, 0);
            if (length <= 0 || length > 65535) throw new IOException("잘못된 패킷 길이입니다.");
            body = await ReadExactlyAsync(connection, length);
            ResponsePacket response = JsonUtility.FromJson<ResponsePacket>(Encoding.UTF8.GetString(body));
            if (response == null || (response.Type == expectedType) == false)
                throw new IOException("예상한 응답 패킷이 아닙니다.");
            return response;
        }

        private static async Task<byte[]> ReadExactlyAsync(NetworkStream connection, int length)
        {
            byte[] buffer = new byte[length];
            int received = 0;
            while (received < length)
            {
                int count = await connection.ReadAsync(buffer, received, length - received);
                if (count == 0) throw new IOException("서버와 연결이 종료되었습니다.");
                received = received + count;
            }
            return buffer;
        }

        private static async Task WithTimeout(Task operation)
        {
            Task finished = await Task.WhenAny(operation, Task.Delay(10000));
            if (finished == operation)
            {
                await operation;
                return;
            }
            // 연결을 닫은 후 발생하는 늦은 예외도 관찰합니다.
            _ = operation.ContinueWith(task => { var ignored = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            throw new TimeoutException("서버 응답 시간이 초과되었습니다.");
        }

        public void Dispose()
        {
            stream?.Dispose();
            client?.Close();
            stream = null;
            client = null;
        }
    }
}
