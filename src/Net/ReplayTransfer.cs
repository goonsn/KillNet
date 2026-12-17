using System;
using System.IO;

namespace Killcraft
{
    // The sender splits a replay into fixed-size pieces, with a possible short final piece.
    internal sealed class ReplayTransfer
    {
        public const int Piece = 24000;
        public readonly byte[] Data;
        private readonly bool[] received;
        private int remaining;

        public ReplayTransfer(int length)
        {
            Data = new byte[length];
            remaining = (length + Piece - 1) / Piece;
            received = new bool[remaining];
        }

        // Only the piece that completes coverage may trigger a save.
        public bool Accept(BinaryReader reader, int offset, int count)
        {
            if (offset < 0 || offset >= Data.Length || offset % Piece != 0
                || count != Math.Min(Piece, Data.Length - offset) || received[offset / Piece])
            {
                return false;
            }
            int end = offset + count;
            for (int pos = offset; pos < end;)
            {
                int read = reader.Read(Data, pos, end - pos);
                if (read == 0)
                {
                    return false;
                }
                pos += read;
            }
            received[offset / Piece] = true;
            return --remaining == 0;
        }
    }
}
