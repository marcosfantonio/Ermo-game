using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Minimal LAN transport for two players. It uses a plain TCP socket on port
    // 7777 and newline-delimited JSON so the project does not need any extra
    // package. Socket threads only move strings to a main-thread queue; every
    // Unity object and scene change happens in MultiplayerSync.Update().
    public static class MultiplayerSession
    {
        public const int Port = 7777;
        public const string DefaultIp = "127.0.0.1";

        [Serializable]
        private class NetMessage
        {
            public string type;
            public string name;
            public string seed;
            public string scene;
            public string key;
            public string value;
            public string action;
            public string payload;
            public int space;
            public bool useSceneSpawn;
            public Vector3 spawnPosition;
            public float spawnYaw;
            public int seq;
            public int stage;
            public float stageTime;
            public float time;
            public Vector3 pos;
            public float yaw;
            public float pitch;
            public float roll;
            public float headPitch;
            public float headYaw;
            public float headRoll;
            public bool crouch;
            public bool seated;
            public bool driving;
            public bool passenger;
            public bool traversal;
            public bool moving;
            public bool running;
            public bool waking;
            public bool noclip;
            public bool bikeActive;
            public float bikeLean;
            public bool arrivingFromPrologue;
            public bool schoolLying;
            public bool freezerArrival;
        }

        public enum NetworkSpace { Normal = 0, Water = 1, Atacarejo = 2, School = 3 }

        public struct PlayerSnapshot
        {
            public string scene;
            public int space;
            public Vector3 pos;
            public float yaw, pitch, roll;
            public float headPitch, headYaw, headRoll;
            public bool crouch, seated, driving, passenger, traversal, moving, running, waking, noclip;
            public float receivedAt;
            public bool valid;
        }

        public struct BikeSnapshot
        {
            public bool active;
            public string scene;
            public int space;
            public Vector3 pos;
            public float yaw;
            public float lean;
            public bool riding;
            public float receivedAt;
        }

        private enum Role { None, Host, Client }

        private static Role role = Role.None;
        private static bool connected;
        private static bool inGame;
        private static int generation;
        private static int localReadyGen = -1;
        private static int remoteReadyGen = -1;
        private static int cutsceneSkipPending;
        private static int startRequested;
        private static string startScene;
        private static int prologueStage = -1;
        private static float prologueStageTime;
        private static float prologueReceivedAt = -10f;
        private static PlayerSnapshot remoteSnapshot;
        private static BikeSnapshot remoteBike;
        private static string peerName = "";

        private static readonly object sendLock = new object();
        private static readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        private static readonly Dictionary<string, string> states = new Dictionary<string, string>();
        private static TcpListener listener;
        private static TcpClient client;
        private static NetworkStream stream;
        private static StreamWriter writer;
        private static StreamReader reader;
        private static Thread worker;
        private static volatile bool disconnectDetected;
        private static volatile string status = "Offline";
        private static int token;
        private static GameObject runner;
        private static string lastError = "";

        public static event Action<string, string> StateChanged;
        public static event Action<string, string> ActionRequested;
        public static event Action<string, string> ActionReceived;

        public static bool Active => role != Role.None;
        public static bool Connected => connected && client != null && client.Connected;
        public static bool InGame => inGame && Active;
        public static bool IsHost => role == Role.Host;
        public static bool IsClient => role == Role.Client;
        public static string Status => status ?? "";
        public static string LastError => lastError ?? "";
        public static string PeerName => peerName ?? "";
        public static int Generation => generation;
        public static bool LocalReady => localReadyGen == generation && generation > 0;
        public static bool RemoteReady => remoteReadyGen == generation && generation > 0;
        public static bool BothReady => LocalReady && RemoteReady;
        public static PlayerSnapshot RemoteSnapshot => remoteSnapshot;
        public static BikeSnapshot RemoteBike => remoteBike;
        public static Vector3 RemoteLogicalPosition => remoteSnapshot.pos;
        public static float RemoteYaw => remoteSnapshot.yaw;
        public static Dictionary<string, string> States => states;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ShutdownSockets();
            role = Role.None;
            connected = false;
            inGame = false;
            generation = 0;
            localReadyGen = remoteReadyGen = -1;
            cutsceneSkipPending = 0;
            startRequested = 0;
            startScene = null;
            prologueStage = -1;
            prologueStageTime = 0f;
            prologueReceivedAt = -10f;
            remoteSnapshot = default;
            remoteBike = default;
            peerName = "";
            states.Clear();
            StateChanged = null;
            ActionRequested = null;
            ActionReceived = null;
            runner = null;
            status = "Offline";
            lastError = "";
            disconnectDetected = false;
            token++;
        }

        public static bool IsBlockedByActiveNetwork =>
            role != Role.None && inGame;

        public static void EnsureRunner()
        {
            if (runner != null) return;
            runner = new GameObject("Multiplayer Session");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.AddComponent<MultiplayerSync>();
        }

        public static void StartHost()
        {
            Disconnect();
            EnsureRunner();
            token++;
            int myToken = token;
            role = Role.Host;
            connected = false;
            inGame = false;
            status = "Aguardando jogador...";
            lastError = "";
            worker = new Thread(() => HostLoop(myToken)) { IsBackground = true, Name = "ErmoHost" };
            worker.Start();
        }

        public static void StartClient(string address)
        {
            Disconnect();
            EnsureRunner();
            if (string.IsNullOrWhiteSpace(address)) address = DefaultIp;
            address = address.Trim();
            token++;
            int myToken = token;
            role = Role.Client;
            connected = false;
            inGame = false;
            status = "Conectando a " + address + "...";
            lastError = "";
            worker = new Thread(() => ClientLoop(address, myToken)) { IsBackground = true, Name = "ErmoClient" };
            worker.Start();
        }

        public static void Disconnect()
        {
            if (role != Role.None && connected)
            {
                TrySend(new NetMessage { type = "bye" });
            }
            token++;
            ShutdownSockets();
            role = Role.None;
            connected = false;
            inGame = false;
            generation = 0;
            localReadyGen = remoteReadyGen = -1;
            cutsceneSkipPending = 0;
            startRequested = 0;
            prologueStage = -1;
            remoteSnapshot = default;
            remoteBike = default;
            peerName = "";
            states.Clear();
            disconnectDetected = false;
            status = "Offline";
        }

        // Called by the front screen once a host connection has produced a
        // start message.
        public static bool ConsumeStartRequest(out string scenePath)
        {
            scenePath = null;
            if (Interlocked.Exchange(ref startRequested, 0) == 0) return false;
            scenePath = startScene;
            return !string.IsNullOrEmpty(scenePath);
        }

        public static void ClearStartRequest()
        {
            Interlocked.Exchange(ref startRequested, 0);
            startScene = null;
        }

        public static void NotifySceneReady(string scenePath)
        {
            if (!IsBlockedByActiveNetwork || string.IsNullOrEmpty(scenePath)) return;
            if (localReadyGen == generation) return;
            localReadyGen = generation;
            TrySend(new NetMessage { type = "ready", scene = scenePath, seq = generation });
        }

        public static void ResetReadyForTransition(int newGeneration)
        {
            generation = newGeneration;
            localReadyGen = -1;
            remoteReadyGen = -1;
        }

        // PhaseTransition calls this before doing anything locally. A host
        // broadcasts and loads; a client asks the host and waits for the
        // broadcast copy of the transition.
        public static bool InterceptPhaseTransition(PhaseDestination destination, Color fadeColor)
        {
            if (!IsBlockedByActiveNetwork || destination == null || !destination.IsValid) return false;
            if (IsHost)
            {
                BeginHostTransition(destination, fadeColor,
                    GameSession.ArrivingFromPrologue,
                    SchoolBootstrap.LyingArrivalPending,
                    FreezerArrival.IsRequested);
                return true;
            }

            var message = DestinationMessage(destination);
            message.type = "phaseRequest";
            message.arrivingFromPrologue = GameSession.ArrivingFromPrologue;
            message.schoolLying = SchoolBootstrap.LyingArrivalPending;
            message.freezerArrival = FreezerArrival.IsRequested;
            TrySend(message);
            status = "Aguardando o anfitrião...";
            return true;
        }

        private static void BeginHostTransition(PhaseDestination destination, Color fadeColor,
            bool arrivingFromPrologue, bool schoolLying, bool freezerArrival, bool fromRequest = false)
        {
            if (PhaseTransition.Busy && fromRequest) return;
            int seq = ++generation;
            ResetReadyForTransition(seq);
            var message = DestinationMessage(destination);
            message.type = "phase";
            message.seed = GameSession.RequestedSeed ?? "";
            message.seq = seq;
            message.arrivingFromPrologue = arrivingFromPrologue;
            message.schoolLying = schoolLying;
            message.freezerArrival = freezerArrival;
            TrySend(message);
            remoteSnapshot.valid = false;
            remoteBike = default;
            ApplyTransitionContext(arrivingFromPrologue, schoolLying, freezerArrival);
            PhaseTransition.GoDirect(destination, fadeColor);
        }

        private static void ReceivePhase(NetMessage message)
        {
            var destination = DestinationFromMessage(message);
            if (destination == null || !destination.IsValid) return;
            if (!string.IsNullOrWhiteSpace(message.seed))
                GameSession.JoinMultiplayerRun(message.seed, message.scene);
            ResetReadyForTransition(message.seq);
            if (message.seq != generation) generation = message.seq;
            remoteSnapshot.valid = false;
            remoteBike = default;
            ApplyTransitionContext(message.arrivingFromPrologue, message.schoolLying, message.freezerArrival);
            // The local preload (if any) is superseded by this authoritative
            // scene change.
            PhaseTransition.GoDirect(destination, Color.black);
        }

        private static void ApplyTransitionContext(bool arrivingFromPrologue, bool schoolLying, bool freezerArrival)
        {
            if (arrivingFromPrologue) GameSession.ArrivingFromPrologue = true;
            if (schoolLying) SchoolBootstrap.RequestLyingArrival();
            if (freezerArrival) FreezerArrival.RequestArrival();
        }

        private static NetMessage DestinationMessage(PhaseDestination destination)
        {
            return new NetMessage
            {
                scene = destination.scenePath,
                useSceneSpawn = destination.useSceneSpawn,
                spawnPosition = destination.spawnPosition,
                spawnYaw = destination.spawnYaw
            };
        }

        private static PhaseDestination DestinationFromMessage(NetMessage message)
        {
            if (string.IsNullOrWhiteSpace(message.scene)) return null;
            return new PhaseDestination
            {
                scenePath = message.scene,
                useSceneSpawn = message.useSceneSpawn,
                spawnPosition = message.spawnPosition,
                spawnYaw = message.spawnYaw
            };
        }

        public static void RequestCutsceneSkip()
        {
            if (!IsBlockedByActiveNetwork)
            {
                Interlocked.Exchange(ref cutsceneSkipPending, 1);
                return;
            }
            if (IsHost)
            {
                Interlocked.Exchange(ref cutsceneSkipPending, 1);
                TrySend(new NetMessage { type = "cutsceneSkip" });
            }
            else
            {
                TrySend(new NetMessage { type = "cutsceneSkipRequest" });
            }
        }

        public static bool ConsumeCutsceneSkip()
        {
            return Interlocked.Exchange(ref cutsceneSkipPending, 0) != 0;
        }

        public static void SendPrologueTimeline(int stage, float stageTime)
        {
            if (!IsBlockedByActiveNetwork || !IsHost) return;
            TrySend(new NetMessage { type = "prologue", stage = stage, stageTime = stageTime });
        }

        public static bool TryGetPrologueTimeline(out int stage, out float stageTime, out float receivedAt)
        {
            stage = prologueStage;
            stageTime = prologueStageTime;
            receivedAt = prologueReceivedAt;
            return prologueStage >= 0;
        }

        public static void SendSnapshot(string scene, int space, Vector3 logicalPosition, float yaw, float pitch,
            float roll, float headPitch, float headYaw, float headRoll,
            bool crouch, bool seated, bool driving, bool passenger, bool traversal,
            bool moving, bool running, bool waking, bool noclip)
        {
            if (!IsBlockedByActiveNetwork || !Connected) return;
            TrySend(new NetMessage
            {
                type = "snapshot",
                scene = scene,
                space = space,
                pos = logicalPosition,
                yaw = yaw,
                pitch = pitch,
                roll = roll,
                headPitch = headPitch,
                headYaw = headYaw,
                headRoll = headRoll,
                crouch = crouch,
                seated = seated,
                driving = driving,
                passenger = passenger,
                traversal = traversal,
                moving = moving,
                running = running,
                waking = waking,
                noclip = noclip,
                time = Time.unscaledTime
            });
        }

        public static void SendBikeState(bool active, string scene, int space, Vector3 logicalPosition,
            float yaw, float lean, bool riding)
        {
            if (!IsBlockedByActiveNetwork || !Connected) return;
            TrySend(new NetMessage
            {
                type = "bike",
                bikeActive = active,
                scene = scene,
                space = space,
                pos = logicalPosition,
                yaw = yaw,
                bikeLean = lean,
                driving = riding,
                time = Time.unscaledTime
            });
        }

        public static void PublishState(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            value ??= "";
            if (states.TryGetValue(key, out var existing) && existing == value) return;
            states[key] = value;
            if (!IsBlockedByActiveNetwork || !Connected) return;
            TrySend(new NetMessage { type = "kv", key = key, value = value });
        }

        // Stores a state locally without sending it. Used when a deterministic
        // local event (like a bell closing all school doors) should not turn
        // into a flood of individual network messages.
        public static void StoreState(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            states[key] = value ?? "";
        }

        public static bool TryGetState(string key, out string value)
        {
            if (string.IsNullOrEmpty(key)) { value = null; return false; }
            return states.TryGetValue(key, out value);
        }

        public static void ClearStates()
        {
            states.Clear();
        }

        public static string StableTransformKey(string prefix, Transform transform)
        {
            if (transform == null) return prefix;
            var parts = new List<string>(8);
            Transform current = transform;
            while (current != null)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            parts.Reverse();
            return prefix + ":" + string.Join("/", parts);
        }

        public static string StablePositionKey(string prefix, Vector3 position)
        {
            // Centimetre grid: enough to tell rebuilt rooms apart while ignoring
            // tiny floating-origin jitter.
            return $"{prefix}:{Mathf.RoundToInt(position.x * 100f)}:{Mathf.RoundToInt(position.y * 100f)}:{Mathf.RoundToInt(position.z * 100f)}";
        }

        public static void BroadcastAction(string action, string payload = "")
        {
            if (!IsBlockedByActiveNetwork || !IsHost || string.IsNullOrEmpty(action)) return;
            TrySend(new NetMessage { type = "action", action = action, payload = payload ?? "" });
        }

        public static void RequestAction(string action, string payload = "")
        {
            if (!IsBlockedByActiveNetwork || !IsClient || string.IsNullOrEmpty(action)) return;
            TrySend(new NetMessage { type = "actionRequest", action = action, payload = payload ?? "" });
        }

        public static string EncodeVector(Vector3 value) =>
            value.x.ToString("R", CultureInfo.InvariantCulture) + ";" +
            value.y.ToString("R", CultureInfo.InvariantCulture) + ";" +
            value.z.ToString("R", CultureInfo.InvariantCulture);

        public static bool DecodeVector(string text, out Vector3 value)
        {
            value = Vector3.zero;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split(';');
            if (parts.Length != 3) return false;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                return false;
            value = new Vector3(x, y, z);
            return true;
        }

        public static NetworkSpace CurrentSpace()
        {
            var scene = SceneManager.GetActiveScene();
            if (WaterWorld.Instance != null && WaterWorld.Instance.Visible &&
                scene.path == WaterWorld.ScenePath)
                return NetworkSpace.Water;
            if (AtacarejoWorld.Instance != null && AtacarejoWorld.Instance.Started)
                return NetworkSpace.Atacarejo;
            if (SchoolWorld.Instance != null && SchoolWorld.Instance.Started)
                return NetworkSpace.School;
            return NetworkSpace.Normal;
        }

        public static bool TryGetRemoteWorldPosition(out Vector3 worldPosition)
        {
            worldPosition = remoteSnapshot.pos;
            if (!remoteSnapshot.valid) return false;
            var scene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(remoteSnapshot.scene) && remoteSnapshot.scene != scene.path)
                return false;
            if (remoteSnapshot.space != (int)CurrentSpace())
                return false;
            worldPosition = LogicalToWorld(remoteSnapshot.pos, remoteSnapshot.space);
            return true;
        }

        public static Vector3 WorldToLogical(Vector3 worldPosition)
        {
            switch (CurrentSpace())
            {
                case NetworkSpace.Water:
                    return WaterWorld.Instance.LogicalPosition(worldPosition);
                case NetworkSpace.Atacarejo:
                    return AtacarejoWorld.Instance.LayoutPosition(worldPosition);
                case NetworkSpace.School:
                    return SchoolWorld.Instance.LayoutPosition(worldPosition);
                default:
                    return worldPosition;
            }
        }

        public static Vector3 LogicalToWorld(Vector3 logicalPosition, int space)
        {
            switch ((NetworkSpace)space)
            {
                case NetworkSpace.Water:
                    if (WaterWorld.Instance != null)
                        return WaterWorld.Instance.LogicalToWorld(logicalPosition);
                    break;
                case NetworkSpace.Atacarejo:
                    if (AtacarejoWorld.Instance != null)
                        return AtacarejoWorld.Instance.LayoutToWorld(logicalPosition);
                    break;
                case NetworkSpace.School:
                    if (SchoolWorld.Instance != null)
                        return SchoolWorld.Instance.LayoutToWorld(logicalPosition);
                    break;
            }
            return logicalPosition;
        }

        public static Vector3 LogicalToWorld(Vector3 logicalPosition) =>
            LogicalToWorld(logicalPosition, (int)CurrentSpace());

        // ------------------------------------------------------------- socket

        private static void HostLoop(int myToken)
        {
            try
            {
                var server = new TcpListener(IPAddress.Any, Port);
                listener = server;
                server.Start();
                status = "Aguardando jogador em " + LocalIPv4() + ":" + Port + "...";
                TcpClient accepted = server.AcceptTcpClient();
                if (myToken != token)
                {
                    accepted.Close();
                    return;
                }
                try { server.Stop(); } catch { }
                listener = null;
                AttachClient(accepted, myToken);
                status = "Conectado. Preparando partida...";
                // Use raw JSON on the socket thread so JsonUtility is only ever
                // touched on Unity's main thread.
                TrySendRaw("{\"type\":\"welcome\",\"name\":\"Anfitrião\"}");
            }
            catch (SocketException ex)
            {
                if (myToken == token && role == Role.Host && !disconnectDetected)
                {
                    disconnectDetected = true;
                    lastError = "Não foi possível abrir a porta " + Port + ": " + ex.Message;
                }
            }
            catch (Exception ex)
            {
                if (myToken == token && !disconnectDetected)
                {
                    disconnectDetected = true;
                    lastError = ex.Message;
                }
            }
        }

        private static void ClientLoop(string address, int myToken)
        {
            try
            {
                var tcp = new TcpClient();
                tcp.Connect(address, Port);
                if (myToken != token)
                {
                    tcp.Close();
                    return;
                }
                AttachClient(tcp, myToken);
                status = "Conectado. Aguardando o anfitrião...";
                TrySendRaw("{\"type\":\"hello\",\"name\":\"Convidado\"}");
            }
            catch (Exception ex)
            {
                if (myToken == token)
                {
                    disconnectDetected = true;
                    lastError = "Falha ao conectar em " + address + ":" + Port + ": " + ex.Message;
                }
            }
        }

        private static void AttachClient(TcpClient tcp, int myToken)
        {
            tcp.NoDelay = true;
            lock (sendLock)
            {
                if (myToken != token) { tcp.Close(); return; }
                client = tcp;
                stream = tcp.GetStream();
                writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                reader = new StreamReader(stream, Encoding.UTF8);
                connected = true;
            }
            var receive = new Thread(() => ReceiveLoop(myToken)) { IsBackground = true, Name = "ErmoReceive" };
            receive.Start();
        }

        private static void ReceiveLoop(int myToken)
        {
            try
            {
                while (myToken == token)
                {
                    string line = reader.ReadLine();
                    if (line == null) break;
                    if (line.Length > 0) inbox.Enqueue(line);
                }
            }
            catch { }
            if (myToken == token && connected && role != Role.None)
                disconnectDetected = true;
        }

        private static void TrySend(NetMessage message)
        {
            if (message == null) return;
            string json;
            try { json = JsonUtility.ToJson(message); }
            catch (Exception ex)
            {
                lastError = "Erro ao serializar mensagem de rede: " + ex.Message;
                disconnectDetected = true;
                return;
            }
            TrySendRaw(json);
        }

        private static void TrySendRaw(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            lock (sendLock)
            {
                if (writer == null) return;
                try
                {
                    writer.WriteLine(json);
                }
                catch (Exception ex)
                {
                    lastError = "Falha no envio de rede: " + ex.Message;
                    disconnectDetected = true;
                }
            }
        }

        private static void ShutdownSockets()
        {
            try { listener?.Stop(); } catch { }
            listener = null;
            lock (sendLock)
            {
                try { writer?.Dispose(); } catch { }
                try { reader?.Dispose(); } catch { }
                try { stream?.Dispose(); } catch { }
                try { client?.Close(); } catch { }
                writer = null; reader = null; stream = null; client = null;
            }
            worker = null;
        }

        public static void Pump()
        {
            if (disconnectDetected && role != Role.None)
            {
                disconnectDetected = false;
                bool wasInGame = inGame;
                string error = lastError;
                // Preserve the connection error text as the visible status.
                Disconnect();
                if (!string.IsNullOrEmpty(error))
                {
                    status = error;
                    Debug.LogWarning("[Multiplayer] " + error);
                }
                else if (wasInGame)
                {
                    status = "Outro jogador desconectou.";
                    Debug.LogWarning("[Multiplayer] Outro jogador desconectou.");
                }
            }

            while (inbox.TryDequeue(out string json))
            {
                NetMessage message = null;
                try { message = JsonUtility.FromJson<NetMessage>(json); }
                catch { }
                if (message == null || string.IsNullOrEmpty(message.type)) continue;
                Handle(message);
            }
        }

        private static void Handle(NetMessage message)
        {
            switch (message.type)
            {
                case "welcome":
                    peerName = message.name ?? "Anfitrião";
                    break;
                case "hello":
                    peerName = message.name ?? "Convidado";
                    if (role == Role.Host && !inGame)
                    {
                        string seed = GameSession.PrepareMultiplayerRun();
                        ResetReadyForTransition(1);
                        inGame = true;
                        var start = new NetMessage
                        {
                            type = "start",
                            seed = seed,
                            scene = PhaseDestination.PrologoScene,
                            seq = generation
                        };
                        TrySend(start);
                        startScene = PhaseDestination.PrologoScene;
                        Interlocked.Exchange(ref startRequested, 1);
                        status = "Partida iniciada";
                    }
                    break;
                case "start":
                    if (role == Role.Client)
                    {
                        GameSession.JoinMultiplayerRun(message.seed, message.scene);
                        ResetReadyForTransition(Mathf.Max(1, message.seq));
                        inGame = true;
                        startScene = message.scene;
                        Interlocked.Exchange(ref startRequested, 1);
                        status = "Partida iniciada";
                    }
                    break;
                case "phaseRequest":
                    if (role != Role.Host) break;
                    {
                        var destination = DestinationFromMessage(message);
                        if (destination == null || !PhaseTransition.CanStartDirect) break;
                        // A local host transition to the same scene has
                        // already been broadcast; ignore the late request.
                        if (destination.scenePath == SceneManager.GetActiveScene().path) break;
                        BeginHostTransition(destination, Color.black,
                            message.arrivingFromPrologue, message.schoolLying, message.freezerArrival, true);
                    }
                    break;
                case "phase":
                    if (role != Role.Client) break;
                    ReceivePhase(message);
                    break;
                case "ready":
                    if (message.seq == generation)
                        remoteReadyGen = message.seq;
                    break;
                case "snapshot":
                    remoteSnapshot = new PlayerSnapshot
                    {
                        scene = message.scene,
                        space = message.space,
                        pos = message.pos,
                        yaw = message.yaw,
                        pitch = message.pitch,
                        roll = message.roll,
                        headPitch = message.headPitch,
                        headYaw = message.headYaw,
                        headRoll = message.headRoll,
                        crouch = message.crouch,
                        seated = message.seated,
                        driving = message.driving,
                        passenger = message.passenger,
                        traversal = message.traversal,
                        moving = message.moving,
                        running = message.running,
                        waking = message.waking,
                        noclip = message.noclip,
                        receivedAt = Time.unscaledTime,
                        valid = true
                    };
                    break;
                case "bike":
                    remoteBike = new BikeSnapshot
                    {
                        active = message.bikeActive,
                        scene = message.scene,
                        space = message.space,
                        pos = message.pos,
                        yaw = message.yaw,
                        lean = message.bikeLean,
                        riding = message.driving,
                        receivedAt = Time.unscaledTime
                    };
                    break;
                case "prologue":
                    prologueStage = message.stage;
                    prologueStageTime = message.stageTime;
                    prologueReceivedAt = Time.unscaledTime;
                    break;
                case "cutsceneSkipRequest":
                    if (role != Role.Host) break;
                    Interlocked.Exchange(ref cutsceneSkipPending, 1);
                    TrySend(new NetMessage { type = "cutsceneSkip" });
                    break;
                case "cutsceneSkip":
                    if (role == Role.Client)
                        Interlocked.Exchange(ref cutsceneSkipPending, 1);
                    break;
                case "kv":
                    if (string.IsNullOrEmpty(message.key)) break;
                    string value = message.value ?? "";
                    if (states.TryGetValue(message.key, out var existing) && existing == value) break;
                    states[message.key] = value;
                    StateChanged?.Invoke(message.key, value);
                    break;
                case "action":
                    if (role == Role.Client)
                        ActionReceived?.Invoke(message.action ?? "", message.payload ?? "");
                    break;
                case "actionRequest":
                    if (role == Role.Host)
                        ActionRequested?.Invoke(message.action ?? "", message.payload ?? "");
                    break;
                case "bye":
                    disconnectDetected = true;
                    break;
            }
        }

        private static Role IsClientRole() => Role.Client;

        public static string LocalIPv4()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var address in host.AddressList)
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(address))
                        return address.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
