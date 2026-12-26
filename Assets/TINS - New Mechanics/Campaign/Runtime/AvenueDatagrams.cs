using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace TINS.Campaign
{
    // Authentication is additional to the private network. This protocol does not encrypt gameplay.
    // Keep each packet below a typical VPN MTU, accept reordering but never apply a partial snapshot.
    internal sealed class AvenueDatagrams : IDisposable
    {
        private const int Segment = 1080, Header = 12, Tag = 32, Limit = 20;
        private readonly HMACSHA256 mac;
        private readonly byte[] buffer = new byte[Segment + Header + Tag];
        private readonly Slot[] slots = { new(), new(), new() };
        private sealed class Slot
        {
            internal uint session, number, seen;
            internal int size;
            internal byte[] bytes = new byte[Limit * Segment];
        }
        internal AvenueDatagrams(byte[] key)
        {
            if (key == null || key.Length != 32) throw new ArgumentException("Room code is invalid.");
            mac = new HMACSHA256(key);
        }

        internal void Send(UdpClient socket, IPEndPoint peer, byte[] source, int length, uint session, uint sequence)
        {
            if (length < 21 || length > Limit * Segment) return;
            Buffer.BlockCopy(BitConverter.GetBytes(session), 0, buffer, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(sequence), 0, buffer, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)length), 0, buffer, 8, 2);
            buffer[11] = 1;
            for (int offset = 0; offset < length; offset += Segment)
            {
                buffer[10] = (byte)(offset / Segment);
                int n = Math.Min(Segment, length - offset);
                Buffer.BlockCopy(source, offset, buffer, Header, n);
                var signature = mac.ComputeHash(buffer, 0, Header + n);
                Buffer.BlockCopy(signature, 0, buffer, Header + n, Tag);
                socket.Send(buffer, Header + n + Tag, peer);
            }
        }

        internal bool Open(byte[] datagram, out byte[] data, out int length)
        {
            data = null;
            length = 0;
            if (datagram.Length <= Header + Tag || datagram.Length > Header + Tag + Segment || datagram[11] != 1) return false;
            int bytes = datagram.Length - Tag;
            if (!CryptographicOperations.FixedTimeEquals(mac.ComputeHash(datagram, 0, bytes), new ReadOnlySpan<byte>(datagram, bytes, Tag))) return false;
            uint session = BitConverter.ToUInt32(datagram, 0), number = BitConverter.ToUInt32(datagram, 4);
            int total = BitConverter.ToUInt16(datagram, 8), index = datagram[10], offset = index * Segment;
            if (total < 21 || total > Limit * Segment || offset >= total || bytes - Header != Math.Min(Segment, total - offset)) return false;
            var slot = slots[number % 3];
            if (slot.session != session || slot.number != number || slot.size != total)
            {
                slot.session = session;
                slot.number = number;
                slot.size = total;
                slot.seen = 0;
            }
            Buffer.BlockCopy(datagram, Header, slot.bytes, offset, bytes - Header);
            slot.seen |= 1u << index;
            if (slot.seen != (1u << ((total + Segment - 1) / Segment)) - 1u) return false;
            // Caller consumes bytes synchronously and still checks role, recipient and monotonic sequence.
            if (BitConverter.ToUInt32(slot.bytes, 5) != session || BitConverter.ToUInt32(slot.bytes, 13) != number) return false;
            data = slot.bytes;
            length = total;
            return true;
        }
        public void Dispose() => mac.Dispose();
    }
}
