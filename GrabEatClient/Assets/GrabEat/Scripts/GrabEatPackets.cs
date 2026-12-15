using System;

namespace GrabEatClient
{
    public static class PacketType
    {
        public const int Login = 1, Register = 3, RegisterResult = 13, LoginResult = 14;
        public const int CreateRoom = 50, JoinRoom = 51, LeaveRoom = 52, RoomInfo = 53, RoomResult = 60;
        public const int StartGame = 70, GameInfo = 71, Move = 72, Attack = 73, EndTurn = 74, GameResult = 80;
    }

    [Serializable]
    public class RequestPacket
    {
        public int Type;
        public string LoginId = "";
        public string Password = "";
        public string Nickname = "";
        public string RoomCode = "";
        public string Direction = "";
        public int TargetUserId;
    }

    [Serializable]
    public class RoomMember
    {
        public int UserId;
        public string Nickname;
    }

    [Serializable]
    public class GamePlayerState
    {
        public int UserId;
        public string Nickname;
        public int X, Y, Health, ItemCount, Score;
    }

    [Serializable]
    public class GameItemState
    {
        public int X, Y;
    }

    // JsonUtility는 프로퍼티가 아닌 필드를 직렬화합니다.
    [Serializable]
    public class ResponsePacket
    {
        public int Type;
        public bool Success;
        public string Message;
        public int PlayerId, UserId;
        public string Nickname, RoomCode;
        public int HostUserId;
        public RoomMember[] Members;
        public string GameId;
        public int TurnNumber, CurrentUserId, WinnerUserId;
        public bool IsRunning;
        public GamePlayerState[] Players;
        public GameItemState[] Items;
    }
}
