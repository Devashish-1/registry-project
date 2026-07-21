using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Registry.Parser;

public class DirtyPage
{
    public uint HiveOffset { get; set; }
    public uint Size { get; set; }
    public byte[] Data { get; set; } = Array.Empty<byte>();
}

public class LogBlock
{
    public ulong Lsn { get; set; }
    public List<DirtyPage> Pages { get; set; } = new();
}

public class TransactionLog
{
    public string LogFilePath { get; }
    public List<LogBlock> Blocks { get; } = new();

    public TransactionLog(string logFilePath)
    {
        LogFilePath = logFilePath;
        ParseLog();
    }

    private void ParseLog()
    {
        if (!File.Exists(LogFilePath))
            return;

        byte[] logBytes = File.ReadAllBytes(LogFilePath);
        if (logBytes.Length < 40)
            return;

        // Linear scan for "HvLE" signature (0x454C7648)
        int offset = 0;
        while (offset + 24 <= logBytes.Length)
        {
            uint sig = BitConverter.ToUInt32(logBytes, offset);
            if (sig == 0x454C7648) // 'H','v','L','E'
            {
                uint blockSize = BitConverter.ToUInt32(logBytes, offset + 4);
                ulong lsn = BitConverter.ToUInt64(logBytes, offset + 8);
                uint pageCount = BitConverter.ToUInt32(logBytes, offset + 16);

                if (blockSize == 0 || offset + blockSize > logBytes.Length)
                {
                    offset += 4; // Corrupt size, skip signature and continue scanning
                    continue;
                }

                var block = new LogBlock { Lsn = lsn };
                int descOffset = offset + 24; // Start of descriptors

                if (descOffset + (pageCount * 8) <= logBytes.Length)
                {
                    // Read descriptors
                    var descriptors = new List<(uint hiveOffset, uint pageSize)>();
                    for (uint i = 0; i < pageCount; i++)
                    {
                        uint hOffset = BitConverter.ToUInt32(logBytes, descOffset + (int)(i * 8));
                        uint pSize = BitConverter.ToUInt32(logBytes, descOffset + (int)(i * 8) + 4);
                        descriptors.Add((hOffset, pSize));
                    }

                    // Read page data
                    int pageDataOffset = descOffset + (int)(pageCount * 8);
                    foreach (var desc in descriptors)
                    {
                        if (pageDataOffset + desc.pageSize <= logBytes.Length)
                        {
                            byte[] pageBytes = new byte[desc.pageSize];
                            Buffer.BlockCopy(logBytes, pageDataOffset, pageBytes, 0, (int)desc.pageSize);
                            
                            block.Pages.Add(new DirtyPage
                            {
                                HiveOffset = desc.hiveOffset,
                                Size = desc.pageSize,
                                Data = pageBytes
                            });

                            pageDataOffset += (int)desc.pageSize;
                        }
                    }

                    Blocks.Add(block);
                }

                offset += (int)blockSize;
            }
            else
            {
                offset += 4; // Align search
            }
        }

        // Sort blocks by LSN to apply them chronologically
        Blocks.Sort((a, b) => a.Lsn.CompareTo(b.Lsn));
    }

    public void Apply(HiveFile baseHive)
    {
        foreach (var block in Blocks)
        {
            foreach (var page in block.Pages)
            {
                baseHive.PatchBytes(page.HiveOffset, page.Data);
            }
        }
    }
}
