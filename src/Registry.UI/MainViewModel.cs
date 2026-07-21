using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Registry.Analysis;
using Registry.CaseManager;
using Registry.Core.Models;
using Registry.Database;
using Registry.IOC;
using Registry.Reporting;
using Registry.Search;
using Registry.Timeline;

namespace Registry.UI;

public partial class MainViewModel : ObservableObject
{
    private readonly DatabaseManager _dbManager;
    private readonly CaseService _caseService;
    private readonly SearchService _searchService;
    private readonly TimelineService _timelineService;
    private readonly IocExtractor _iocExtractor;
    private readonly DiffEngine _diffEngine;
    private readonly ArtifactParser _artifactParser;

    [ObservableProperty]
    private Case? currentCase;

    [ObservableProperty]
    private string caseNameInput = "New Investigation";

    [ObservableProperty]
    private string investigatorInput = "DFIR Analyst";

    [ObservableProperty]
    private string caseDescriptionInput = "Registry Forensics Investigation";

    [ObservableProperty]
    private string importFilePath = "";

    [ObservableProperty]
    private string importLogsPathsInput = ""; // comma-separated log paths

    [ObservableProperty]
    private Evidence? selectedEvidence;

    [ObservableProperty]
    private RegistryTreeItem? selectedKey;

    [ObservableProperty]
    private ObservableCollection<RegistryValue> currentValues = new();

    [ObservableProperty]
    private RegistryValue? selectedValue;

    [ObservableProperty]
    private string hexDumpText = "";

    [ObservableProperty]
    private string searchText = "";

    [ObservableProperty]
    private string searchResultsCountText = "Ready";

    [ObservableProperty]
    private string selectedEvidenceDetails = "No evidence selected";

    // Bookmarks and Findings
    [ObservableProperty]
    private string bookmarkName = "";
    [ObservableProperty]
    private string bookmarkDescription = "";

    [ObservableProperty]
    private string findingTitle = "";
    [ObservableProperty]
    private string findingDescription = "";
    [ObservableProperty]
    private string findingSeverity = "Medium";
    [ObservableProperty]
    private string findingMitreAttack = "";

    // Collections
    public ObservableCollection<Evidence> Evidences { get; } = new();
    public ObservableCollection<RegistryTreeItem> RootKeys { get; } = new();
    public ObservableCollection<SearchResult> SearchResults { get; } = new();
    public ObservableCollection<TimelineEvent> TimelineEvents { get; } = new();
    public ObservableCollection<ExtractedIoc> ExtractedIocs { get; } = new();
    public ObservableCollection<DiffResult> DiffResults { get; } = new();
    
    // Artifact Dashboards
    public ObservableCollection<UserAssistEntry> UserAssistEntries { get; } = new();
    public ObservableCollection<BamEntry> BamEntries { get; } = new();
    public ObservableCollection<UsbEntry> UsbEntries { get; } = new();
    public ObservableCollection<ServiceEntry> ServiceEntries { get; } = new();
    public ObservableCollection<RunEntry> RunEntries { get; } = new();

    public ObservableCollection<Bookmark> Bookmarks { get; } = new();
    public ObservableCollection<Finding> Findings { get; } = new();

    // Hives for Diff
    public ObservableCollection<Evidence> HivesListA { get; } = new();
    public ObservableCollection<Evidence> HivesListB { get; } = new();
    [ObservableProperty] private Evidence? diffHiveA;
    [ObservableProperty] private Evidence? diffHiveB;

    public MainViewModel()
    {
        // Setup SQLite file in the application directory
        string dbDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cases");
        if (!Directory.Exists(dbDir)) Directory.CreateDirectory(dbDir);
        string dbPath = Path.Combine(dbDir, "rip_cases.db");

        _dbManager = new DatabaseManager(dbPath);
        _caseService = new CaseService(_dbManager);
        _searchService = new SearchService(_dbManager);
        _timelineService = new TimelineService(_dbManager);
        _iocExtractor = new IocExtractor(_dbManager);
        _diffEngine = new DiffEngine(_dbManager);
        _artifactParser = new ArtifactParser(_dbManager);

        _ = InitializeDatabaseAsync();
    }

    private async Task InitializeDatabaseAsync()
    {
        await _dbManager.InitializeAsync();
        
        // Auto-create/load a default case for simplicity if none exists
        var loaded = await _caseService.CreateCaseAsync("Forensic Investigation Case", "Investigator", "Primary Registry Investigation");
        CurrentCase = loaded;
        await LoadCaseDataAsync();
    }

