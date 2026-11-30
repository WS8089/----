using System;
using UnityEngine;

namespace BearPi.TiltMaze
{
    public enum ConnectionStatus { Disconnected, Connected, Simulated }

    public enum InputMode { Keyboard, Motion }

    [Flags]
    public enum Gesture { None = 0, Brake = 1, Shield = 2, Special = 4 }

    [Flags]
    public enum MazeButton
    {
        None = 0,
        Camera = 1,
        Calibrate = 2,
        Pause = 4,
        Confirm = 8,
        Back = 16,
        Exit = 32,
        Special = 64
    }

    // Attitude in degrees. Events are consumed on the first read after arrival.
    public readonly struct MazeInput
    {
        public readonly float Roll;
        public readonly float Pitch;
        public readonly Gesture Gesture;
        public readonly MazeButton Button;
        public readonly ConnectionStatus ConnectionStatus;
        public readonly Vector2 BallMovement;
        public readonly float MenuPitch;

        public MazeInput(float roll, float pitch, Gesture gesture, MazeButton button,
            ConnectionStatus connectionStatus, Vector2 ballMovement = default,
            float menuPitch = float.NaN)
        {
            Roll = roll;
            Pitch = pitch;
            Gesture = gesture;
            Button = button;
            ConnectionStatus = connectionStatus;
            BallMovement = Vector2.ClampMagnitude(ballMovement, 1f);
            MenuPitch = float.IsNaN(menuPitch) ? pitch : menuPitch;
        }
    }

    public interface IMazeInputSource
    {
        MazeInput Read();
    }
}
