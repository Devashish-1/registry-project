using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Registry.Core.Models;

namespace Registry.Parser;

public class ParsedHive
{
    public HiveHeader Header { get; set; } = new();
    public List<RegistryKey> Keys { get; set; } = new();
    public List<RegistryValue> Values { get; set; } = new();
    public Dictionary<Guid, List<RegistryValue>> KeyValuesMap { get; set; } = new();
}

public class RegistryParser
{
    private readonly HiveFile _hiveFile;
    private readonly Dictionary<uint, Guid> _offsetToGuidMap = new();
    private readonly ParsedHive _parsedHive = new();
    private readonly HashSet<uint> _visitedOffsets = new();

    public RegistryParser(HiveFile hiveFile)
    {
        _hiveFile = hiveFile;
    }

    public ParsedHive Parse()
    {
        _parsedHive.Header = _hiveFile.Header;

        // 1. Recursive parsing from the Root Cell
        if (_hiveFile.Header.RootCellOffset != 0 && _hiveFile.Header.RootCellOffset != 0xFFFFFFFF)
        {
            ParseKeyRecursive(_hiveFile.Header.RootCellOffset, null, "");
        }

        // 2. Linear scan of the entire file to find unallocated (deleted) or orphaned cells
        LinearScanForDeleted();

        return _parsedHive;
    }

    private void ParseKeyRecursive(uint relativeOffset, Guid? parentId, string parentPath)
    {
        if (_visitedOffsets.Contains(relativeOffset))
            return;
        _visitedOffsets.Add(relativeOffset);

        long absOffset = 0x1000 + relativeOffset;
        if (absOffset + 4 > _hiveFile.Data.Length)
            return;

        int cellSize = _hiveFile.ReadInt32(absOffset);
        int absCellSize = Math.Abs(cellSize);
        if (absCellSize < 4 || absOffset + absCellSize > _hiveFile.Data.Length)
            return;

        ushort signature = _hiveFile.ReadUInt16(absOffset + 4);
        if (signature != 0x6B6E) // "nk"
            return;

        // NK offset structure
        ushort flags = _hiveFile.ReadUInt16(absOffset + 6);
        long lastWriteFiletime = _hiveFile.ReadInt64(absOffset + 8);
        uint parentOffset = _hiveFile.ReadUInt32(absOffset + 20);
        uint subkeysCount = _hiveFile.ReadUInt32(absOffset + 24);
        uint subkeysListOffset = _hiveFile.ReadUInt32(absOffset + 32);
        uint valuesCount = _hiveFile.ReadUInt32(absOffset + 40);
        uint valuesListOffset = _hiveFile.ReadUInt32(absOffset + 44);
        ushort nameLength = _hiveFile.ReadUInt16(absOffset + 76);
        
        // Read name
        string name;
        bool isCompressed = (flags & 0x0020) != 0;
        if (isCompressed)
        {
            name = _hiveFile.ReadString(absOffset + 4 + 76, nameLength, false);
        }
        else
        {
            name = _hiveFile.ReadString(absOffset + 4 + 76, nameLength, true);
        }

        string currentPath = string.IsNullOrEmpty(parentPath) ? name : $"{parentPath}\\{name}";
        Guid keyId = Guid.NewGuid();
        _offsetToGuidMap[relativeOffset] = keyId;

        DateTime? lastWriteTime = null;
        if (lastWriteFiletime > 0)
        {
            try { lastWriteTime = DateTime.FromFileTimeUtc(lastWriteFiletime); } catch { }
        }

        var registryKey = new RegistryKey
        {
            Id = keyId,
            EvidenceId = Guid.Empty, // Set by CaseManager
            Offset = relativeOffset,
            Name = name,
            Path = currentPath,
            LastWriteTime = lastWriteTime,
            SubKeyCount = (int)subkeysCount,
            ValueCount = (int)valuesCount,
            IsDeleted = false,
            ParentId = parentId
        };

        _parsedHive.Keys.Add(registryKey);

        // Parse values
        if (valuesCount > 0 && valuesListOffset != 0xFFFFFFFF)
        {
            ParseValues(valuesListOffset, valuesCount, keyId, false);
        }

        // Parse subkeys
        if (subkeysCount > 0 && subkeysListOffset != 0xFFFFFFFF)
        {
            ParseSubkeyIndex(subkeysListOffset, keyId, currentPath);
        }
    }

