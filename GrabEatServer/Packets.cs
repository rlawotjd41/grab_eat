namespace GrabEatServer
{
    /// <summary>TCP 패킷 종류</summary>
    public static class PacketType
    {
        // 클라이언트 → 서버
        public const int LOGIN = 1;
        public const int REGISTER = 3;

        // 회원가입 및 로그인 결과
        public const int REGISTER_RESULT = 13;
        public const int LOGIN_RESULT = 14;

        // 방 관리
        public const int CREATE_ROOM = 50;
        public const int JOIN_ROOM = 51;
        public const int LEAVE_ROOM = 52;
        public const int ROOM_INFO = 53;
        public const int ROOM_RESULT = 60;

        // Grab_Eat 게임 진행
        public const int START_GAME = 70;
        public const int GAME_INFO = 71;
        public const int GAME_MOVE = 72;
        public const int GAME_ATTACK = 73;
        public const int END_TURN = 74;
        public const int GAME_RESULT = 80;


    }

    public class LoginPacket
    {
        public int Type { get; set; } = PacketType.LOGIN;
        public string LoginId { get; set; } = "";
        public string Password { get; set; } = "";
    }

    // 회원가입 요청
    public class RegisterPacket
    {
        public int Type { get; set; } = PacketType.REGISTER;
        public string LoginId { get; set; } = "";
        public string Password { get; set; } = "";
        public string Nickname { get; set; } = "";
    }

    // 회원가입 결과
    public class RegisterResultPacket
    {
        public int Type { get; set; } = PacketType.REGISTER_RESULT;
        public bool Success { get; set; }
        public string Message { get; set; } = "";
    }

    // 로그인 결과
    public class LoginResultPacket
    {
        public int Type { get; set; } = PacketType.LOGIN_RESULT;
        public bool Success { get; set; }
        public int PlayerId { get; set; }
        public int UserId { get; set; }
        public string Nickname { get; set; } = "";
        public string Message { get; set; } = "";
    }

    // 방 관리 요청
    public class RoomRequestPacket
    {
        public int Type { get; set; }
        public string RoomCode { get; set; } = "";
    }

    // 방 참여자 정보
    public class RoomMember
    {
        public int UserId { get; set; }
        public string Nickname { get; set; } = "";
    }

    // 방 관리 결과
    public class RoomResultPacket
    {
        public int Type { get; set; } = PacketType.ROOM_RESULT;
        public bool Success { get; set; }
        public string RoomCode { get; set; } = "";
        public string Message { get; set; } = "";
        public int HostUserId { get; set; }

        public RoomMember[] Members { get; set; }
            = System.Array.Empty<RoomMember>();
    }



    // 게임 진행 요청
    public class GameRequestPacket
    {
        public int Type { get; set; }
        public string Direction { get; set; } = "";
        public int TargetUserId { get; set; }
    }

    // 플레이어 게임 상태
    public class GamePlayerState
    {
        public int UserId { get; set; }
        public string Nickname { get; set; } = "";

        public int X { get; set; }
        public int Y { get; set; }

        public int Health { get; set; } = 3;
        public int ItemCount { get; set; }
        public int Score { get; set; }
    }

    // 맵에 생성된 아이템
    public class GameItemState
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    // 게임 진행 결과
    public class GameResultPacket
    {
        public int Type { get; set; } = PacketType.GAME_RESULT;
        public bool Success { get; set; }
        public string Message { get; set; } = "";

        public string GameId { get; set; } = "";
        public int TurnNumber { get; set; }
        public int CurrentUserId { get; set; }

        public bool IsRunning { get; set; }
        public int WinnerUserId { get; set; }

        public GamePlayerState[] Players { get; set; }
            = System.Array.Empty<GamePlayerState>();

        public GameItemState[] Items { get; set; }
            = System.Array.Empty<GameItemState>();
    }

}