    private async Task LoadCaseDataAsync()
    {
        if (CurrentCase == null) return;

        Evidences.Clear();
        HivesListA.Clear();
        HivesListB.Clear();

        var loadedCase = await _caseService.LoadCaseAsync(CurrentCase.Id);
        if (loadedCase != null)
        {
            CurrentCase = loadedCase;
            foreach (var ev in loadedCase.Evidences)
            {
                Evidences.Add(ev);
                HivesListA.Add(ev);
                HivesListB.Add(ev);
            }
        }

        // Load Bookmarks and Findings
        var bmarks = await _dbManager.GetBookmarksAsync(CurrentCase.Id);
        Bookmarks.Clear();
        foreach (var b in bmarks) Bookmarks.Add(new Bookmark {
            Id = Guid.Parse((string)b.Id),
            CaseId = Guid.Parse((string)b.CaseId),
            Name = (string)b.Name,
            Description = (string)b.Description ?? "",
            Category = (string)b.Category ?? "",
            Tags = (string)b.Tags ?? "",
            Path = (string)b.Path,
            CreatedAt = DateTime.Parse((string)b.CreatedAt)
        });

        var finds = await _dbManager.GetFindingsAsync(CurrentCase.Id);
        Findings.Clear();
        foreach (var f in finds) Findings.Add(new Finding {
            Id = Guid.Parse((string)f.Id),
            CaseId = Guid.Parse((string)f.CaseId),
            Title = (string)f.Title,
            Description = (string)f.Description ?? "",
            Evidence = (string)f.Evidence ?? "",
            RegistryPath = (string)f.RegistryPath ?? "",
            HiveType = (string)f.HiveType ?? "",
            Timestamp = (string)f.Timestamp ?? "",
            Severity = (string)f.Severity ?? "",
            Ioc = (string)f.Ioc ?? "",
            MitreAttack = (string)f.MitreAttack ?? "",
            Notes = (string)f.Notes ?? ""
        });

        // Load Timeline
        var tlines = await _dbManager.GetTimelineAsync(CurrentCase.Id);
        TimelineEvents.Clear();
        foreach (var t in tlines) TimelineEvents.Add(new TimelineEvent {
            Id = Guid.Parse((string)t.Id),
            CaseId = Guid.Parse((string)t.CaseId),
            Timestamp = DateTime.Parse((string)t.Timestamp),
            Type = (string)t.Type,
            Source = (string)t.Source,
            Description = (string)t.Description,
            Path = (string)t.Path ?? "",
            Metadata = (string)t.Metadata ?? ""
        });
    }

    [RelayCommand]
    public async Task CreateNewCaseAsync()
    {
        if (string.IsNullOrWhiteSpace(CaseNameInput)) return;

        var newCase = await _caseService.CreateCaseAsync(CaseNameInput, InvestigatorInput, CaseDescriptionInput);
        CurrentCase = newCase;
        await LoadCaseDataAsync();
        RootKeys.Clear();
        CurrentValues.Clear();
        HexDumpText = "";
    }

    [RelayCommand]
    public async Task ImportEvidenceAsync()
    {
        if (CurrentCase == null || string.IsNullOrWhiteSpace(ImportFilePath) || !File.Exists(ImportFilePath))
            return;

        var logs = new List<string>();
        if (!string.IsNullOrWhiteSpace(ImportLogsPathsInput))
        {
            logs = ImportLogsPathsInput.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                      .Select(l => l.Trim())
                                      .ToList();
        }

        // Import in background
        SelectedEvidenceDetails = "Importing and parsing hive... Please wait...";
        try
        {
            var evidence = await _caseService.ImportEvidenceAsync(CurrentCase.Id, ImportFilePath, logs);
            SelectedEvidenceDetails = $"Imported successfully!\nName: {evidence.FileName}\nHash: {evidence.SHA256}\nMachine: {evidence.MachineName}";

            await LoadCaseDataAsync();
            SelectedEvidence = evidence;
        }
        catch (Exception ex)
        {
            SelectedEvidenceDetails = $"Error during import:\n{ex.Message}";
        }
    }