    private void ParseValues(uint relativeListOffset, uint count, Guid keyId, bool isDeletedKey)
    {
        long absOffset = 0x1000 + relativeListOffset;
        if (absOffset + 4 > _hiveFile.Data.Length)
            return;

        int listCellSize = _hiveFile.ReadInt32(absOffset);
        long listDataOffset = absOffset + 4;

        List<RegistryValue> values = new();

        for (int i = 0; i < count; i++)
        {
            long valOffsetPos = listDataOffset + (i * 4);
            if (valOffsetPos + 4 > _hiveFile.Data.Length)
                break;

            uint valRelativeOffset = _hiveFile.ReadUInt32(valOffsetPos);
            if (valRelativeOffset == 0xFFFFFFFF)
                continue;

            long valAbsOffset = 0x1000 + valRelativeOffset;
            if (valAbsOffset + 4 > _hiveFile.Data.Length)
                continue;

            int valCellSize = _hiveFile.ReadInt32(valAbsOffset);
            int absValCellSize = Math.Abs(valCellSize);
            if (absValCellSize < 4 || valAbsOffset + absValCellSize > _hiveFile.Data.Length)
                continue;

            ushort sig = _hiveFile.ReadUInt16(valAbsOffset + 4);
            if (sig != 0x6B76) // "vk"
                continue;

            // VK fields
            ushort nameLen = _hiveFile.ReadUInt16(valAbsOffset + 6);
            uint dataLen = _hiveFile.ReadUInt32(valAbsOffset + 8);
            uint dataOffset = _hiveFile.ReadUInt32(valAbsOffset + 12);
            uint dataType = _hiveFile.ReadUInt32(valAbsOffset + 16);
            ushort flags = _hiveFile.ReadUInt16(valAbsOffset + 20);

            string valueName = "";
            if (nameLen > 0)
            {
                bool isNameCompressed = (flags & 0x0001) != 0;
                valueName = _hiveFile.ReadString(valAbsOffset + 4 + 20, nameLen, !isNameCompressed);
            }
            else
            {
                valueName = "(Default)";
            }

            // Parse data bytes
            byte[] dataBytes;
            bool isInline = (dataLen & 0x80000000) != 0;
            int actualDataLen = (int)(dataLen & 0x7FFFFFFF);

            if (isInline)
            {
                byte[] inlineBytes = BitConverter.GetBytes(dataOffset);
                dataBytes = new byte[Math.Min(actualDataLen, 4)];
                Buffer.BlockCopy(inlineBytes, 0, dataBytes, 0, dataBytes.Length);
            }
            else if (dataOffset != 0xFFFFFFFF && actualDataLen > 0)
            {
                long dataAbsOffset = 0x1000 + dataOffset;
                if (dataAbsOffset + 4 + actualDataLen <= _hiveFile.Data.Length)
                {
                    dataBytes = _hiveFile.ReadBytes(dataAbsOffset + 4, actualDataLen);
                }
                else
                {
                    dataBytes = Array.Empty<byte>();
                }
            }
            else
            {
                dataBytes = Array.Empty<byte>();
            }

            string dataString = GetValueDataAsString(dataType, dataBytes);

            var regValue = new RegistryValue
            {
                Id = Guid.NewGuid(),
                KeyId = keyId,
                Name = valueName,
                Type = (RegistryValueType)dataType,
                Data = dataBytes,
                IsDeleted = isDeletedKey,
                Offset = valRelativeOffset,
                DataAsString = dataString
            };

            _parsedHive.Values.Add(regValue);
            values.Add(regValue);
        }

        _parsedHive.KeyValuesMap[keyId] = values;
    }

