using System.Collections.Generic;
using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Combines the two boards into one MazeInput for co-op:
    ///   - maze board supplies Roll/Pitch
    ///   - ball board supplies BallMovement
    ///
    /// Menu buttons (Confirm/Back) only pass through from the master board.
    /// Exit passes through from either board. If one board is missing, the
    /// remaining board still drives the menu so the UI never becomes stuck.
    /// </summary>
    public sealed class DualUdpInputSource : MonoBehaviour, IMazeInputSource
    {
        [SerializeField, Min(1f)] private float maxBallAngle = 18f;

        private UdpInputSource source;

        public void Initialize(UdpInputSource input)
        {
            source = input;
        }

        public MazeInput Read()
        {
            if (source == null)
            {
                return Empty();
            }

            var devices = source.SnapshotDevices();
            var fresh = new List<UdpInputSource.DeviceState>();
            foreach (UdpInputSource.DeviceState dev in devices)
            {
                if (source.IsDeviceFresh(dev.DeviceId))
                {
                    fresh.Add(dev);
                }
            }

            if (fresh.Count == 0)
            {
                return Empty();
            }

            // One board left: keep the menu usable, but report disconnected so
            // gameplay pauses instead of pretending both players are present.
            if (fresh.Count == 1)
            {
                MazeInput only = source.ReadDevice(fresh[0].DeviceId);
                return new MazeInput(
                    only.Roll,
                    only.Pitch,
                    Gesture.None,
                    only.Button & (MazeButton.Confirm | MazeButton.Back |
                                   MazeButton.Pause | MazeButton.Exit),
                    ConnectionStatus.Disconnected,
                    Vector2.zero,
                    only.Pitch);
            }

            UdpInputSource.DeviceState mazeDev = Find(fresh, source.MazeDeviceId);
            UdpInputSource.DeviceState ballDev = Find(fresh, source.BallDeviceId);

            if (mazeDev == null && ballDev == null)
            {
                mazeDev = fresh[0];
                ballDev = fresh[1];
            }
            else if (mazeDev == null)
            {
                mazeDev = FirstOther(fresh, ballDev.DeviceId);
            }
            else if (ballDev == null)
            {
                ballDev = FirstOther(fresh, mazeDev.DeviceId);
            }

            if (mazeDev == null || ballDev == null ||
                mazeDev.DeviceId == ballDev.DeviceId)
            {
                return Empty();
            }

            MazeInput maze = source.ReadDevice(mazeDev.DeviceId);
            MazeInput ball = source.ReadDevice(ballDev.DeviceId);

            uint masterId = source.MasterDeviceId;
            if (masterId != mazeDev.DeviceId && masterId != ballDev.DeviceId)
            {
                masterId = mazeDev.DeviceId;
            }
            MazeInput master = masterId == ballDev.DeviceId ? ball : maze;

            bool freshBoth = maze.ConnectionStatus == ConnectionStatus.Connected &&
                             ball.ConnectionStatus == ConnectionStatus.Connected;

            MazeButton masterButtons = masterId == mazeDev.DeviceId
                ? maze.Button
                : masterId == ballDev.DeviceId
                    ? ball.Button
                    : MazeButton.None;

            MazeButton buttons = masterButtons &
                (MazeButton.Confirm | MazeButton.Back | MazeButton.Pause |
                 MazeButton.Camera | MazeButton.Calibrate);
            buttons |= (maze.Button | ball.Button) & MazeButton.Exit;

            Vector2 movement = new Vector2(ball.Roll, ball.Pitch) /
                               Mathf.Max(maxBallAngle, 0.1f);

            return new MazeInput(
                freshBoth ? maze.Roll : 0f,
                freshBoth ? maze.Pitch : 0f,
                Gesture.None,
                buttons,
                freshBoth ? ConnectionStatus.Connected : ConnectionStatus.Disconnected,
                freshBoth ? movement : Vector2.zero,
                freshBoth ? master.Pitch : 0f);
        }

        private static UdpInputSource.DeviceState Find(
            List<UdpInputSource.DeviceState> devices, uint id)
        {
            foreach (UdpInputSource.DeviceState dev in devices)
            {
                if (dev.DeviceId == id)
                {
                    return dev;
                }
            }
            return null;
        }

        private static UdpInputSource.DeviceState FirstOther(
            List<UdpInputSource.DeviceState> devices, uint id)
        {
            foreach (UdpInputSource.DeviceState dev in devices)
            {
                if (dev.DeviceId != id)
                {
                    return dev;
                }
            }
            return null;
        }

        private static MazeInput Empty() =>
            new MazeInput(0f, 0f, Gesture.None, MazeButton.None, ConnectionStatus.Disconnected);
    }
}