    async partial void OnSelectedEvidenceChanged(Evidence? value)
    {
        RootKeys.Clear();
        CurrentValues.Clear();
        HexDumpText = "";

        if (value == null)
        {
            SelectedEvidenceDetails = "No evidence selected";
            return;
        }

        SelectedEvidenceDetails = $"Selected Evidence:\nName: {value.FileName}\nType: {value.HiveType}\nHash: {value.SHA256}\nMachine/OS: {value.MachineName}\nSize: {value.FileSize} bytes";

        // Load Root Keys
        var rootKeys = await _dbManager.GetRootKeysAsync(value.Id);
        foreach (var rk in rootKeys)
        {
            RootKeys.Add(new RegistryTreeItem(
                rk.Id,
                rk.Name,
                rk.Path,
                rk.IsDeleted,
                rk.SubKeyCount,
                rk.ValueCount,
                rk.LastWriteTime,
                rk.Offset,
                _dbManager
            ));
        }

        // Also load deleted keys under a virtual node
        var deletedKeys = await _dbManager.GetDeletedKeysAsync(value.Id);
        if (deletedKeys.Count > 0)
        {
            var deletedRoot = new RegistryTreeItem(
                Guid.Empty, 
                "[Deleted Keys]", 
                "[Deleted Keys]", 
                true, 
                deletedKeys.Count, 
                0, 
                null, 
                0, 
                _dbManager
            );
            foreach (var dk in deletedKeys)
            {
                deletedRoot.SubKeys.Add(new RegistryTreeItem(
                    dk.Id,
                    dk.Name,
                    dk.Path,
                    dk.IsDeleted,
                    dk.SubKeyCount,
                    dk.ValueCount,
                    dk.LastWriteTime,
                    dk.Offset,
                    _dbManager
                ));
            }
            RootKeys.Add(deletedRoot);
        }

        // Trigger background analysis task
        _ = RunForensicAnalysisAsync(value);
    }

    private async Task RunForensicAnalysisAsync(Evidence evidence)
    {
        if (CurrentCase == null) return;

        // 1. Generate Timeline
        await _timelineService.ExtractTimelineEventsAsync(CurrentCase.Id, evidence.Id);
        var tlines = await _dbManager.GetTimelineAsync(CurrentCase.Id);
        TimelineEvents.Clear();
        foreach (var t in tlines) TimelineEvents.Add(new TimelineEvent {
            Id = Guid.Parse((string)t.Id),
            CaseId = Guid.Parse((string)t.CaseId),
            Timestamp = DateTime.Parse((string)t.Timestamp),
            Type = (string)t.Type,
            Source = (string)t.Source,
            Description = (string)t.Description,
            Path = (string)t.Path ?? "",
            Metadata = (string)t.Metadata ?? ""
        });

        // 2. Extract IOCs
        var iocs = await _iocExtractor.ExtractIocsAsync(evidence.Id);
        ExtractedIocs.Clear();
        foreach (var ioc in iocs) ExtractedIocs.Add(ioc);

        // 3. Extract Artifacts
        // UserAssist
        var ua = await _artifactParser.ParseUserAssistAsync(evidence.Id);
        UserAssistEntries.Clear();
        foreach (var item in ua) UserAssistEntries.Add(item);

        // BAM
        var bam = await _artifactParser.ParseBamAsync(evidence.Id);
        BamEntries.Clear();
        foreach (var item in bam) BamEntries.Add(item);

        // USB
        var usb = await _artifactParser.ParseUsbDevicesAsync(evidence.Id);
        UsbEntries.Clear();
        foreach (var item in usb) UsbEntries.Add(item);

        // Services
        var services = await _artifactParser.ParseServicesAsync(evidence.Id);
        ServiceEntries.Clear();
        foreach (var item in services) ServiceEntries.Add(item);

        // Run Keys
        var run = await _artifactParser.ParseRunKeysAsync(evidence.Id);
        RunEntries.Clear();
        foreach (var item in run) RunEntries.Add(item);
    }

    async partial void OnSelectedKeyChanged(RegistryTreeItem? value)
    {
        CurrentValues.Clear();
        HexDumpText = "";

        if (value == null || value.Id == Guid.Empty) return;

        var vals = await _dbManager.GetValuesAsync(value.Id);
        foreach (var v in vals)
        {
            CurrentValues.Add(v);
        }
    }

    partial void OnSelectedValueChanged(RegistryValue? value)
    {
        if (value == null || value.Data == null)
        {
            HexDumpText = "";
            return;
        }

        HexDumpText = FormatHexDump(value.Data);
    }