    private void ParseSubkeyIndex(uint relativeListOffset, Guid parentId, string parentPath)
    {
        long absOffset = 0x1000 + relativeListOffset;
        if (absOffset + 6 > _hiveFile.Data.Length)
            return;

        int cellSize = _hiveFile.ReadInt32(absOffset);
        ushort sig = _hiveFile.ReadUInt16(absOffset + 4);
        ushort count = _hiveFile.ReadUInt16(absOffset + 6);

        long elementStart = absOffset + 8;

        if (sig == 0x666C || sig == 0x686C) // "lf" or "lh"
        {
            // Elements: 4 bytes child offset, 4 bytes name hash/check
            for (int i = 0; i < count; i++)
            {
                long itemPos = elementStart + (i * 8);
                if (itemPos + 4 > _hiveFile.Data.Length)
                    break;

                uint childOffset = _hiveFile.ReadUInt32(itemPos);
                if (childOffset != 0xFFFFFFFF)
                {
                    ParseKeyRecursive(childOffset, parentId, parentPath);
                }
            }
        }
        else if (sig == 0x696C) // "li"
        {
            // Elements: 4 bytes child offset
            for (int i = 0; i < count; i++)
            {
                long itemPos = elementStart + (i * 4);
                if (itemPos + 4 > _hiveFile.Data.Length)
                    break;

                uint childOffset = _hiveFile.ReadUInt32(itemPos);
                if (childOffset != 0xFFFFFFFF)
                {
                    ParseKeyRecursive(childOffset, parentId, parentPath);
                }
            }
        }
        else if (sig == 0x6972) // "ri" (Root Index of other index lists)
        {
            // Elements: 4 bytes sublist offset
            for (int i = 0; i < count; i++)
            {
                long itemPos = elementStart + (i * 4);
                if (itemPos + 4 > _hiveFile.Data.Length)
                    break;

                uint sublistOffset = _hiveFile.ReadUInt32(itemPos);
                if (sublistOffset != 0xFFFFFFFF)
                {
                    ParseSubkeyIndex(sublistOffset, parentId, parentPath);
                }
            }
        }
    }

    private void LinearScanForDeleted()
    {
        // Linear scan starting from 0x1000 through all HBIN blocks
        long fileOffset = 0x1000;
        long fileLength = _hiveFile.Data.Length;

        while (fileOffset + 8 <= fileLength)
        {
            uint binSig = _hiveFile.ReadUInt32(fileOffset);
            if (binSig != 0x6E696268) // "hbin"
            {
                // If not aligned or not "hbin", scan byte-by-byte or jump to next 4096-aligned boundary
                fileOffset = (fileOffset + 0x1000) & ~0xFFF;
                continue;
            }

            uint binSize = _hiveFile.ReadUInt32(fileOffset + 8);
            if (binSize == 0 || fileOffset + binSize > fileLength)
            {
                break;
            }

            long binEnd = fileOffset + binSize;
            long cellOffset = fileOffset + 32; // Skip hbin header (32 bytes)

            while (cellOffset + 4 < binEnd)
            {
                int cellSize = _hiveFile.ReadInt32(cellOffset);
                int absCellSize = Math.Abs(cellSize);
                if (absCellSize < 4 || cellOffset + absCellSize > binEnd)
                {
                    // Invalid cell size, break to next hbin
                    break;
                }

                uint relOffset = (uint)(cellOffset - 0x1000);

                // Check if we haven't visited this cell recursively (meaning it's deleted or orphaned)
                if (!_visitedOffsets.Contains(relOffset))
                {
                    ushort sig = _hiveFile.ReadUInt16(cellOffset + 4);
                    if (sig == 0x6B6E) // "nk" -> Key cell
                    {
                        ParseDeletedKey(relOffset, cellOffset, cellSize > 0);
                    }
                }

                cellOffset += absCellSize;
            }

            fileOffset = binEnd;
        }
    }

