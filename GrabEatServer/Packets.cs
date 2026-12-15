namespace GrabEatServer
{
    /// <summary>TCP 패킷 종류</summary>
    public static class PacketType
    {
        // 클라이언트 → 서버
        public const int LOGIN = 1;
        public const int CHAT = 2;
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

        // 서버 → 클라이언트
        public const int WELCOME    = 11;
        public const int CHAT_ECHO  = 12;
        public const int PLAYER_IN  = 20;
        public const int PLAYER_OUT = 21;

        // ── 6주차 추가 ──
        //   놓치면 점수가 틀어지는 것들이라 TCP로 보냅니다
        public const int TAKEN = 30;   // 누가 어떤 아이템을 먹었다
        public const int SCORE = 31;   // 전체 점수판

        // ── 8주차 추가 ──
        //   판(라운드)은 서버가 시작하고 서버가 끝냅니다.
        //   클라이언트는 신호를 받아서 화면만 바꿉니다.
        public const int ROUND_START = 40;   // 판 시작 — 남은 시간
        public const int ROUND_END   = 41;   // 판 끝   — 최종 순위

        // Grab_Eat 게임 진행
        public const int START_GAME = 70;
        public const int GAME_INFO = 71;
        public const int GAME_MOVE = 72;
        public const int GAME_ATTACK = 73;
        public const int END_TURN = 74;
        public const int GAME_RESULT = 80;


    }

    public static class UdpPacket
    {
        public const string MOVE  = "MOVE";
        public const string STATE = "STATE";
        public const string ITEMS = "ITEMS";
    }

    public class LoginPacket
    {
        public int Type { get; set; } = PacketType.LOGIN;
        public string LoginId { get; set; } = "";
        public string Password { get; set; } = "";
        public string Nickname { get; set; } = "";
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

    public class ChatPacket
    {
        public int    Type    { get; set; } = PacketType.CHAT;
        public string Message { get; set; } = "";
    }

    public class WelcomePacket
    {
        public int    Type     { get; set; } = PacketType.WELCOME;
        public int    PlayerId { get; set; }
        public string Message  { get; set; } = "";

        // ── 8주차 추가 ──
        /// <summary>서버가 확정한 닉네임 (DB 에 있는 이름)</summary>
        public string Nickname  { get; set; } = "";
        /// <summary>DB 에 저장된 최고 점수 (DB 가 없으면 0)</summary>
        public int    BestScore { get; set; }
    }

    public class ChatEchoPacket
    {
        public int    Type     { get; set; } = PacketType.CHAT_ECHO;
        public string Nickname { get; set; } = "";
        public string Message  { get; set; } = "";
    }

    public class NoticePacket
    {
        public int    Type    { get; set; }
        public string Message { get; set; } = "";
    }

    // ═══════════════════════════════════════
    // 6주차 추가
    // ═══════════════════════════════════════

    /// <summary>아이템 획득 알림</summary>
    public class TakenPacket
    {
        public int    Type     { get; set; } = PacketType.TAKEN;
        public int    ItemId   { get; set; }
        public int    PlayerId { get; set; }
        public string Nickname { get; set; } = "";

        // ── 8주차 추가 ──
        public int    ItemType { get; set; }   // 0 코인, 1 보석
        public int    Points   { get; set; }   // 1 또는 5
    }

    /// <summary>
    /// 점수판
    ///
    /// Board 형식 : "1,홍길동,5|3,철수,2"
    /// </summary>
    public class ScorePacket
    {
        public int    Type  { get; set; } = PacketType.SCORE;
        public string Board { get; set; } = "";
    }

    // ═══════════════════════════════════════
    // 8주차 추가 — 판 진행
    // ═══════════════════════════════════════

    /// <summary>판 시작 (중간에 들어온 사람에게는 남은 시간으로 보냅니다)</summary>
    public class RoundStartPacket
    {
        public int Type    { get; set; } = PacketType.ROUND_START;
        public int RoundNo { get; set; }
        public int Seconds { get; set; }
    }

    /// <summary>
    /// 판 끝
    ///
    /// Board 형식 : "순위,닉네임,점수|순위,닉네임,점수"
    ///             예) "1,홍길동,23|2,철수,12"
    /// </summary>
    public class RoundEndPacket
    {
        public int    Type      { get; set; } = PacketType.ROUND_END;
        public int    RoundNo   { get; set; }
        public string Board     { get; set; } = "";
        public int    NextInSec { get; set; }
    }
}
