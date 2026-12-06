using System;
using System.IO;
using System.Text;

namespace Basketball.Unity.Data
{
    // MessagePack 형식의 가장 기본 값만 쓰고 읽는다 (nil·bool·정수·실수·문자열·배열·맵). 사양: https://github.com/msgpack/msgpack/blob/master/spec.md
    // 어떤 자료를 어떤 순서로 쓰는지는 MsgPackMapper가 정한다
    public sealed class MsgPackWriter
    {
        private byte[] _buffer = new byte[64 * 1024];
        private int _length;

        public int Length => _length;

        public byte[] ToArray()
        {
            var bytes = new byte[_length];
            Buffer.BlockCopy(_buffer, 0, bytes, 0, _length);
            return bytes;
        }

        public void WriteTo(Stream stream) => stream.Write(_buffer, 0, _length);

        private void Ensure(int more)
        {
            if (_length + more <= _buffer.Length) return;
            int size = _buffer.Length * 2;
            while (size < _length + more) size *= 2;
            Array.Resize(ref _buffer, size);
        }

        public void WriteRaw(byte[] bytes)
        {
            Ensure(bytes.Length);
            Buffer.BlockCopy(bytes, 0, _buffer, _length, bytes.Length);
            _length += bytes.Length;
        }

        private void Byte(byte b)
        {
            Ensure(1);
            _buffer[_length++] = b;
        }

        private void BigEndian(ulong value, int bytes)
        {
            Ensure(bytes);
            for (int i = bytes - 1; i >= 0; i--) _buffer[_length++] = (byte)(value >> (i * 8));
        }

        public void WriteNil() => Byte(0xc0);

        public void WriteBool(bool value) => Byte(value ? (byte)0xc3 : (byte)0xc2);

        public void WriteInt(long value)
        {
            if (value >= 0)
            {
                WriteUInt((ulong)value);
                return;
            }
            if (value >= -32) Byte((byte)(sbyte)value);
            else if (value >= sbyte.MinValue) { Byte(0xd0); Byte((byte)(sbyte)value); }
            else if (value >= short.MinValue) { Byte(0xd1); BigEndian((ulong)(ushort)(short)value, 2); }
            else if (value >= int.MinValue) { Byte(0xd2); BigEndian((ulong)(uint)(int)value, 4); }
            else { Byte(0xd3); BigEndian((ulong)value, 8); }
        }

        public void WriteUInt(ulong value)
        {
            if (value <= 0x7f) Byte((byte)value);
            else if (value <= byte.MaxValue) { Byte(0xcc); Byte((byte)value); }
            else if (value <= ushort.MaxValue) { Byte(0xcd); BigEndian(value, 2); }
            else if (value <= uint.MaxValue) { Byte(0xce); BigEndian(value, 4); }
            else { Byte(0xcf); BigEndian(value, 8); }
        }

        public void WriteDouble(double value)
        {
            Byte(0xcb);
            BigEndian((ulong)BitConverter.DoubleToInt64Bits(value), 8);
        }

        public void WriteString(string value)
        {
            if (value == null)
            {
                WriteNil();
                return;
            }
            int count = Encoding.UTF8.GetByteCount(value);
            if (count <= 31) Byte((byte)(0xa0 | count));
            else if (count <= byte.MaxValue) { Byte(0xd9); Byte((byte)count); }
            else if (count <= ushort.MaxValue) { Byte(0xda); BigEndian((ulong)count, 2); }
            else { Byte(0xdb); BigEndian((ulong)count, 4); }
            Ensure(count);
            _length += Encoding.UTF8.GetBytes(value, 0, value.Length, _buffer, _length);
        }

        public void WriteArrayHeader(int count)
        {
            if (count <= 15) Byte((byte)(0x90 | count));
            else if (count <= ushort.MaxValue) { Byte(0xdc); BigEndian((ulong)count, 2); }
            else { Byte(0xdd); BigEndian((ulong)count, 4); }
        }

        public void WriteMapHeader(int count)
        {
            if (count <= 15) Byte((byte)(0x80 | count));
            else if (count <= ushort.MaxValue) { Byte(0xde); BigEndian((ulong)count, 2); }
            else { Byte(0xdf); BigEndian((ulong)count, 4); }
        }
    }

    public enum MsgPackKind
    {
        Nil,
        Bool,
        Int,
        UInt,
        Float,
        String,
        Array,
        Map,
        Other,
    }

    public sealed class MsgPackReader
    {
        private readonly byte[] _data;
        private int _pos;

        public MsgPackReader(byte[] data, int offset = 0)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _pos = offset;
        }

        public bool AtEnd => _pos >= _data.Length;

        private byte Next()
        {
            if (_pos >= _data.Length) throw new InvalidDataException("save data ends too early");
            return _data[_pos++];
        }

        private ulong BigEndian(int bytes)
        {
            if (_pos + bytes > _data.Length) throw new InvalidDataException("save data ends too early");
            ulong value = 0;
            for (int i = 0; i < bytes; i++) value = (value << 8) | _data[_pos++];
            return value;
        }

