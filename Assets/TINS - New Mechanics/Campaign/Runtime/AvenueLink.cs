using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace TINS.Campaign
{
    // Loopback by default. A remote development session needs two explicit addresses and a private room code.
    internal sealed class AvenueLink : IAvenueInput
    {
        private const uint Protocol = 0x544E5301;
        private const int DefaultPort = 38641;
        private static int port;
        private static IPAddress localAddress, partnerAddress;
        private static byte[] room;
        private readonly AvenueDatagrams wire;
        private static bool previousRunInBackground;
        private static float previousListenerVolume;
        internal static bool SeparateAudio => Viewer && room != null && !localAddress.Equals(partnerAddress);
        private static bool Silent => Probe || Viewer && !SeparateAudio;
        internal static bool Enabled { get; private set; }
        internal static bool Viewer { get; private set; }
        internal static bool Probe { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReadOptions()
        {
            Enabled = Viewer = Probe = false;
            localAddress=partnerAddress=IPAddress.Loopback;
            room=null;
#if UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD && !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            Viewer = Array.IndexOf(args, "-tins-guest") >= 0;
            Enabled = Viewer || Array.IndexOf(args, "-tins-host") >= 0;
            if (!Enabled) return;
            int bind=Array.IndexOf(args,"-tins-bind"),partner=Array.IndexOf(args,"-tins-peer");
            if(bind>=0 || partner>=0)
            {
                string token=Environment.GetEnvironmentVariable("TINS_AVENUE_ROOM");
                if(token!=null && token.Length==44)
                    try{room=Convert.FromBase64String(token);}catch(FormatException){room=null;}
                if(bind<0 || partner<0 || bind+1>=args.Length || partner+1>=args.Length ||
                    !PrivateAddress(args[bind+1],out localAddress) || !PrivateAddress(args[partner+1],out partnerAddress) ||
                    room==null || room.Length!=32)
                {
                    Debug.LogError("[Avenue] Invalid network options. Use the private session launcher.");
                    Enabled=Viewer=false;
                    room=null;
                    localAddress=partnerAddress=IPAddress.Loopback;
                    return;
                }
            }
            // A background instance must keep loading the localization tables before the title scene starts.
            previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Probe = Array.IndexOf(args, "-tins-probe") >= 0;
            // Same-PC clients share the host's speakers. Automated probes are silent on both sides.
            previousListenerVolume = AudioListener.volume;
            if (Silent) AudioListener.volume = 0f;
            int i = Array.IndexOf(args, "-tins-port");
            if (i < 0 || i+1 >= args.Length || !int.TryParse(args[i+1],out port) || port < 1024 || port > 65535)
                port = DefaultPort;
#endif
        }

        private static bool PrivateAddress(string value,out IPAddress address)
        {
            if(!IPAddress.TryParse(value,out address) || address.AddressFamily!=AddressFamily.InterNetwork)return false;
            byte[] b=address.GetAddressBytes();
            return b[0]==10 || b[0]==26 || b[0]==127 || (b[0]==192 && b[1]==168) ||
                (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==100 && b[1]>=64 && b[1]<=127);
        }

        private UdpClient socket;
        private IPEndPoint peer;
        private readonly uint id = BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0);
        private uint remote, sent, received, tap, applied;
        private AvenueButtons pending;
        private AvenueCommands input;
        private double last = -100, next;
        private readonly MemoryStream output = new(16384);
        private readonly BinaryWriter writer;
        private readonly AvenueReplica replica;
        private readonly AvenueLocalInput controls;
        private readonly Health actor;
        private readonly AvenueProbe probe;
        internal int Packets { get; private set; }
        internal AvenueReplica State => replica;
        internal bool Paused => replica.Paused;
        public bool Connected => remote != 0 && Time.realtimeSinceStartupAsDouble - last < 2.5;

        internal AvenueLink(CampaignMissionRuntime mission, Health a, Health b)
        {
            if (Silent) AudioListener.volume = 0f;
            actor = b;
            writer = new BinaryWriter(output);
            replica = new AvenueReplica(mission, a, b);
            if (Probe) probe = new AvenueProbe(mission, b);
            try
            {
                if (room!=null)wire=new AvenueDatagrams(room);
                socket = new UdpClient(new IPEndPoint(localAddress, Viewer ? 0 : port));
                socket.Client.ReceiveBufferSize = 512 * 1024;
                if (Viewer)
                {
                    peer = new IPEndPoint(partnerAddress, port);
                    controls = new AvenueLocalInput(UnityEngine.InputSystem.Gamepad.all.Count == 0,
                        UnityEngine.InputSystem.Gamepad.current);
                }
                Debug.Log($"[Avenue] {(Viewer ? "guest" : "host")} {(wire==null?"loopback":"authenticated")} {port}");
            }
            catch (SocketException e)
            {
                Debug.LogError("[Avenue] " + e.Message);
                socket?.Close();
                socket = null;
            }
        }

        public AvenueCommands Read(Vector2 origin)
        {
            var frame = input;
            input = new AvenueCommands(frame.Move, frame.Aim, 0, frame.Held);
            return Connected && Time.realtimeSinceStartupAsDouble - last < .25 ? frame : default;
        }

        internal void Poll()
        {
            if (socket == null) return;
            try
            {
                for (int i = 0; i < 96 && socket.Client.Poll(0,SelectMode.SelectRead); i++)
                {
                    IPEndPoint source = null;
                    var packet = socket.Receive(ref source);
                    if (packet.Length < 21 || !partnerAddress.Equals(source.Address)) continue;
                    if (peer != null && !source.Equals(peer) && (Viewer || Connected)) continue;
                    byte[] data=packet;
                    int length=packet.Length;
                    if(wire!=null && !wire.Open(packet,out data,out length))continue;
                    using var reader = new BinaryReader(new MemoryStream(data,0,length,false));
                    if (reader.ReadUInt32() != Protocol || reader.ReadBoolean() == Viewer) continue;
                    uint sender = reader.ReadUInt32(), recipient = reader.ReadUInt32(), sequence = reader.ReadUInt32();
                    uint action = reader.ReadUInt32();
                    if (sender == 0 || (recipient != id && (Viewer || recipient != 0))) continue;
                    if (remote != sender)
                    {
                        if (Connected) continue;
                        received = applied = tap = 0;
                        pending = 0;
                        input = default;
                    }
                    if (sequence <= received) continue;
                    if (Viewer)
                    {
                        if (!replica.Receive(reader)) continue;
                        if (action == tap) pending = 0;
                    }
                    else
                    {
                        if (length != 31) continue;
                        Vector2 move = ReadPair(reader), aim = ReadPair(reader);
                        var press = (AvenueButtons)reader.ReadByte();
                        var held = (AvenueButtons)reader.ReadByte();
                        if (recipient == 0 || action <= applied) press = 0;
                        else applied = action;
                        const AvenueButtons allowed = AvenueButtons.Fire | AvenueButtons.Flash | AvenueButtons.Reload |
                            AvenueButtons.Dash | AvenueButtons.Interact;
                        // Retain edges if several datagrams arrive before a simulation tick.
                        input = new AvenueCommands(move,aim,(input.Pressed | press) & allowed,
                            held & (AvenueButtons.Fire | AvenueButtons.Interact));
                    }
                    if (remote != sender) Debug.Log("[Avenue] linked P2");
                    remote = sender;
                    peer = source;
                    received = sequence;
                    Packets++;
                    last = Time.realtimeSinceStartupAsDouble;
                }
            }
            catch (EndOfStreamException) { /* A truncated frame cannot advance the sequence. */ }
            catch (SocketException e) { if (e.SocketErrorCode != SocketError.ConnectionReset) Debug.LogWarning(e.Message); }
        }

        private static Vector2 ReadPair(BinaryReader reader) =>
            new Vector2(reader.ReadInt16(),reader.ReadInt16()) / 32767f;

        private void Pair(Vector2 value)
        {
            writer.Write((short)(value.x * 32767f));
            writer.Write((short)(value.y * 32767f));
        }

        internal void Tick()
        {
            if (socket == null)
            {
                if (Probe) Application.Quit(1);
                return;
            }
            if (Viewer) replica.Display();
            var now = Time.realtimeSinceStartupAsDouble;
            var frame = Viewer ? probe != null ? probe.Sample(Connected, replica.Ready) :
                controls.Read(actor.transform.position) : default;
            if (Viewer && frame.Pressed != 0 && pending == 0 && Connected && !Paused)
            {
                tap++;
                pending = frame.Pressed;
            }
            probe?.Check(this, replica);
            if (Viewer && probe?.DropInput == true) return;
            if (peer == null || (now < next && frame.Pressed == 0)) return;
            next = now + (Viewer ? 1d/60 : 1d/30);
            output.Position = 0;
            writer.Write(Protocol);
            writer.Write(Viewer);
            writer.Write(id);
            writer.Write(remote);
            writer.Write(++sent);
            writer.Write(Viewer ? tap : applied);
            if (Viewer)
            {
                if (!Connected || Paused) { frame = default; pending = 0; }
                Pair(frame.Move);
                Pair(frame.Aim);
                writer.Write((byte)pending);
                writer.Write((byte)frame.Held);
            }
            else replica.Send(writer);
            try
            {
                if(wire!=null)wire.Send(socket,peer,output.GetBuffer(),(int)output.Position,id,sent);
                else socket.Send(output.GetBuffer(),(int)output.Position,peer);
            }
            catch (SocketException e) { if (e.SocketErrorCode != SocketError.ConnectionReset) Debug.LogWarning(e.Message); }
        }

        public void Dispose()
        {
            if (Silent && !Probe) AudioListener.volume = previousListenerVolume;
            Application.runInBackground = previousRunInBackground;
            Enabled = Viewer = Probe = false;
            if(room!=null) Array.Clear(room,0,room.Length);
            room=null;
            controls?.Dispose();
            wire?.Dispose();
            socket?.Close();
            writer.Dispose();
            replica.Dispose();
        }
    }
}
