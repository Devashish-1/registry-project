using System;
using System.IO;
using System.Text;

namespace Registry.Parser;

/// <summary>
/// Represents a raw Windows Registry Hive file in memory for forensic analysis.
/// </summary>
public class HiveFile
{
    public string FilePath { get; }
    public byte[] Data { get; private set; }
    public HiveHeader Header { get; private set; }

    public HiveFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Hive file not found at {filePath}");

        FilePath = filePath;
        Data = File.ReadAllBytes(filePath);

        ParseHeader();
    }

    public HiveFile(string filePath, byte[] data)
    {
        FilePath = filePath;
        Data = data;
        ParseHeader();
    }

    private void ParseHeader()
    {
        if (Data.Length < 4096)
            throw new InvalidDataException("File is too small to be a valid Registry Hive.");

        uint signature = ReadUInt32(0);
        if (signature != 0x66676572) // 'r', 'e', 'g', 'f'
        {
            throw new InvalidDataException("Invalid Registry Hive Signature.");
        }

        Header = new HiveHeader
        {
            Signature = signature,
            PrimarySequenceNumber = ReadUInt32(4),
            SecondarySequenceNumber = ReadUInt32(8),
            LastWritten = DateTime.FromFileTimeUtc(ReadInt64(12)),
            RootCellOffset = ReadUInt32(36),
            Length = ReadUInt32(40)
        };
    }

    public byte ReadByte(long offset)
    {
        return Data[offset];
    }

    public ushort ReadUInt16(long offset)
    {
        return BitConverter.ToUInt16(Data, (int)offset);
    }

    public short ReadInt16(long offset)
    {
        return BitConverter.ToInt16(Data, (int)offset);
    }

    public uint ReadUInt32(long offset)
    {
        return BitConverter.ToUInt32(Data, (int)offset);
    }

    public int ReadInt32(long offset)
    {
        return BitConverter.ToInt32(Data, (int)offset);
    }

    public ulong ReadUInt64(long offset)
    {
        return BitConverter.ToUInt64(Data, (int)offset);
    }

    public long ReadInt64(long offset)
    {
        return BitConverter.ToInt64(Data, (int)offset);
    }

    public byte[] ReadBytes(long offset, int count)
    {
        byte[] buffer = new byte[count];
        Buffer.BlockCopy(Data, (int)offset, buffer, 0, count);
        return buffer;
    }

    public string ReadString(long offset, int length, bool utf16)
    {
        if (utf16)
        {
            return Encoding.Unicode.GetString(Data, (int)offset, length);
        }
        else
        {
            // ASCII or extended ASCII
            return Encoding.ASCII.GetString(Data, (int)offset, length);
        }
    }

    public void PatchBytes(long offset, byte[] bytes)
    {
        if (offset + bytes.Length > Data.Length)
        {
            // Expand file data if log page extends past original file size
            byte[] newData = new byte[offset + bytes.Length];
            Buffer.BlockCopy(Data, 0, newData, 0, Data.Length);
            Data = newData;
        }
        Buffer.BlockCopy(bytes, 0, Data, (int)offset, bytes.Length);
        ParseHeader(); // Re-parse header in case sequence number or size updated
    }
}

public class HiveHeader
{
    public uint Signature { get; set; }
    public uint PrimarySequenceNumber { get; set; }
    public uint SecondarySequenceNumber { get; set; }
    public DateTime LastWritten { get; set; }
    public uint RootCellOffset { get; set; }
    public uint Length { get; set; }
}