    private void ParseDeletedKey(uint relativeOffset, long absOffset, bool isUnallocated)
    {
        if (absOffset + 78 > _hiveFile.Data.Length)
            return;

        ushort flags = _hiveFile.ReadUInt16(absOffset + 6);
        long lastWriteFiletime = _hiveFile.ReadInt64(absOffset + 8);
        uint valuesCount = _hiveFile.ReadUInt32(absOffset + 40);
        uint valuesListOffset = _hiveFile.ReadUInt32(absOffset + 44);
        ushort nameLength = _hiveFile.ReadUInt16(absOffset + 76);

        if (absOffset + 76 + nameLength > _hiveFile.Data.Length)
            return;

        string name;
        bool isCompressed = (flags & 0x0020) != 0;
        if (isCompressed)
        {
            name = _hiveFile.ReadString(absOffset + 4 + 76, nameLength, false);
        }
        else
        {
            name = _hiveFile.ReadString(absOffset + 4 + 76, nameLength, true);
        }

        // Tag deleted keys with a special path or folder
        string currentPath = $"[Deleted]\\{name}";
        Guid keyId = Guid.NewGuid();

        DateTime? lastWriteTime = null;
        if (lastWriteFiletime > 0)
        {
            try { lastWriteTime = DateTime.FromFileTimeUtc(lastWriteFiletime); } catch { }
        }

        var registryKey = new RegistryKey
        {
            Id = keyId,
            EvidenceId = Guid.Empty,
            Offset = relativeOffset,
            Name = name,
            Path = currentPath,
            LastWriteTime = lastWriteTime,
            SubKeyCount = 0,
            ValueCount = (int)valuesCount,
            IsDeleted = true,
            ParentId = null
        };

        _parsedHive.Keys.Add(registryKey);

        // Parse any associated values if the value list offset is valid
        if (valuesCount > 0 && valuesListOffset != 0xFFFFFFFF && valuesListOffset < _hiveFile.Data.Length)
        {
            ParseValues(valuesListOffset, valuesCount, keyId, true);
        }
    }

    public static string GetValueDataAsString(uint type, byte[] data)
    {
        if (data == null || data.Length == 0)
            return string.Empty;

        try
        {
            switch ((RegistryValueType)type)
            {
                case RegistryValueType.REG_SZ:
                case RegistryValueType.REG_EXPAND_SZ:
                case RegistryValueType.REG_LINK:
                    // Remove trailing null char if exists
                    string s = Encoding.Unicode.GetString(data);
                    return s.TrimEnd('\0');

                case RegistryValueType.REG_DWORD:
                    if (data.Length >= 4)
                        return BitConverter.ToUInt32(data, 0).ToString();
                    break;

                case RegistryValueType.REG_DWORD_BIG_ENDIAN:
                    if (data.Length >= 4)
                    {
                        byte[] copy = (byte[])data.Clone();
                        Array.Reverse(copy);
                        return BitConverter.ToUInt32(copy, 0).ToString();
                    }
                    break;

                case RegistryValueType.REG_QWORD:
                    if (data.Length >= 8)
                        return BitConverter.ToUInt64(data, 0).ToString();
                    break;

                case RegistryValueType.REG_MULTI_SZ:
                    string ms = Encoding.Unicode.GetString(data);
                    string[] parts = ms.Split('\0', StringSplitOptions.RemoveEmptyEntries);
                    return string.Join(" | ", parts);

                case RegistryValueType.REG_BINARY:
                    if (data.Length <= 16)
                    {
                        return BitConverter.ToString(data).Replace("-", " ");
                    }
                    else
                    {
                        return BitConverter.ToString(data, 0, 16).Replace("-", " ") + " ... (" + data.Length + " bytes)";
                    }

                default:
                    return $"[Binary Data, Size: {data.Length} bytes]";
            }
        }
        catch
        {
            return $"[Parsing Error, Size: {data.Length} bytes]";
        }

        return string.Empty;
    }
}
