using System.Text.Json;
using SQLite;
using SunCalc.Core;

namespace SunshineApp.Services;

/// <summary>本地数据服务接口（PRD FR-DATA-01/02）：全部默认存本地，无账号可用全部核心功能。</summary>
public interface IDataService
{
    Task<IReadOnlyList<Listing>> GetListingsAsync();
    Task SaveListingAsync(Listing listing);
    Task DeleteListingAsync(Guid listingId);
    Task<string> ExportBackupJsonAsync();
    Task ImportBackupJsonAsync(string json);
}

/// <summary>
/// SQLite 实现（sqlite-net-pcl）。骨架阶段用一张通用 JSON 表存整条 Listing
/// （含观测点与遮挡），避免过早定死 ORM 映射；正式版可按 PRD 第 9 章拆成
/// Place / ObservationPoint / Obstruction 等表后再迁移。
/// 数据库文件：FileSystem.AppDataDirectory/sunshine.db。
/// </summary>
public sealed class SqliteDataService : IDataService
{
    private sealed class StoredObject
    {
        [PrimaryKey] public string Id { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string Json { get; set; } = string.Empty;
    }

    private readonly SQLiteAsyncConnection _db;
    private bool _initialized;

    public SqliteDataService()
    {
        var path = Path.Combine(FileSystem.AppDataDirectory, "sunshine.db");
        _db = new SQLiteAsyncConnection(path);
    }

    private async Task EnsureInitializedAsync()
    {
        if (_initialized) return;
        await _db.CreateTableAsync<StoredObject>();
        _initialized = true;
    }

    public async Task<IReadOnlyList<Listing>> GetListingsAsync()
    {
        await EnsureInitializedAsync();
        var rows = await _db.Table<StoredObject>().Where(r => r.Kind == nameof(Listing)).ToListAsync();
        return rows.Select(r => JsonSerializer.Deserialize<Listing>(r.Json)!).ToList();
    }

    public async Task SaveListingAsync(Listing listing)
    {
        await EnsureInitializedAsync();
        await _db.InsertOrReplaceAsync(new StoredObject
        {
            Id = listing.Id.ToString(),
            Kind = nameof(Listing),
            Json = JsonSerializer.Serialize(listing)
        });
    }

    public async Task DeleteListingAsync(Guid listingId)
    {
        await EnsureInitializedAsync();
        await _db.DeleteAsync<StoredObject>(listingId.ToString());
    }

    public async Task<string> ExportBackupJsonAsync()
    {
        var listings = await GetListingsAsync();
        return JsonSerializer.Serialize(new { version = 1, exportedAt = DateTimeOffset.Now, listings },
            new JsonSerializerOptions { WriteIndented = true });
    }

    public async Task ImportBackupJsonAsync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var listings = JsonSerializer.Deserialize<List<Listing>>(doc.RootElement.GetProperty("listings").GetRawText())
            ?? new List<Listing>();
        foreach (var listing in listings) await SaveListingAsync(listing);
    }
}
