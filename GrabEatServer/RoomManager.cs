using System;
using System.Collections.Generic;

namespace GrabEatServer
{
    public static class RoomManager
    {
        private const int MaxPlayers = 4;

        private static readonly object roomLock = new object();

        private static readonly Dictionary<string, List<RoomMember>>
            rooms = new Dictionary<string, List<RoomMember>>();

        // 방 관리 요청 처리
        public static RoomResultPacket Handle(
            int packetType, int userId,
            string nickname, string roomCode)
        {
            lock (roomLock)
            {
                string currentRoomCode = FindRoomCode(userId);

                // 방 생성
                if (packetType == PacketType.CREATE_ROOM)
                {
                    if (currentRoomCode.Length > 0)
                    {
                        return Failure("이미 방에 입장한 상태입니다.");
                    }

                    string newRoomCode =
                        Guid.NewGuid().ToString("N")
                        .Substring(0, 8).ToUpperInvariant();

                    while (rooms.ContainsKey(newRoomCode))
                    {
                        newRoomCode =
                            Guid.NewGuid().ToString("N")
                            .Substring(0, 8).ToUpperInvariant();
                    }

                    rooms.Add(newRoomCode, new List<RoomMember>());

                    rooms[newRoomCode].Add(new RoomMember
                    {
                        UserId = userId,
                        Nickname = nickname
                    });

                    Console.WriteLine($"[방 생성] {newRoomCode}");

                    return GetRoomResult(
                        newRoomCode, "방을 생성했습니다.");
                }

                // 방 입장
                if (packetType == PacketType.JOIN_ROOM)
                {
                    if (currentRoomCode.Length > 0)
                    {
                        return Failure("이미 방에 입장한 상태입니다.");
                    }

                    roomCode = roomCode.Trim().ToUpperInvariant();

                    if (rooms.ContainsKey(roomCode) == false)
                    {
                        return Failure("존재하지 않는 방입니다.");
                    }

                    if (rooms[roomCode].Count >= MaxPlayers)
                    {
                        return Failure("방의 인원이 가득 찼습니다.");
                    }

                    rooms[roomCode].Add(new RoomMember
                    {
                        UserId = userId,
                        Nickname = nickname
                    });

                    Console.WriteLine(
                        $"[방 입장] {nickname} / {roomCode}");

                    return GetRoomResult(
                        roomCode, "방에 입장했습니다.");
                }

                if (currentRoomCode.Length == 0)
                {
                    return Failure("입장한 방이 없습니다.");
                }

                // 방 정보 확인
                if (packetType == PacketType.ROOM_INFO)
                {
                    return GetRoomResult(
                        currentRoomCode, "현재 방 정보입니다.");
                }

                // 방 나가기
                if (packetType == PacketType.LEAVE_ROOM)
                {
                    rooms[currentRoomCode].RemoveAll(
                        member => member.UserId == userId);

                    Console.WriteLine(
                        $"[방 퇴장] {nickname} / {currentRoomCode}");

                    if (rooms[currentRoomCode].Count == 0)
                    {
                        rooms.Remove(currentRoomCode);

                        Console.WriteLine(
                            $"[방 삭제] {currentRoomCode}");
                    }

                    return new RoomResultPacket
                    {
                        Success = true,
                        Message = "방에서 나갔습니다."
                    };
                }

                return Failure("잘못된 방 관리 요청입니다.");
            }
        }

        // 유저가 입장한 방 찾기
        private static string FindRoomCode(int userId)
        {
            foreach (var room in rooms)
            {
                foreach (RoomMember member in room.Value)
                {
                    if (member.UserId == userId)
                    {
                        return room.Key;
                    }
                }
            }

            return "";
        }

        // 방 정보 반환
        private static RoomResultPacket GetRoomResult(
            string roomCode, string message)
        {
            List<RoomMember> members = rooms[roomCode];

            return new RoomResultPacket
            {
                Success = true,
                RoomCode = roomCode,
                Message = message,
                HostUserId = members[0].UserId,
                Members = members.ToArray()
            };
        }

        // 요청 실패 결과
        private static RoomResultPacket Failure(string message)
        {
            return new RoomResultPacket
            {
                Success = false,
                Message = message
            };
        }
    }
}
