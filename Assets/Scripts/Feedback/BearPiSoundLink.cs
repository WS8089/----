using System;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Sends sound commands to the BearPi board (E53_ST1 buzzer).
    ///
    /// Protocol: ASCII "SND,1" (world clear), "SND,2" (death), "SND,0" (stop)
    /// to boardIp:9997. The board listens on UDP 9997.
    ///
    /// Default target is the broadcast address, so no board IP is required
    /// when PC and board are on the same subnet. If broadcast is blocked,
    /// set boardIp to the address printed by the board's DHCP log.
    /// </summary>
    public sealed class BearPiSoundLink : MonoBehaviour
    {
        [SerializeField] private string boardIp = "255.255.255.255";
        [SerializeField, Min(1)] private int port = 9997;
        [SerializeField] private bool logCommands = true;

        private UdpClient udp;

        private void Awake()
        {
            // Force IPv4: the default UdpClient() may prefer IPv6 and
            // broadcast to 255.255.255.255 would then go nowhere.
            udp = new UdpClient(AddressFamily.InterNetwork);
            udp.EnableBroadcast = true;
        }

        public void SendWorldClear() => Send("SND,1");
        public void SendDeath() => Send("SND,2");
        public void SendStop() => Send("SND,0");

        private void Send(string command)
        {
            if (udp == null)
            {
                return;
            }

            try
            {
                byte[] bytes = Encoding.ASCII.GetBytes(command);
                udp.Send(bytes, bytes.Length, boardIp, port);
                if (logCommands)
                {
                    Debug.Log($"[SOUND] {command} -> {boardIp}:{port}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SOUND] send failed: {e.Message}");
            }
        }

        private void OnDestroy()
        {
            udp?.Close();
            udp = null;
        }
    }
}