    private string FormatHexDump(byte[] data)
    {
        if (data.Length == 0) return "[No Value Data]";

        var sb = new StringBuilder();
        int bytesPerLine = 16;

        for (int i = 0; i < data.Length; i += bytesPerLine)
        {
            int remaining = data.Length - i;
            int count = Math.Min(bytesPerLine, remaining);

            // Offset
            sb.Append($"{i:X8}  ");

            // Hex bytes
            for (int j = 0; j < bytesPerLine; j++)
            {
                if (j < count)
                {
                    sb.Append($"{data[i + j]:X2} ");
                }
                else
                {
                    sb.Append("   ");
                }
                if (j == 7) sb.Append(" ");
            }

            sb.Append(" |");

            // ASCII printable chars
            for (int j = 0; j < count; j++)
            {
                char c = (char)data[i + j];
                if (char.IsControl(c) || c < 32 || c > 126)
                {
                    sb.Append('.');
                }
                else
                {
                    sb.Append(c);
                }
            }

            sb.AppendLine("|");
        }

        return sb.ToString();
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        if (SelectedEvidence == null) return;
        
        SearchResultsCountText = "Searching...";
        var results = await _searchService.SearchAsync(SelectedEvidence.Id, SearchText);
        
        SearchResults.Clear();
        foreach (var r in results)
        {
            SearchResults.Add(r);
        }
        SearchResultsCountText = $"Found {results.Count} results";
    }

    [RelayCommand]
    public async Task CompareHivesAsync()
    {
        if (DiffHiveA == null || DiffHiveB == null) return;

        DiffResults.Clear();
        var results = await _diffEngine.CompareHivesAsync(DiffHiveA.Id, DiffHiveB.Id);
        foreach (var r in results)
        {
            DiffResults.Add(r);
        }
    }

    [RelayCommand]
    public async Task AddBookmarkAsync()
    {
        if (CurrentCase == null || SelectedKey == null) return;

        var name = string.IsNullOrWhiteSpace(BookmarkName) ? SelectedKey.Name : BookmarkName;
        await _dbManager.InsertBookmarkAsync(new {
            CaseId = CurrentCase.Id,
            Name = name,
            Description = BookmarkDescription,
            Category = "User Bookmarked",
            Tags = "Manual",
            Path = SelectedKey.Path
        });

        BookmarkName = "";
        BookmarkDescription = "";

        // Reload Bookmarks
        var bmarks = await _dbManager.GetBookmarksAsync(CurrentCase.Id);
        Bookmarks.Clear();
        foreach (var b in bmarks) Bookmarks.Add(b);
    }

    [RelayCommand]
    public async Task AddFindingAsync()
    {
        if (CurrentCase == null) return;

        await _dbManager.InsertFindingAsync(new {
            CaseId = CurrentCase.Id,
            Title = FindingTitle,
            Description = FindingDescription,
            Evidence = SelectedEvidence?.FileName ?? "None",
            RegistryPath = SelectedKey?.Path ?? "None",
            HiveType = SelectedEvidence?.HiveType.ToString() ?? "Unknown",
            Timestamp = DateTime.UtcNow.ToString("o"),
            Severity = FindingSeverity,
            Ioc = SelectedValue?.Name ?? "None",
            MitreAttack = FindingMitreAttack,
            Notes = "Manual DFIR finding entry."
        });

        FindingTitle = "";
        FindingDescription = "";
        FindingMitreAttack = "";

        // Reload Findings
        var finds = await _dbManager.GetFindingsAsync(CurrentCase.Id);
        Findings.Clear();
        foreach (var f in finds) Findings.Add(f);
    }

    [RelayCommand]
    public void ExportReport()
    {
        if (CurrentCase == null) return;

        string reportsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reports");
        if (!Directory.Exists(reportsDir)) Directory.CreateDirectory(reportsDir);

        // Export Timeline report to Markdown
        var timelineData = TimelineEvents.Select(e => new[] {
            e.Timestamp.ToString("o"), e.Type, e.Source, e.Description, e.Path
        });

        string reportMd = ReportGenerator.ExportToMarkdown(
            $"RIP Timeline Report - Case: {CurrentCase.Name}",
            new[] { "Timestamp", "Type", "Source", "Description", "Path" },
            timelineData
        );

        string outPath = Path.Combine(reportsDir, $"timeline_report_{CurrentCase.Id}.md");
        File.WriteAllText(outPath, reportMd);

        // Also export Findings to HTML
        var findingsData = Findings.Select(f => new[] {
            f.Title, f.Severity, f.Evidence, f.RegistryPath, f.Description
        });

        string reportHtml = ReportGenerator.ExportToHtml(
            $"RIP Case Findings - Case: {CurrentCase.Name}",
            new[] { "Title", "Severity", "Evidence Source", "Registry Path", "Description" },
            findingsData
        );

        string outHtmlPath = Path.Combine(reportsDir, $"findings_report_{CurrentCase.Id}.html");
        File.WriteAllText(outHtmlPath, reportHtml);
    }
}
