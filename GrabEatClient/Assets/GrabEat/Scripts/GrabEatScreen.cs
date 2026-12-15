using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace GrabEatClient
{
    public sealed class GrabEatScreen : MonoBehaviour
    {
        private readonly GrabEatNetwork network = new GrabEatNetwork();
        private Font font;
        private RectTransform canvasRoot, loginPanel, lobbyPanel, gamePanel;
        private Text status, lobbyIdentity, roomDetails, gameHeading, playerDetails;
        private InputField loginId, password, nickname, roomCode;
        private Button createButton, joinButton, leaveButton, startButton, restartButton, turnButton;
        private readonly Button[] moveButtons = new Button[4];
        private readonly Button[] cells = new Button[25];
        private readonly Text[] cellLabels = new Text[25];
        private int userId;
        private string userNickname = "";
        private ResponsePacket room, game;
        private bool busy, closing, polling;
        private Action pendingAction;
        private float nextGamePoll, nextRoomPoll;
        private readonly Color background = new Color32(19, 27, 38, 255);
        private readonly Color panelColor = new Color32(31, 43, 58, 255);
        private readonly Color accent = new Color32(41, 121, 127, 255);
        private readonly Color muted = new Color32(166, 185, 199, 255);
        private readonly Color[] playerColors = { new Color32(53, 127, 201, 255), new Color32(179, 76, 88, 255), new Color32(104, 138, 71, 255), new Color32(135, 100, 184, 255) };

        // SampleScene에 컴포넌트를 수동으로 추가하지 않아도 실행됩니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<GrabEatScreen>() == null)
                new GameObject("GrabEat Client").AddComponent<GrabEatScreen>();
        }

        private void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
#if !UNITY_EDITOR
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
#endif
            font = Font.CreateDynamicFontFromOSFont(new string[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 20);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildScreen();
            ShowLogin("서버를 먼저 실행한 후 로그인하세요.");
        }

        private void BuildScreen()
        {
            GameObject canvasObject = new GameObject("GrabEat Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasRoot = canvasObject.GetComponent<RectTransform>();

            EventSystem existing = FindFirstObjectByType<EventSystem>();
            if (existing == null)
            {
                GameObject events = new GameObject("GrabEat EventSystem", typeof(EventSystem));
                events.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
                InputSystemUIInputModule inputModule = events.AddComponent<InputSystemUIInputModule>();
                if (inputModule.actionsAsset == null) inputModule.AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            RectTransform root = Panel(canvasRoot, "Background", 0, 0, 1280, 720, background);
            // 화면 크기가 달라도 배경은 전체를 덮습니다.
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            RectTransform layout = Rect(root, "Layout", 0, 0, 1280, 720);
            layout.anchorMin = new Vector2(0.5f, 0.5f);
            layout.anchorMax = layout.anchorMin;
            layout.pivot = new Vector2(0.5f, 0.5f);
            layout.anchoredPosition = Vector2.zero;
            Label(layout, "GRAB / EAT", 36, 15, 390, 60, 34, TextAnchor.MiddleLeft, Color.white);
            Label(layout, "TURN-BASED  /  2–4 PLAYERS", 700, 25, 540, 38, 18, TextAnchor.MiddleRight, muted);
            Panel(layout, "Divider", 36, 78, 1208, 2, accent);
            status = Label(layout, "", 36, 655, 1040, 50, 18, TextAnchor.MiddleLeft, Color.white);
            MakeButton(layout, "종료", 1100, 658, 144, 42, ExitGame);

            loginPanel = Panel(layout, "Login", 390, 110, 500, 505, panelColor);
            Label(loginPanel, "계정 접속", 30, 20, 440, 52, 30, TextAnchor.MiddleLeft, Color.white);
            Label(loginPanel, "아이디", 30, 89, 440, 26, 18, TextAnchor.MiddleLeft, muted);
            loginId = Field(loginPanel, "아이디 입력", 30, 119, 440, 48, false);
            Label(loginPanel, "비밀번호", 30, 181, 440, 26, 18, TextAnchor.MiddleLeft, muted);
            password = Field(loginPanel, "비밀번호 입력", 30, 211, 440, 48, true);
            Label(loginPanel, "닉네임 (회원가입 시)", 30, 273, 440, 26, 18, TextAnchor.MiddleLeft, muted);
            nickname = Field(loginPanel, "닉네임 입력", 30, 303, 440, 48, false);
            MakeButton(loginPanel, "로그인", 30, 375, 210, 58, () => Authenticate(false));
            MakeButton(loginPanel, "회원가입", 260, 375, 210, 58, () => Authenticate(true));
            Label(loginPanel, "LOCAL SERVER · 127.0.0.1:7777", 30, 450, 440, 30, 16, TextAnchor.MiddleCenter, muted);

            lobbyPanel = Panel(layout, "Lobby", 36, 102, 1208, 530, panelColor);
            lobbyIdentity = Label(lobbyPanel, "", 30, 15, 1148, 55, 28, TextAnchor.MiddleLeft, Color.white);
            Label(lobbyPanel, "방 생성 / 입장", 30, 90, 480, 40, 24, TextAnchor.MiddleLeft, Color.white);
            createButton = MakeButton(lobbyPanel, "새 방 생성", 30, 146, 470, 56, () => SendRoom(PacketType.CreateRoom));
            roomCode = Field(lobbyPanel, "방 코드 (8자리)", 30, 224, 470, 52, false);
            roomCode.characterLimit = 8;
            joinButton = MakeButton(lobbyPanel, "방 입장", 30, 290, 470, 56, () => SendRoom(PacketType.JoinRoom));
            MakeButton(lobbyPanel, "로그아웃", 30, 425, 470, 52, Logout);
            Panel(lobbyPanel, "Room card", 540, 90, 638, 387, background);
            roomDetails = Label(lobbyPanel, "아직 입장한 방이 없습니다.", 566, 112, 586, 216, 23, TextAnchor.UpperLeft, Color.white);
            startButton = MakeButton(lobbyPanel, "게임 시작", 566, 344, 282, 54, () => SendGame(PacketType.StartGame));
            leaveButton = MakeButton(lobbyPanel, "방 나가기", 870, 344, 282, 54, () => SendRoom(PacketType.LeaveRoom));
            MakeButton(lobbyPanel, "정보 새로고침", 566, 410, 586, 44, () => SendRoom(PacketType.RoomInfo));

            gamePanel = Panel(layout, "Game", 36, 98, 1208, 540, panelColor);
            gameHeading = Label(gamePanel, "", 24, 7, 1160, 55, 25, TextAnchor.MiddleLeft, Color.white);
            for (int y = 0; y < 5; y = y + 1)
            {
                for (int x = 0; x < 5; x = x + 1)
                {
                    int index = y * 5 + x;
                    int cellIndex = index;
                    cells[index] = MakeButton(gamePanel, "", 28 + x * 87, 66 + (4 - y) * 87, 80, 80, () => ClickCell(cellIndex));
                    cellLabels[index] = cells[index].GetComponentInChildren<Text>();
                    cellLabels[index].fontSize = 21;
                }
            }
            Label(gamePanel, "I : 아이템   /   P : 플레이어   /   상대 칸 클릭 : 공격", 28, 505, 450, 28, 15, TextAnchor.MiddleLeft, muted);
            Panel(gamePanel, "Players card", 490, 66, 690, 280, background);
            playerDetails = Label(gamePanel, "", 508, 78, 654, 256, 18, TextAnchor.UpperLeft, Color.white);
            Label(gamePanel, "이동 (WASD)", 490, 354, 265, 26, 17, TextAnchor.MiddleCenter, muted);
            moveButtons[0] = MakeButton(gamePanel, "W ↑", 581, 385, 84, 46, () => SendGame(PacketType.Move, "w"));
            moveButtons[1] = MakeButton(gamePanel, "A ←", 490, 438, 84, 46, () => SendGame(PacketType.Move, "a"));
            moveButtons[2] = MakeButton(gamePanel, "S ↓", 581, 438, 84, 46, () => SendGame(PacketType.Move, "s"));
            moveButtons[3] = MakeButton(gamePanel, "D →", 672, 438, 84, 46, () => SendGame(PacketType.Move, "d"));
            turnButton = MakeButton(gamePanel, "턴 넘기기", 782, 364, 190, 53, () => SendGame(PacketType.EndTurn));
            restartButton = MakeButton(gamePanel, "다시 시작", 990, 364, 190, 53, () => SendGame(PacketType.StartGame));
            MakeButton(gamePanel, "방 나가기", 782, 431, 398, 53, () => SendRoom(PacketType.LeaveRoom));
        }

        private void Update()
        {
            if (closing || busy) return;
            if (pendingAction != null)
            {
                Action action = pendingAction;
                pendingAction = null;
                action();
                return;
            }
            if (userId == 0 || room == null) return;
            if (CanAct() && Application.isFocused)
            {
                string direction = ReadDirection();
                if (direction.Length > 0)
                {
                    SendGame(PacketType.Move, direction);
                    return;
                }
            }
            if (Time.unscaledTime >= nextRoomPoll && (game == null || game.IsRunning == false))
            {
                nextRoomPoll = Time.unscaledTime + 2f;
                _ = PollRoomAsync();
                return;
            }
            if (Time.unscaledTime >= nextGamePoll)
            {
                nextGamePoll = Time.unscaledTime + 0.8f;
                _ = PollGameAsync();
            }
        }

        private string ReadDirection()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return "";
            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) return "w";
            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) return "a";
            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) return "s";
            if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) return "d";
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return "w";
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return "a";
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return "s";
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return "d";
#endif
            return "";
        }

        private async void Authenticate(bool register)
        {
            if (busy || closing) return;
            if (string.IsNullOrWhiteSpace(loginId.text) || password.text.Length == 0 || (register && string.IsNullOrWhiteSpace(nickname.text)))
            {
                status.text = "입력 정보를 확인하세요.";
                return;
            }
            busy = true;
            status.text = "서버 요청 중...";
            try
            {
                await network.ConnectAsync();
                int requestType = PacketType.Login;
                int expectedType = PacketType.LoginResult;
                if (register)
                {
                    requestType = PacketType.Register;
                    expectedType = PacketType.RegisterResult;
                }
                ResponsePacket response = await network.RequestAsync(new RequestPacket
                {
                    Type = requestType,
                    LoginId = loginId.text.Trim(), Password = password.text, Nickname = nickname.text.Trim()
                }, expectedType);
                if (closing) return;
                status.text = response.Message;
                password.text = "";
                if (response.Success && register == false)
                {
                    userId = response.UserId;
                    userNickname = response.Nickname;
                    ShowLobby();
                }
            }
            catch (Exception exception) { HandleFailure(exception); }
            finally { busy = false; }
        }

        private async void SendRoom(int type)
        {
            if (closing || userId == 0) return;
            if (busy)
            {
                if (polling && pendingAction == null) pendingAction = () => SendRoom(type);
                return;
            }
            if (type == PacketType.JoinRoom && string.IsNullOrWhiteSpace(roomCode.text))
            {
                status.text = "방 코드를 입력하세요.";
                return;
            }
            busy = true;
            try
            {
                ResponsePacket response = await network.RequestAsync(new RequestPacket { Type = type, RoomCode = roomCode.text.Trim() }, PacketType.RoomResult);
                if (closing) return;
                status.text = response.Message;
                if (response.Success)
                {
                    if (type == PacketType.LeaveRoom)
                    {
                        room = null;
                        game = null;
                    }
                    else
                    {
                        room = response;
                        if (type == PacketType.CreateRoom || type == PacketType.JoinRoom) game = null;
                        nextGamePoll = 0;
                    }
                    ShowLobby();
                }
            }
            catch (Exception exception) { HandleFailure(exception); }
            finally { busy = false; }
        }

        private async void SendGame(int type, string direction = "", int targetUserId = 0)
        {
            if (closing || room == null) return;
            if (busy)
            {
                if (polling && pendingAction == null) pendingAction = () => SendGame(type, direction, targetUserId);
                return;
            }
            busy = true;
            try
            {
                ResponsePacket response = await network.RequestAsync(new RequestPacket { Type = type, Direction = direction, TargetUserId = targetUserId }, PacketType.GameResult);
                if (closing) return;
                status.text = response.Message;
                if (string.IsNullOrEmpty(response.GameId) == false && response.Players != null)
                {
                    game = response;
                    ShowGame();
                }
                nextGamePoll = Time.unscaledTime + 0.8f;
            }
            catch (Exception exception) { HandleFailure(exception); }
            finally { busy = false; }
        }

        private async Task PollGameAsync()
        {
            busy = true;
            polling = true;
            try
            {
                ResponsePacket response = await network.RequestAsync(new RequestPacket { Type = PacketType.GameInfo }, PacketType.GameResult);
                if (closing) return;
                if (response.Success && string.IsNullOrEmpty(response.GameId) == false && response.Players != null)
                {
                    bool newGame = game == null || (game.GameId == response.GameId) == false;
                    bool ended = game != null && game.IsRunning && response.IsRunning == false;
                    // 방에 들어온 새 참가자가 과거 경기 결과를 보지 않도록 합니다.
                    if (newGame && response.IsRunning == false) return;
                    game = response;
                    if (newGame) status.text = "게임이 시작되었습니다.";
                    if (ended) status.text = "게임이 종료되었습니다.";
                    ShowGame();
                }
            }
            catch (Exception exception) { HandleFailure(exception); }
            finally { polling = false; busy = false; }
        }

        private async Task PollRoomAsync()
        {
            busy = true;
            polling = true;
            try
            {
                ResponsePacket response = await network.RequestAsync(new RequestPacket { Type = PacketType.RoomInfo }, PacketType.RoomResult);
                if (closing) return;
                if (response.Success)
                {
                    room = response;
                    if (game == null) ShowLobby();
                    else ShowGame();
                }
            }
            catch (Exception exception) { HandleFailure(exception); }
            finally { polling = false; busy = false; }
        }

        private bool CanAct()
        {
            return game != null && game.IsRunning && game.CurrentUserId == userId;
        }

        private GamePlayerState PlayerAt(int x, int y)
        {
            if (game == null || game.Players == null) return null;
            foreach (GamePlayerState player in game.Players)
                if (player.Health > 0 && player.X == x && player.Y == y) return player;
            return null;
        }

        private void ClickCell(int index)
        {
            if (CanAct() == false) return;
            GamePlayerState target = PlayerAt(index % 5, index / 5);
            if (target == null || target.UserId == userId) return;
            SendGame(PacketType.Attack, "", target.UserId);
        }

        private void ShowLogin(string message)
        {
            loginPanel.gameObject.SetActive(true);
            lobbyPanel.gameObject.SetActive(false);
            gamePanel.gameObject.SetActive(false);
            status.text = message;
        }

        private void ShowLobby()
        {
            loginPanel.gameObject.SetActive(false);
            lobbyPanel.gameObject.SetActive(true);
            gamePanel.gameObject.SetActive(false);
            lobbyIdentity.text = "대기실  /  " + userNickname + " (#" + userId + ")";
            bool inRoom = room != null;
            createButton.interactable = inRoom == false;
            joinButton.interactable = inRoom == false;
            roomCode.interactable = inRoom == false;
            leaveButton.interactable = inRoom;
            startButton.interactable = false;
            roomDetails.text = "아직 입장한 방이 없습니다.";
            if (inRoom)
            {
                RoomMember[] members = room.Members ?? Array.Empty<RoomMember>();
                roomDetails.text = "방 코드: " + room.RoomCode + "\n현재 인원: " + members.Length + "/4\n\n";
                foreach (RoomMember member in members)
                {
                    string host = "";
                    if (member.UserId == room.HostUserId) host = " (방장)";
                    roomDetails.text = roomDetails.text + member.Nickname + " (#" + member.UserId + ")" + host + "\n";
                }
                startButton.interactable = room.HostUserId == userId && members.Length >= 2;
            }
        }

        private void ShowGame()
        {
            loginPanel.gameObject.SetActive(false);
            lobbyPanel.gameObject.SetActive(false);
            gamePanel.gameObject.SetActive(true);
            GamePlayerState[] players = game.Players ?? Array.Empty<GamePlayerState>();
            GameItemState[] items = game.Items ?? Array.Empty<GameItemState>();
            string currentName = "#" + game.CurrentUserId;
            string winnerName = "#" + game.WinnerUserId;
            playerDetails.text = "";
            foreach (GamePlayerState player in players)
            {
                if (player.UserId == game.CurrentUserId) currentName = player.Nickname;
                if (player.UserId == game.WinnerUserId) winnerName = player.Nickname;
                string state = "생존";
                if (player.Health <= 0) state = "탈락";
                else if (player.UserId == game.CurrentUserId && game.IsRunning) state = "현재 턴";
                string self = "";
                if (player.UserId == userId) self = " (나)";
                playerDetails.text = playerDetails.text + player.Nickname + self + "  ·  P" + player.UserId + "  ·  " + state + "\nHP " + player.Health + "/3     아이템 " + player.ItemCount + "/3     점수 " + player.Score + "\n\n";
            }
            if (game.IsRunning)
            {
                gameHeading.text = "TURN " + game.TurnNumber + "  /  " + currentName + "의 턴";
                if (CanAct()) gameHeading.text = gameHeading.text + " (내 차례)";
            }
            else
            {
                gameHeading.text = "게임 종료";
                if (game.WinnerUserId > 0)
                {
                    gameHeading.text = gameHeading.text + "  /  " + winnerName + " 승리";
                    if (game.WinnerUserId == userId) gameHeading.text = gameHeading.text + " (승리!)";
                    else gameHeading.text = gameHeading.text + " (패배)";
                }
            }
            bool canAct = CanAct();
            int ownItems = 0;
            foreach (GamePlayerState player in players) if (player.UserId == userId) ownItems = player.ItemCount;
            for (int index = 0; index < cells.Length; index = index + 1)
            {
                int x = index % 5;
                int y = index / 5;
                Color color = new Color32(42, 56, 72, 255);
                if ((x + y) % 2 == 0) color = new Color32(50, 66, 81, 255);
                string label = "";
                foreach (GameItemState item in items)
                {
                    if (item.X == x && item.Y == y) { label = "I"; color = new Color32(160, 120, 43, 255); }
                }
                GamePlayerState occupant = PlayerAt(x, y);
                bool attackable = false;
                if (occupant != null)
                {
                    int playerIndex = Array.IndexOf(players, occupant);
                    color = playerColors[Math.Max(0, playerIndex) % playerColors.Length];
                    label = "P" + occupant.UserId + "\nHP " + occupant.Health;
                    if (occupant.UserId == userId) label = "나\n" + label;
                    attackable = canAct && ownItems > 0 && (occupant.UserId == userId) == false;
                }
                cells[index].image.color = color;
                ColorBlock colors = cells[index].colors;
                colors.disabledColor = Color.white;
                cells[index].colors = colors;
                cells[index].interactable = attackable;
                cellLabels[index].text = label;
            }
            foreach (Button button in moveButtons) button.interactable = canAct;
            turnButton.interactable = canAct;
            restartButton.interactable = game.IsRunning == false && room != null && room.HostUserId == userId && room.Members != null && room.Members.Length >= 2;
        }

        private void HandleFailure(Exception exception)
        {
            if (closing) return;
            network.Dispose();
            pendingAction = null;
            userId = 0;
            room = null;
            game = null;
            ShowLogin("연결 오류: " + exception.Message + " / 다시 로그인하세요.");
        }

        private void Logout()
        {
            if (busy) return;
            network.Dispose();
            pendingAction = null;
            userId = 0;
            room = null;
            game = null;
            password.text = "";
            ShowLogin("로그아웃했습니다.");
        }

        private void ExitGame()
        {
            closing = true;
            network.Dispose();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            closing = true;
            network.Dispose();
        }

        private RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = rect.anchorMin;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            RectTransform rect = Rect(parent, name, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private Text Label(Transform parent, string value, float x, float y, float width, float height, int size, TextAnchor alignment, Color color)
        {
            RectTransform rect = Rect(parent, "Text", x, y, width, height);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.text = value;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private Button MakeButton(Transform parent, string title, float x, float y, float width, float height, Action action)
        {
            RectTransform rect = Rect(parent, title, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = accent;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.85f, 0.95f, 1f);
            colors.pressedColor = new Color(0.65f, 0.8f, 0.85f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f);
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Label(rect, title, 3, 2, width - 6, height - 4, 20, TextAnchor.MiddleCenter, Color.white);
            button.onClick.AddListener(() => action());
            return button;
        }

        private InputField Field(Transform parent, string hint, float x, float y, float width, float height, bool secret)
        {
            RectTransform rect = Rect(parent, hint, x, y, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = background;
            InputField input = rect.gameObject.AddComponent<InputField>();
            Text value = Label(rect, "", 12, 4, width - 24, height - 8, 20, TextAnchor.MiddleLeft, Color.white);
            Text placeholder = Label(rect, hint, 12, 4, width - 24, height - 8, 20, TextAnchor.MiddleLeft, muted);
            input.targetGraphic = image;
            input.textComponent = value;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard;
            input.characterLimit = 32;
            if (secret)
            {
                input.contentType = InputField.ContentType.Password;
                input.characterLimit = 128;
            }
            return input;
        }
    }
}
