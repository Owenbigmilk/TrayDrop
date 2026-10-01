using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TrayDrop.Models;
using Windows.Storage;

namespace TrayDrop.Services
{
    public sealed class TrayItemPersistenceService
    {
        private readonly string _itemsPath;
        private readonly SemaphoreSlim _writeGate = new(1, 1);
        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public TrayItemPersistenceService()
        {
            var localFolderPath = ApplicationData.Current.LocalFolder.Path;
            Directory.CreateDirectory(localFolderPath);
            _itemsPath = Path.Combine(localFolderPath, "tray-items.json");
        }

        public string? LastLoadMessage { get; private set; }

        public async Task<IReadOnlyList<TrayItem>> LoadAsync()
        {
            LastLoadMessage = null;
            try
            {
                if (!File.Exists(_itemsPath))
                {
                    return Array.Empty<TrayItem>();
                }

                var json = await File.ReadAllTextAsync(_itemsPath).ConfigureAwait(false);
                var records = JsonSerializer.Deserialize<List<PersistedTrayItem>>(json, _jsonOptions);
                if (records is null)
                {
                    LastLoadMessage = LocalizationService.T("列表数据损坏，已自动重置");
                    return Array.Empty<TrayItem>();
                }

                var result = await Task.Run(() => RestoreItems(records)).ConfigureAwait(false);
                if (result.HadFailures)
                {
                    LastLoadMessage = LocalizationService.T("部分暂存项目无法恢复");
                }

                return result.Items;
            }
            catch (JsonException)
            {
                LastLoadMessage = LocalizationService.T("列表数据损坏，已自动重置");
                return Array.Empty<TrayItem>();
            }
            catch
            {
                LastLoadMessage = LocalizationService.T("无法恢复暂存列表");
                return Array.Empty<TrayItem>();
            }
        }

        public async Task SaveAsync(IEnumerable<TrayItem> items)
        {
            var snapshot = items.Select(item => new PersistedTrayItem
            {
                Id = item.Id,
                DisplayName = item.DisplayName,
                SourcePath = item.SourcePath,
                IsFolder = item.IsFolder,
                ItemTypeText = item.ItemTypeText,
                IconGlyph = item.IconGlyph,
                AddedAt = item.AddedAt,
                CustomOrderIndex = item.CustomOrderIndex,
                IsMissing = item.IsMissing,
                IsPinned = item.IsPinned
            }).ToList();

            await _writeGate.WaitAsync().ConfigureAwait(false);
            try
            {
                var json = JsonSerializer.Serialize(snapshot, _jsonOptions);
                var temporaryPath = _itemsPath + ".tmp";
                await File.WriteAllTextAsync(temporaryPath, json).ConfigureAwait(false);
                File.Move(temporaryPath, _itemsPath, overwrite: true);
            }
            catch
            {
                // A failed save should leave the running tray usable and preserve the last good file.
            }
            finally
            {
                _writeGate.Release();
            }
        }

        private static RestoreResult RestoreItems(IEnumerable<PersistedTrayItem> records)
        {
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<TrayItem>();
            var hadFailures = false;

            foreach (var record in records.OrderBy(record => record?.CustomOrderIndex ?? int.MaxValue))
            {
                if (record is null)
                {
                    hadFailures = true;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(record.SourcePath))
                {
                    hadFailures = true;
                    continue;
                }

                if (!uniquePaths.Add(record.SourcePath))
                {
                    continue;
                }

                try
                {
                    var isMissing = record.IsFolder
                        ? !Directory.Exists(record.SourcePath)
                        : !File.Exists(record.SourcePath);
                    items.Add(new TrayItem
                    {
                        Id = string.IsNullOrWhiteSpace(record.Id) ? Guid.NewGuid().ToString("N") : record.Id,
                        DisplayName = string.IsNullOrWhiteSpace(record.DisplayName)
                            ? Path.GetFileName(record.SourcePath.TrimEnd(Path.DirectorySeparatorChar))
                            : record.DisplayName,
                        SourcePath = record.SourcePath,
                        IsFolder = record.IsFolder,
                        ItemTypeText = string.IsNullOrWhiteSpace(record.ItemTypeText)
                            ? record.IsFolder ? LocalizationService.T("文件夹") : LocalizationService.T("文件")
                            : record.ItemTypeText,
                        IconGlyph = string.IsNullOrWhiteSpace(record.IconGlyph)
                            ? record.IsFolder ? "\uE8B7" : "\uE8A5"
                            : record.IconGlyph,
                        AddedAt = record.AddedAt == default ? DateTimeOffset.Now : record.AddedAt,
                        CustomOrderIndex = items.Count,
                        IsMissing = isMissing,
                        IsPinned = record.IsPinned,
                        IsSelected = false
                    });
                }
                catch
                {
                    hadFailures = true;
                }
            }

            return new RestoreResult(items, hadFailures);
        }

        private sealed record RestoreResult(IReadOnlyList<TrayItem> Items, bool HadFailures);

        private sealed class PersistedTrayItem
        {
            public string Id { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string SourcePath { get; set; } = string.Empty;
            public bool IsFolder { get; set; }
            public string ItemTypeText { get; set; } = string.Empty;
            public string IconGlyph { get; set; } = string.Empty;
            public DateTimeOffset AddedAt { get; set; }
            public int CustomOrderIndex { get; set; }
            public bool IsMissing { get; set; }
            public bool IsPinned { get; set; }
        }
    }
}