        public MsgPackKind Peek()
        {
            if (_pos >= _data.Length) throw new InvalidDataException("save data ends too early");
            byte b = _data[_pos];
            if (b <= 0x7f || (b >= 0xcc && b <= 0xcf)) return MsgPackKind.UInt;
            if (b >= 0xe0 || (b >= 0xd0 && b <= 0xd3)) return MsgPackKind.Int;
            if (b >= 0x80 && b <= 0x8f || b == 0xde || b == 0xdf) return MsgPackKind.Map;
            if (b >= 0x90 && b <= 0x9f || b == 0xdc || b == 0xdd) return MsgPackKind.Array;
            if (b >= 0xa0 && b <= 0xbf || b >= 0xd9 && b <= 0xdb) return MsgPackKind.String;
            if (b == 0xc0) return MsgPackKind.Nil;
            if (b == 0xc2 || b == 0xc3) return MsgPackKind.Bool;
            if (b == 0xca || b == 0xcb) return MsgPackKind.Float;
            return MsgPackKind.Other;
        }

        public bool TryReadNil()
        {
            if (_pos < _data.Length && _data[_pos] == 0xc0)
            {
                _pos++;
                return true;
            }
            return false;
        }

        public bool ReadBool()
        {
            byte b = Next();
            if (b == 0xc3) return true;
            if (b == 0xc2) return false;
            throw Unexpected(b, "bool");
        }

        public long ReadInt()
        {
            byte b = Next();
            if (b <= 0x7f) return b;
            if (b >= 0xe0) return (sbyte)b;
            switch (b)
            {
                case 0xcc: return (long)BigEndian(1);
                case 0xcd: return (long)BigEndian(2);
                case 0xce: return (long)BigEndian(4);
                case 0xcf: return (long)BigEndian(8);
                case 0xd0: return (sbyte)BigEndian(1);
                case 0xd1: return (short)BigEndian(2);
                case 0xd2: return (int)BigEndian(4);
                case 0xd3: return (long)BigEndian(8);
                default: throw Unexpected(b, "integer");
            }
        }

        public ulong ReadUInt()
        {
            byte b = _pos < _data.Length ? _data[_pos] : (byte)0;
            if (b == 0xcf)
            {
                _pos++;
                return BigEndian(8);
            }
            return (ulong)ReadInt();
        }

        public double ReadDouble()
        {
            byte b = _pos < _data.Length ? _data[_pos] : (byte)0;
            if (b == 0xcb)
            {
                _pos++;
                return BitConverter.Int64BitsToDouble((long)BigEndian(8));
            }
            if (b == 0xca)
            {
                _pos++;
                return BitConverter.ToSingle(BitConverter.GetBytes((int)BigEndian(4)), 0);
            }
            return ReadInt();
        }

        public string ReadString()
        {
            if (TryReadNil()) return null;
            byte b = Next();
            int count;
            if (b >= 0xa0 && b <= 0xbf) count = b & 0x1f;
            else if (b == 0xd9) count = (int)BigEndian(1);
            else if (b == 0xda) count = (int)BigEndian(2);
            else if (b == 0xdb) count = (int)BigEndian(4);
            else throw Unexpected(b, "string");
            if (_pos + count > _data.Length) throw new InvalidDataException("save data ends too early");
            string value = Encoding.UTF8.GetString(_data, _pos, count);
            _pos += count;
            return value;
        }

        public int ReadArrayHeader()
        {
            byte b = Next();
            if (b >= 0x90 && b <= 0x9f) return b & 0x0f;
            if (b == 0xdc) return (int)BigEndian(2);
            if (b == 0xdd) return (int)BigEndian(4);
            throw Unexpected(b, "array");
        }

        public int ReadMapHeader()
        {
            byte b = Next();
            if (b >= 0x80 && b <= 0x8f) return b & 0x0f;
            if (b == 0xde) return (int)BigEndian(2);
            if (b == 0xdf) return (int)BigEndian(4);
            throw Unexpected(b, "map");
        }

        // 모르는 값(지금 모델에 없는 옛 항목)을 통째로 건너뛴다
        public void Skip()
        {
            switch (Peek())
            {
                case MsgPackKind.Nil:
                case MsgPackKind.Bool:
                    _pos++;
                    return;
                case MsgPackKind.Int:
                case MsgPackKind.UInt:
                    ReadInt();
                    return;
                case MsgPackKind.Float:
                    ReadDouble();
                    return;
                case MsgPackKind.String:
                    ReadString();
                    return;
                case MsgPackKind.Array:
                    for (int i = ReadArrayHeader(); i > 0; i--) Skip();
                    return;
                case MsgPackKind.Map:
                    for (int i = ReadMapHeader(); i > 0; i--)
                    {
                        Skip();
                        Skip();
                    }
                    return;
                default:
                    throw Unexpected(_data[_pos], "value");
            }
        }

        private InvalidDataException Unexpected(byte b, string wanted) =>
            new InvalidDataException($"save data has 0x{b:x2} where a {wanted} was expected (at byte {_pos})");
    }
}
