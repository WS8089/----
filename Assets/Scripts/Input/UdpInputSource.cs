using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Receives BearPi board packets and assigns master/guest roles.
    ///
    /// Wire format (32 bytes, little-endian):
    ///   uint32 seq, uint32 ms, int32 nx, int32 ny, int32 nz,
    ///   uint32 buttons, uint32 deviceId, uint8 role, uint8 flags,
    ///   uint16 reserved
    ///
    /// buttons bit0 = confirm (F1), bit1 = back (F2), bit2 = exit (F2 long),
    /// bit3 = special (F1 held + board flipped ~90 degrees).
    /// role: 0 unassigned, 1 master, 2 guest.
    ///
    /// Role commands are sent to each board on UDP 9998. The board reports
    /// its current role in every packet, which acts as the acknowledgement.
    /// </summary>
    public sealed class UdpInputSource : MonoBehaviour, IMazeInputSource
    {
        public const int PacketSize = 32;
        private const uint RoleMagic = 0x524F4C45u;   // "ROLE"
        private const byte RoleMaster = 1;
        private const byte RoleGuest = 2;
        private const int RolePort = 9998;
        private const float RoleRetrySeconds = 0.25f;

        [Header("UDP")]
        [SerializeField, Min(1)] private int port = 9999;
        [SerializeField, Min(0.05f)] private float staleTimeout = 0.3f;
        [SerializeField, Min(0.2f)] private float masterTimeout = 1.0f;
        [SerializeField, Min(0.2f)] private float disconnectTimeout = 1.0f;
        [SerializeField] private bool logStats = true;

        [Header("Mapping")]
        [Tooltip("Swap the board X/Y axes if the maze tilts along the wrong axis.")]
        [SerializeField] private bool swapAxes;
        [SerializeField] private bool invertRoll;
        [SerializeField] private bool invertPitch;

        [Header("Keyboard edges (attitude still comes from UDP)")]
        [SerializeField] private KeyCode brakeKey = KeyCode.Space;
        [SerializeField] private KeyCode shieldKey = KeyCode.Q;
        [SerializeField] private KeyCode cameraKey = KeyCode.V;
        [SerializeField] private KeyCode calibrateKey = KeyCode.R;
        [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
        [SerializeField] private KeyCode confirmKey = KeyCode.Return;
        [SerializeField] private KeyCode backKey = KeyCode.Backspace;

        public sealed class DeviceState
        {
            public uint DeviceId;
            public byte ReportedRole;
            public byte AssignedRole;
            public Vector3 Normal;
            public uint PendingButtons;
            public double LastSeen;
            public IPEndPoint EndPoint;
            public uint Seq;
            public double LastRoleSent;
            public bool Online;
            public bool PendingConnectLog;
        }

        private readonly Dictionary<uint, DeviceState> devices =
            new Dictionary<uint, DeviceState>();
        private readonly object deviceLock = new object();

        // Thread-safe clock: Unity's realtimeSinceStartupAsDouble is
        // main-thread only, so the receive thread uses Stopwatch.
        private static readonly System.Diagnostics.Stopwatch Clock =
            System.Diagnostics.Stopwatch.StartNew();
        private static double Now => Clock.Elapsed.TotalSeconds;

        private UdpClient client;
        private UdpClient roleClient;
        private Thread thread;
        private volatile bool running;

        private long packets;
        private double lastPacketTime = double.NegativeInfinity;
        private string lastError;
        private bool hasSample;
        private float nextStatsLog;
        private bool loggedFirstPacket;
        private bool loggedBadLength;

        private uint masterDeviceId;
        private uint mazeDeviceId;
        private uint ballDeviceId;
        private double roleScanUntil;
        private bool roleScanDone;

        public int Port => port;
        public long Packets => Interlocked.Read(ref packets);
        public long Lost => 0;
        public string LastError => lastError;
        public uint MasterDeviceId => masterDeviceId;
        public uint MazeDeviceId => mazeDeviceId;
        public uint BallDeviceId => ballDeviceId;

        public bool Active { get; set; }

        /// <summary>(deviceId, connected, role)</summary>
        public event Action<uint, bool, byte> DeviceConnectionChanged;

        public bool IsConnected =>
            hasSample && (Now - lastPacketTime) <= staleTimeout;

        public int DeviceCount
        {
            get
            {
                lock (deviceLock)
                {
                    return devices.Count;
                }
            }
        }

        public int FreshDeviceCount
        {
            get
            {
                lock (deviceLock)
                {
                    int count = 0;
                    foreach (DeviceState dev in devices.Values)
                    {
                        if (IsFresh(dev))
                        {
                            count++;
                        }
                    }
                    return count;
                }
            }
        }

        public bool IsDeviceFresh(uint deviceId)
        {
            lock (deviceLock)
            {
                return devices.TryGetValue(deviceId, out DeviceState dev) && IsFresh(dev);
            }
        }

        private void Start()
        {
            try
            {
                client = new UdpClient(port);
                client.Client.ReceiveTimeout = 200;
                roleClient = new UdpClient();
                roleScanUntil = Now + 1.5;
                running = true;
                thread = new Thread(ReceiveLoop)
                {
                    IsBackground = true,
                    Name = $"ImuUdp:{port}"
                };
                thread.Start();
                Debug.Log($"[IMU] listening on udp {port}, roles -> udp {RolePort}");
            }
            catch (Exception e)
            {
                lastError = e.Message;
                running = false;
                Debug.LogError($"[IMU] cannot bind udp {port}: {e.Message}");
            }
        }

        private void ReceiveLoop()
        {
            var endpoint = new IPEndPoint(IPAddress.Any, 0);

            while (running)
            {
                try
                {
                    byte[] data = client.Receive(ref endpoint);
                    if (data.Length != PacketSize)
                    {
                        if (!loggedBadLength)
                        {
                            loggedBadLength = true;
                            Debug.LogWarning($"[IMU] unexpected packet length {data.Length}, " +
                                             $"expected {PacketSize}. Update the board firmware.");
                        }
                        continue;
                    }

                    uint seq = BitConverter.ToUInt32(data, 0);
                    uint ms = BitConverter.ToUInt32(data, 4);
                    float nx = BitConverter.ToInt32(data, 8) / 10000f;
                    float ny = BitConverter.ToInt32(data, 12) / 10000f;
                    float nz = BitConverter.ToInt32(data, 16) / 10000f;
                    uint buttons = BitConverter.ToUInt32(data, 20);
                    uint deviceId = BitConverter.ToUInt32(data, 24);
                    byte role = data[28];

                    if (deviceId == 0)
                    {
                        continue;
                    }

                    var normal = new Vector3(nx, ny, nz);
                    if (normal.sqrMagnitude < 0.25f)
                    {
                        continue;
                    }
                    normal.Normalize();

                    double now = Now;
                    bool first = false;

                    lock (deviceLock)
                    {
                        if (!devices.TryGetValue(deviceId, out DeviceState dev))
                        {
                            dev = new DeviceState
                            {
                                DeviceId = deviceId,
                                Online = true,
                                PendingConnectLog = true
                            };
                            devices[deviceId] = dev;
                            first = true;
                            if (mazeDeviceId == 0)
                            {
                                mazeDeviceId = deviceId;
                            }
                            else if (ballDeviceId == 0 && deviceId != mazeDeviceId)
                            {
                                ballDeviceId = deviceId;
                            }
                        }
                        else if (!dev.Online)
                        {
                            dev.Online = true;
                            dev.PendingConnectLog = true;
                        }

                        dev.Seq = seq;
                        dev.ReportedRole = role;
                        dev.EndPoint = new IPEndPoint(endpoint.Address, endpoint.Port);
                        dev.LastSeen = now;
                        dev.Normal = normal;
                        dev.PendingButtons |= buttons;

                        if (masterDeviceId == 0 && role == RoleMaster)
                        {
                            masterDeviceId = deviceId;
                        }
                    }

                    lastPacketTime = now;
                    hasSample = true;
                    lastError = null;
                    Interlocked.Increment(ref packets);

                    if (first && !loggedFirstPacket)
                    {
                        loggedFirstPacket = true;
                        Debug.Log($"[IMU] first packet device=0x{deviceId:X8} role={role}");
                    }
                }
                catch (SocketException)
                {
                    // 200 ms receive timeout; keep waiting.
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception e)
                {
                    lastError = e.Message;
                }
            }
        }

        private void Update()
        {
            TickRoles();
            LogDeviceEvents();

            if (!Active || !logStats || Time.unscaledTime < nextStatsLog)
            {
                return;
            }

            nextStatsLog = Time.unscaledTime + 1f;
            string suffix = string.IsNullOrEmpty(lastError) ? string.Empty : $" lastError={lastError}";
            Debug.Log($"[IMU] udp {port}: packets={Packets} devices={DeviceCount} " +
                      $"fresh={FreshDeviceCount} master=0x{masterDeviceId:X8} " +
                      $"status={(IsConnected ? "Connected" : "Disconnected")}{suffix}");
        }

        /// <summary>
        /// Reads one device and consumes its button edges. The master device
        /// additionally receives the keyboard fallback edges.
        /// </summary>
        public MazeInput ReadDevice(uint deviceId)
        {
            DeviceState dev;
            uint buttons = 0;

            lock (deviceLock)
            {
                if (!devices.TryGetValue(deviceId, out dev))
                {
                    return Empty();
                }
                buttons = dev.PendingButtons;
                dev.PendingButtons = 0;
            }

            MapNormal(dev.Normal, out float roll, out float pitch);
            bool fresh = IsFresh(dev);
            MazeButton btn = MapButtons(buttons);
            Gesture gestures = Gesture.None;
            if ((btn & MazeButton.Special) != 0)
            {
                gestures |= Gesture.Special;
                Debug.Log($"[IMU] special action from 0x{deviceId:X8}");
            }
            if (deviceId == masterDeviceId)
            {
                btn |= KeyboardButtons();
                gestures = KeyboardGestures();
            }

            return new MazeInput(
                fresh ? roll : 0f,
                fresh ? pitch : 0f,
                gestures,
                btn,
                fresh ? ConnectionStatus.Connected : ConnectionStatus.Disconnected);
        }

        /// <summary>Single-player read: master device, or the first device.</summary>
        public MazeInput Read()
        {
            uint id = masterDeviceId;

            if (id == 0)
            {
                id = mazeDeviceId;
            }
            if (id == 0)
            {
                lock (deviceLock)
                {
                    foreach (uint key in devices.Keys)
                    {
                        id = key;
                        break;
                    }
                }
            }

            return id == 0 ? Empty() : ReadDevice(id);
        }

        public DeviceState[] SnapshotDevices()
        {
            lock (deviceLock)
            {
                var copy = new DeviceState[devices.Count];
                devices.Values.CopyTo(copy, 0);
                return copy;
            }
        }

        private void LogDeviceEvents()
        {
            DeviceState[] snapshot = SnapshotDevices();
            double now = Now;

            foreach (DeviceState dev in snapshot)
            {
                if (dev.PendingConnectLog)
                {
                    dev.PendingConnectLog = false;
                    string role = dev.ReportedRole == RoleMaster
                        ? "master"
                        : dev.ReportedRole == RoleGuest ? "guest" : "unassigned";
                    Debug.Log($"[IMU] device connected: 0x{dev.DeviceId:X8} role={role}");
                    DeviceConnectionChanged?.Invoke(dev.DeviceId, true, dev.ReportedRole);
                }

                if (dev.Online && (now - dev.LastSeen) > disconnectTimeout)
                {
                    dev.Online = false;
                    Debug.Log($"[IMU] device disconnected: 0x{dev.DeviceId:X8}");
                    DeviceConnectionChanged?.Invoke(dev.DeviceId, false, dev.ReportedRole);
                }
            }
        }

        private void TickRoles()
        {
            DeviceState[] snapshot = SnapshotDevices();
            double now = Now;
            uint beforeMaster = masterDeviceId;

            // On PC restart, give the boards a moment to report their saved
            // role before assigning a new master. This prevents a guest packet
            // that arrives first from stealing the master role.
            if (!roleScanDone)
            {
                foreach (DeviceState dev in snapshot)
                {
                    if (dev.ReportedRole == RoleMaster && IsFresh(dev))
                    {
                        masterDeviceId = dev.DeviceId;
                        roleScanDone = true;
                        break;
                    }
                }

                if (!roleScanDone)
                {
                    if (now < roleScanUntil)
                    {
                        return;
                    }
                    roleScanDone = true;
                }
            }

            if (masterDeviceId != 0)
            {
                bool masterFresh = false;
                foreach (DeviceState dev in snapshot)
                {
                    if (dev.DeviceId == masterDeviceId &&
                        (now - dev.LastSeen) <= masterTimeout)
                    {
                        masterFresh = true;
                        break;
                    }
                }
                if (!masterFresh)
                {
                    masterDeviceId = 0;
                    roleScanDone = false;
                    roleScanUntil = now + masterTimeout;
                }
            }

            // PC restart: trust a board that still reports MASTER.
            if (masterDeviceId == 0)
            {
                foreach (DeviceState dev in snapshot)
                {
                    if (dev.ReportedRole == RoleMaster && IsFresh(dev))
                    {
                        masterDeviceId = dev.DeviceId;
                        break;
                    }
                }
            }

            if (masterDeviceId == 0)
            {
                foreach (DeviceState dev in snapshot)
                {
                    if (IsFresh(dev))
                    {
                        masterDeviceId = dev.DeviceId;
                        break;
                    }
                }
            }

            if (beforeMaster != masterDeviceId)
            {
                Debug.Log(masterDeviceId == 0
                    ? "[IMU] master lost"
                    : $"[IMU] master -> 0x{masterDeviceId:X8}");
            }

            foreach (DeviceState dev in snapshot)
            {
                if (dev.EndPoint == null || !IsFresh(dev))
                {
                    continue;
                }

                byte target = dev.DeviceId == masterDeviceId ? RoleMaster : RoleGuest;
                if (dev.ReportedRole == target)
                {
                    dev.AssignedRole = target;
                    continue;
                }

                if (now - dev.LastRoleSent < RoleRetrySeconds)
                {
                    continue;
                }

                if (dev.AssignedRole != target)
                {
                    Debug.Log($"[IMU] role 0x{dev.DeviceId:X8} -> " +
                              (target == RoleMaster ? "MASTER" : "GUEST"));
                }
                dev.LastRoleSent = now;
                dev.AssignedRole = target;
                SendRole(dev, target);
            }
        }

        private void SendRole(DeviceState dev, byte role)
        {
            if (roleClient == null || dev.EndPoint == null)
            {
                return;
            }

            byte[] packet = new byte[12];
            BitConverter.GetBytes(RoleMagic).CopyTo(packet, 0);
            BitConverter.GetBytes(dev.DeviceId).CopyTo(packet, 4);
            packet[8] = role;

            try
            {
                roleClient.Send(packet, packet.Length,
                    new IPEndPoint(dev.EndPoint.Address, RolePort));
            }
            catch (Exception e)
            {
                lastError = e.Message;
            }
        }

        private bool IsFresh(DeviceState dev) =>
            Now - dev.LastSeen <= staleTimeout;

        private void MapNormal(Vector3 boardNormal, out float roll, out float pitch)
        {
            Vector3 up = swapAxes
                ? new Vector3(boardNormal.y, boardNormal.z, boardNormal.x)
                : new Vector3(boardNormal.x, boardNormal.z, boardNormal.y);

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, up.normalized);
            Vector3 euler = rotation.eulerAngles;
            float mappedPitch = Mathf.DeltaAngle(0f, euler.x);
            float mappedRoll = -Mathf.DeltaAngle(0f, euler.z);

            roll = invertRoll ? -mappedRoll : mappedRoll;
            pitch = invertPitch ? -mappedPitch : mappedPitch;
        }

        private static MazeButton MapButtons(uint bits)
        {
            MazeButton buttons = MazeButton.None;
            if ((bits & 0x01u) != 0) buttons |= MazeButton.Confirm;
            if ((bits & 0x02u) != 0) buttons |= MazeButton.Back;
            if ((bits & 0x04u) != 0) buttons |= MazeButton.Exit;
            if ((bits & 0x08u) != 0) buttons |= MazeButton.Special;
            return buttons;
        }

        private MazeButton KeyboardButtons()
        {
            MazeButton buttons = MazeButton.None;
            if (Input.GetKeyDown(cameraKey)) buttons |= MazeButton.Camera;
            if (Input.GetKeyDown(calibrateKey)) buttons |= MazeButton.Calibrate;
            if (Input.GetKeyDown(pauseKey)) buttons |= MazeButton.Pause;
            if (Input.GetKeyDown(confirmKey)) buttons |= MazeButton.Confirm;
            if (Input.GetKeyDown(backKey)) buttons |= MazeButton.Back;
            return buttons;
        }

        private Gesture KeyboardGestures()
        {
            Gesture gestures = Gesture.None;
            if (Input.GetKeyDown(brakeKey)) gestures |= Gesture.Brake;
            if (Input.GetKeyDown(shieldKey)) gestures |= Gesture.Shield;
            return gestures;
        }

        private static MazeInput Empty() =>
            new MazeInput(0f, 0f, Gesture.None, MazeButton.None, ConnectionStatus.Disconnected);

        private void OnDestroy() => Stop();
        private void OnApplicationQuit() => Stop();

        private void Stop()
        {
            running = false;
            try { client?.Close(); } catch { }
            try { roleClient?.Close(); } catch { }
            if (thread != null && thread.IsAlive)
            {
                thread.Join(200);
            }
            client = null;
            roleClient = null;
            thread = null;
        }
    }
}
