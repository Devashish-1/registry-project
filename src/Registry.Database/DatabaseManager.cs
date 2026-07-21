using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Dapper;
using Registry.Core.Models;

namespace Registry.Database;

public class DatabaseManager
{
    private readonly string _connectionString;

    public DatabaseManager(string dbPath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public async Task InitializeAsync()
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        // Enable Write-Ahead Logging for better concurrency and performance
        await connection.ExecuteAsync("PRAGMA journal_mode = WAL;");
        await connection.ExecuteAsync("PRAGMA synchronous = NORMAL;");

        // Cases Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Cases (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Investigator TEXT,
                Description TEXT,
                CreatedAt TEXT NOT NULL,
                ModifiedAt TEXT NOT NULL,
                Tags TEXT
            );
        ");

        // Evidence Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Evidence (
                Id TEXT PRIMARY KEY,
                CaseId TEXT NOT NULL,
                FilePath TEXT NOT NULL,
                FileName TEXT NOT NULL,
                HiveType INTEGER NOT NULL,
                SHA256 TEXT,
                ImportedAt TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                OwnerSid TEXT,
                MachineName TEXT,
                FOREIGN KEY(CaseId) REFERENCES Cases(Id)
            );
        ");

        // Registry Keys Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS RegistryKeys (
                Id TEXT PRIMARY KEY,
                EvidenceId TEXT NOT NULL,
                ParentId TEXT,
                Offset INTEGER NOT NULL,
                Name TEXT NOT NULL,
                Path TEXT NOT NULL,
                LastWriteTime TEXT,
                SubKeyCount INTEGER NOT NULL,
                ValueCount INTEGER NOT NULL,
                IsDeleted INTEGER NOT NULL,
                FOREIGN KEY(EvidenceId) REFERENCES Evidence(Id)
            );
            CREATE INDEX IF NOT EXISTS IDX_RegistryKeys_Path ON RegistryKeys(Path);
            CREATE INDEX IF NOT EXISTS IDX_RegistryKeys_EvidenceId ON RegistryKeys(EvidenceId);
            CREATE INDEX IF NOT EXISTS IDX_RegistryKeys_ParentId ON RegistryKeys(ParentId);
        ");

        // Registry Values Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS RegistryValues (
                Id TEXT PRIMARY KEY,
                KeyId TEXT NOT NULL,
                Name TEXT NOT NULL,
                Type INTEGER NOT NULL,
                Data BLOB,
                IsDeleted INTEGER NOT NULL,
                Offset INTEGER NOT NULL,
                DataAsString TEXT,
                FOREIGN KEY(KeyId) REFERENCES RegistryKeys(Id)
            );
            CREATE INDEX IF NOT EXISTS IDX_RegistryValues_KeyId ON RegistryValues(KeyId);
        ");

        // FTS5 Virtual Table for Search Engine
        await connection.ExecuteAsync(@"
            CREATE VIRTUAL TABLE IF NOT EXISTS RegistryValuesSearch 
            USING fts5(ValueId UNINDEXED, Path, Name, DataAsString, tokenize='trigram');
        ");

        // Timeline Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Timeline (
                Id TEXT PRIMARY KEY,
                CaseId TEXT NOT NULL,
                Timestamp TEXT NOT NULL,
                Type TEXT NOT NULL,
                Source TEXT NOT NULL,
                Description TEXT NOT NULL,
                Path TEXT,
                Metadata TEXT,
                FOREIGN KEY(CaseId) REFERENCES Cases(Id)
            );
            CREATE INDEX IF NOT EXISTS IDX_Timeline_CaseId ON Timeline(CaseId);
            CREATE INDEX IF NOT EXISTS IDX_Timeline_Timestamp ON Timeline(Timestamp);
        ");

        // Bookmarks Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Bookmarks (
                Id TEXT PRIMARY KEY,
                CaseId TEXT NOT NULL,
                Name TEXT NOT NULL,
                Description TEXT,
                Category TEXT,
                Tags TEXT,
                Path TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY(CaseId) REFERENCES Cases(Id)
            );
            CREATE INDEX IF NOT EXISTS IDX_Bookmarks_CaseId ON Bookmarks(CaseId);
        ");

        // Findings Table
        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Findings (
                Id TEXT PRIMARY KEY,
                CaseId TEXT NOT NULL,
                Title TEXT NOT NULL,
                Description TEXT,
                Evidence TEXT,
                RegistryPath TEXT,
                HiveType TEXT,
                Timestamp TEXT,
                Severity TEXT,
                Ioc TEXT,
                MitreAttack TEXT,
                Notes TEXT,
                FOREIGN KEY(CaseId) REFERENCES Cases(Id)
            );
            CREATE INDEX IF NOT EXISTS IDX_Findings_CaseId ON Findings(CaseId);
        ");
    }

    public async Task InsertTimelineEventAsync(dynamic ev)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        await connection.ExecuteAsync(@"
            INSERT INTO Timeline (Id, CaseId, Timestamp, Type, Source, Description, Path, Metadata)
            VALUES (@Id, @CaseId, @Timestamp, @Type, @Source, @Description, @Path, @Metadata)
        ", new {
            Id = Guid.NewGuid().ToString(),
            CaseId = ev.CaseId.ToString(),
            Timestamp = ev.Timestamp.ToString("o"),
            Type = (string)ev.Type,
            Source = (string)ev.Source,
            Description = (string)ev.Description,
            Path = (string)ev.Path,
            Metadata = (string)ev.Metadata
        });
    }

    public async Task<List<dynamic>> GetTimelineAsync(Guid caseId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM Timeline WHERE CaseId = @CaseId ORDER BY Timestamp ASC",
            new { CaseId = caseId.ToString() });
        return records.ToList();
    }

    public async Task InsertBookmarkAsync(dynamic b)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        await connection.ExecuteAsync(@"
            INSERT INTO Bookmarks (Id, CaseId, Name, Description, Category, Tags, Path, CreatedAt)
            VALUES (@Id, @CaseId, @Name, @Description, @Category, @Tags, @Path, @CreatedAt)
        ", new {
            Id = Guid.NewGuid().ToString(),
            CaseId = b.CaseId.ToString(),
            Name = (string)b.Name,
            Description = (string)b.Description,
            Category = (string)b.Category,
            Tags = (string)b.Tags,
            Path = (string)b.Path,
            CreatedAt = DateTime.UtcNow.ToString("o")
        });
    }

    public async Task<List<dynamic>> GetBookmarksAsync(Guid caseId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM Bookmarks WHERE CaseId = @CaseId ORDER BY CreatedAt DESC",
            new { CaseId = caseId.ToString() });
        return records.ToList();
    }

    public async Task InsertFindingAsync(dynamic f)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        await connection.ExecuteAsync(@"
            INSERT INTO Findings (Id, CaseId, Title, Description, Evidence, RegistryPath, HiveType, Timestamp, Severity, Ioc, MitreAttack, Notes)
            VALUES (@Id, @CaseId, @Title, @Description, @Evidence, @RegistryPath, @HiveType, @Timestamp, @Severity, @Ioc, @MitreAttack, @Notes)
        ", new {
            Id = Guid.NewGuid().ToString(),
            CaseId = f.CaseId.ToString(),
            Title = (string)f.Title,
            Description = (string)f.Description,
            Evidence = (string)f.Evidence,
            RegistryPath = (string)f.RegistryPath,
            HiveType = (string)f.HiveType,
            Timestamp = (string)f.Timestamp,
            Severity = (string)f.Severity,
            Ioc = (string)f.Ioc,
            MitreAttack = (string)f.MitreAttack,
            Notes = (string)f.Notes
        });
    }

    public async Task<List<dynamic>> GetFindingsAsync(Guid caseId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM Findings WHERE CaseId = @CaseId",
            new { CaseId = caseId.ToString() });
        return records.ToList();
    }

    public SqliteConnection GetConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    public async Task InsertRegistryKeysAndValuesAsync(Guid evidenceId, List<RegistryKey> keys, List<RegistryValue> values)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        try
        {
            // Insert Keys in Batches for performance
            var keyQuery = @"
                INSERT INTO RegistryKeys (Id, EvidenceId, ParentId, Offset, Name, Path, LastWriteTime, SubKeyCount, ValueCount, IsDeleted)
                VALUES (@Id, @EvidenceId, @ParentId, @Offset, @Name, @Path, @LastWriteTime, @SubKeyCount, @ValueCount, @IsDeleted)
            ";

            var keyRecords = keys.Select(k => new {
                Id = k.Id.ToString(),
                EvidenceId = evidenceId.ToString(),
                ParentId = k.ParentId?.ToString(),
                k.Offset,
                k.Name,
                k.Path,
                LastWriteTime = k.LastWriteTime?.ToString("o"),
                k.SubKeyCount,
                k.ValueCount,
                IsDeleted = k.IsDeleted ? 1 : 0
            }).ToList();

            await connection.ExecuteAsync(keyQuery, keyRecords, transaction);

            // Insert Values in Batches
            var valQuery = @"
                INSERT INTO RegistryValues (Id, KeyId, Name, Type, Data, IsDeleted, Offset, DataAsString)
                VALUES (@Id, @KeyId, @Name, @Type, @Data, @IsDeleted, @Offset, @DataAsString)
            ";

            var valRecords = values.Select(v => new {
                Id = v.Id.ToString(),
                KeyId = v.KeyId.ToString(),
                v.Name,
                Type = (int)v.Type,
                v.Data,
                IsDeleted = v.IsDeleted ? 1 : 0,
                v.Offset,
                v.DataAsString
            }).ToList();

            await connection.ExecuteAsync(valQuery, valRecords, transaction);

            // Populate FTS5 Index in Batches
            var searchIndexQuery = @"
                INSERT INTO RegistryValuesSearch (ValueId, Path, Name, DataAsString)
                VALUES (@ValueId, @Path, @Name, @DataAsString)
            ";

            var keyPathMap = keys.ToDictionary(k => k.Id, k => k.Path);
            var searchRecords = values.Select(v => new {
                ValueId = v.Id.ToString(),
                Path = keyPathMap.TryGetValue(v.KeyId, out var path) ? path : "",
                v.Name,
                v.DataAsString
            }).ToList();

            await connection.ExecuteAsync(searchIndexQuery, searchRecords, transaction);

            await transaction.CommitAsync();
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<List<RegistryKey>> GetRootKeysAsync(Guid evidenceId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM RegistryKeys WHERE EvidenceId = @EvidenceId AND ParentId IS NULL AND IsDeleted = 0 ORDER BY Name ASC",
            new { EvidenceId = evidenceId.ToString() });

        return records.Select(MapKeyRecord).ToList();
    }

    public async Task<List<RegistryKey>> GetSubKeysAsync(Guid parentId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM RegistryKeys WHERE ParentId = @ParentId AND IsDeleted = 0 ORDER BY Name ASC",
            new { ParentId = parentId.ToString() });

        return records.Select(MapKeyRecord).ToList();
    }

    public async Task<List<RegistryKey>> GetDeletedKeysAsync(Guid evidenceId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM RegistryKeys WHERE EvidenceId = @EvidenceId AND IsDeleted = 1 ORDER BY Path ASC",
            new { EvidenceId = evidenceId.ToString() });

        return records.Select(MapKeyRecord).ToList();
    }

    public async Task<List<RegistryValue>> GetValuesAsync(Guid keyId)
    {
        using var connection = GetConnection();
        await connection.OpenAsync();
        var records = await connection.QueryAsync<dynamic>(
            "SELECT * FROM RegistryValues WHERE KeyId = @KeyId ORDER BY Name ASC",
            new { KeyId = keyId.ToString() });

        return records.Select(MapValueRecord).ToList();
    }

    private RegistryKey MapKeyRecord(dynamic r)
    {
        return new RegistryKey
        {
            Id = Guid.Parse((string)r.Id),
            EvidenceId = Guid.Parse((string)r.EvidenceId),
            Offset = (long)r.Offset,
            Name = r.Name,
            Path = r.Path,
            LastWriteTime = string.IsNullOrEmpty((string)r.LastWriteTime) ? null : DateTime.Parse((string)r.LastWriteTime),
            SubKeyCount = (int)(long)r.SubKeyCount,
            ValueCount = (int)(long)r.ValueCount,
            IsDeleted = (long)r.IsDeleted != 0,
            ParentId = string.IsNullOrEmpty((string)r.ParentId) ? null : Guid.Parse((string)r.ParentId)
        };
    }

    private RegistryValue MapValueRecord(dynamic r)
    {
        return new RegistryValue
        {
            Id = Guid.Parse((string)r.Id),
            KeyId = Guid.Parse((string)r.KeyId),
            Name = r.Name,
            Type = (RegistryValueType)(long)r.Type,
            Data = (byte[])r.Data,
            IsDeleted = (long)r.IsDeleted != 0,
            Offset = (long)r.Offset,
            DataAsString = r.DataAsString
        };
    }
}
