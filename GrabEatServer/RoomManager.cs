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

        private static readonly Dictionary<string, TurnGame>
            games = new Dictionary<string, TurnGame>();

        // 방 관리 요청 처리
        public static RoomResultPacket Handle(
            int packetType, int userId,
            string nickname, string roomCode,
            out GameResultPacket? finishedGame)
        {
            finishedGame = null;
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

                    // 게임 진행 중 입장 방지
                    if (games.TryGetValue(roomCode, out TurnGame? activeGame))
                    {
                        if (activeGame.IsRunning)
                        {
                            return Failure("이미 게임이 진행 중인 방입니다.");
                        }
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
                    if (games.TryGetValue(currentRoomCode, out TurnGame? leavingGame))
                    {
                        bool wasRunning = leavingGame.IsRunning;

                        leavingGame.RemovePlayer(userId);

                        if (wasRunning)
                        {
                            GameResultPacket gameState =
                                        leavingGame.GetResult(true, "플레이어 퇴장");

                            GrabEatRedis.SaveGame(gameState);

                            GrabEatMongo.LogGame(
                                PacketType.LEAVE_ROOM,
                                userId,
                                gameState);
                        }

                        if (wasRunning && leavingGame.IsRunning == false)
                        {
                            finishedGame = leavingGame.GetResult(
                                true, "상대방의 퇴장으로 게임이 종료되었습니다.");
                        }
                    }

                    rooms[currentRoomCode].RemoveAll(
                        member => member.UserId == userId);

                    Console.WriteLine(
                        $"[방 퇴장] {nickname} / {currentRoomCode}");

                    if (rooms[currentRoomCode].Count == 0)
                    {
                        rooms.Remove(currentRoomCode);
                        games.Remove(currentRoomCode);

                        GrabEatRedis.DeleteRoom(currentRoomCode);

                        Console.WriteLine(
                            $"[방 삭제] {currentRoomCode}");
                    }
                    else
                    {
                        GrabEatRedis.SaveRoom(
                            currentRoomCode,
                            rooms[currentRoomCode].ToArray());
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


        // 게임 진행 요청 처리
        public static GameResultPacket HandleGame(
            int userId, GameRequestPacket request)
        {
            lock (roomLock)
            {
                string roomCode = FindRoomCode(userId);

                if (roomCode.Length == 0)
                {
                    return new GameResultPacket
                    {
                        Success = false,
                        Message = "입장한 방이 없습니다."
                    };
                }

                List<RoomMember> members = rooms[roomCode];

                // 게임 시작 요청
                if (request.Type == PacketType.START_GAME)
                {
                    if (members[0].UserId == userId)
                    {
                        if (members.Count < 2)
                        {
                            return new GameResultPacket
                            {
                                Success = false,
                                Message = "최소 2명이 필요합니다."
                            };
                        }

                        if (games.TryGetValue(
                            roomCode, out TurnGame? existingGame))
                        {
                            if (existingGame.IsRunning)
                            {
                                return existingGame.GetResult(
                                    false, "이미 게임이 진행 중입니다.");
                            }
                        }

                        TurnGame newGame = new TurnGame(members);

                        games[roomCode] = newGame;

                        Console.WriteLine($"[게임 시작] {roomCode}");

                        GameResultPacket result = newGame.GetResult(
                            true, "Grab_Eat 게임이 시작되었습니다.");

                        GrabEatRedis.SaveGame(result);

                        // MongoDB 게임 시작 기록
                        GrabEatMongo.LogGame(
                            PacketType.START_GAME, userId, result);

                        return result;
                    }

                    return new GameResultPacket
                    {
                        Success = false,
                        Message = "방장만 게임을 시작할 수 있습니다."
                    };
                }

                if (games.TryGetValue(roomCode, out TurnGame? game))
                {
                    GameResultPacket result = game.Handle(userId, request);

                    if (result.Success &&
                        (request.Type == PacketType.GAME_INFO) == false)
                    {
                        GrabEatRedis.SaveGame(result);

                        // MongoDB 게임 진행 기록
                        GrabEatMongo.LogGame(
                            request.Type, userId, result);
                    }

                    return result;
                }

                return new GameResultPacket
                {
                    Success = false,
                    Message = "아직 게임이 시작되지 않았습니다."
                };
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

            // Redis 방 정보 저장
            GrabEatRedis.SaveRoom(roomCode, members.ToArray());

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
