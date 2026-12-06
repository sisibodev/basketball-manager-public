using System;
using System.IO;
using System.IO.Compression;

namespace Basketball.Sim.SpatialSim
{
    // 좌표 기록을 세이브에 넣을 글자로 줄인다 (명경기 보관함, 작업 90).
    // 형식: base64( Deflate( [판 1][varint 한 프레임 칸 수][varint 프레임 수][칸 0의 모든 프레임, 칸 1의 모든 프레임 …: 앞 프레임과의 차이, zigzag varint] ) )
    // 좌표·시각은 틱마다 조금씩만 바뀌어 차이가 작고, 칸끼리 모아 두면 Deflate가 더 잘 줄인다 (한 경기 약 350KB → 140KB). 빈 글자 = 기록 없음
    public static class TraceCodec
    {
        private const byte Version = 1;
        private const int MaxInts = 20_000_000;   // 망가진 글자가 터무니없는 크기를 말할 때 막는다 (실제 한 경기는 수십만 칸)

        public static string Encode(SpatialTrace? trace)
        {
            if (trace == null || trace.FrameCount == 0) return "";
            int[] raw = trace.ToRaw();
            int stride = SpatialTrace.FrameStride;
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            {
                var w = new BufferedStream(deflate, 1 << 16);
                w.WriteByte(Version);
                WriteVarint(w, (uint)stride);
                WriteVarint(w, (uint)trace.FrameCount);
                int frames = trace.FrameCount;
                for (int c = 0; c < stride; c++)
                {
                    int before = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        int v = raw[f * stride + c];
                        WriteVarint(w, ZigZag(v - before));
                        before = v;
                    }
                }
                w.Flush();
            }
            return Convert.ToBase64String(packed.ToArray());
        }

        // 없거나 읽을 수 없으면 null (그 경기는 이벤트로만 다시 본다)
        public static SpatialTrace? Decode(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                byte[] bytes = Convert.FromBase64String(text);
                using var deflate = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress);
                var r = new BufferedStream(deflate, 1 << 16);
                if (r.ReadByte() != Version) return null;
                int stride = (int)ReadVarint(r);
                long frames = ReadVarint(r);
                if (stride != SpatialTrace.FrameStride || frames <= 0 || frames * stride > MaxInts) return null;
                var raw = new int[frames * stride];
                for (int c = 0; c < stride; c++)
                {
                    int before = 0;
                    for (long f = 0; f < frames; f++)
                    {
                        before += UnZigZag(ReadVarint(r));
                        raw[f * stride + c] = before;
                    }
                }
                return SpatialTrace.FromRaw(raw);
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidDataException || ex is EndOfStreamException || ex is ArgumentException || ex is OverflowException)
            {
                return null;
            }
        }

        private static uint ZigZag(int v) => (uint)((v << 1) ^ (v >> 31));

        private static int UnZigZag(uint v) => (int)(v >> 1) ^ -(int)(v & 1);

        private static void WriteVarint(Stream s, uint v)
        {
            while (v >= 0x80)
            {
                s.WriteByte((byte)(v | 0x80));
                v >>= 7;
            }
            s.WriteByte((byte)v);
        }

        private static uint ReadVarint(Stream s)
        {
            uint v = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                int b = s.ReadByte();
                if (b < 0) throw new EndOfStreamException("trace ended early");
                v |= (uint)(b & 0x7f) << shift;
                if ((b & 0x80) == 0) return v;
            }
            throw new InvalidDataException("varint too long");
        }
    }
}
