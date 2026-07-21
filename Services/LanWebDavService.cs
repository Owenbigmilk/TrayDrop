using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TrayDrop.Models;

namespace TrayDrop.Services
{
    // A deliberately small, read-only WebDAV endpoint. Using TcpListener avoids
    // URL ACL setup, so a normal user can expose the tray to the local network.
    public sealed class LanWebDavService : IDisposable
    {
        private const int MaximumHeaderBytes = 32 * 1024;
        private readonly AppSettingsService _settingsService;
        private readonly TrayItemPersistenceService _persistenceService = new();
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
        private TcpListener? _listener;
        private CancellationTokenSource? _cancellation;
        private Task? _acceptTask;
        private bool _disposed;
        private int _activePort;
        private string _password = string.Empty;

        public LanWebDavService(AppSettingsService settingsService)
        {
            _settingsService = settingsService;
            _settingsService.SettingsChanged += OnSettingsChanged;
            _ = ApplyConfigurationAsync(_settingsService.Current);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _settingsService.SettingsChanged -= OnSettingsChanged;
            StopAsync().GetAwaiter().GetResult();
            _lifecycleGate.Dispose();
        }

        private async void OnSettingsChanged(object? sender, AppSettings settings)
        {
            await ApplyConfigurationAsync(settings);
        }

        private async Task ApplyConfigurationAsync(AppSettings settings)
        {
            if (_disposed)
            {
                return;
            }

            await _lifecycleGate.WaitAsync();
            try
            {
                if (!settings.EnableLanWebDav)
                {
                    await StopCoreAsync();
                    return;
                }

                var password = settings.LanWebDavPassword;
                if (_listener is not null && _activePort == settings.LanWebDavPort &&
                    string.Equals(_password, password, StringComparison.Ordinal))
                {
                    return;
                }

                await StopCoreAsync();
                var listener = new TcpListener(IPAddress.Any, settings.LanWebDavPort);
                listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Start();
                _listener = listener;
                _activePort = settings.LanWebDavPort;
                _password = password;
                _cancellation = new CancellationTokenSource();
                _acceptTask = AcceptLoopAsync(listener, _cancellation.Token);
            }
            catch
            {
                // A busy port or a firewall policy must not affect the tray itself.
                await StopCoreAsync();
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task StopAsync()
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                await StopCoreAsync();
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task StopCoreAsync()
        {
            _cancellation?.Cancel();
            _listener?.Stop();
            var acceptTask = _acceptTask;
            _acceptTask = null;
            _listener = null;
            _cancellation?.Dispose();
            _cancellation = null;
            _activePort = 0;
            _password = string.Empty;
            if (acceptTask is not null)
            {
                try
                {
                    await acceptTask;
                }
                catch
                {
                    // Stopping a listener interrupts AcceptTcpClientAsync.
                }
            }
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var client = await listener.AcceptTcpClientAsync(cancellationToken);
                    _ = HandleClientAsync(client, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (SocketException)
            {
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                try
                {
                    var request = await ReadRequestAsync(stream, cancellationToken);
                    if (request is null)
                    {
                        return;
                    }

                    if (!IsAuthorized(request.Headers))
                    {
                        await SendTextAsync(stream, 401, "Unauthorized", "Authentication required.",
                            new Dictionary<string, string> { ["WWW-Authenticate"] = "Basic realm=\"TrayDrop\"" }, cancellationToken);
                        return;
                    }

                    await HandleRequestAsync(stream, request, cancellationToken);
                }
                catch
                {
                    // Network peers can disconnect at any point; no tray state is changed.
                }
            }
        }

        private bool IsAuthorized(IReadOnlyDictionary<string, string> headers)
        {
            if (!headers.TryGetValue("Authorization", out var authorization) ||
                !authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                var value = Encoding.UTF8.GetString(Convert.FromBase64String(authorization[6..]));
                var separator = value.IndexOf(':');
                return separator >= 0 && string.Equals(value[(separator + 1)..], _password, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private async Task HandleRequestAsync(NetworkStream stream, HttpRequest request, CancellationToken cancellationToken)
        {
            var path = NormalizePath(request.Target);
            if (path is null)
            {
                await SendTextAsync(stream, 400, "Bad Request", "Invalid path.", null, cancellationToken);
                return;
            }

            if (request.Method.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                await SendTextAsync(stream, 200, "OK", string.Empty,
                    new Dictionary<string, string>
                    {
                        ["Allow"] = "OPTIONS, GET, HEAD, PROPFIND",
                        ["DAV"] = "1",
                        ["MS-Author-Via"] = "DAV"
                    }, cancellationToken);
                return;
            }

            var resource = await ResolveResourceAsync(path);
            if (resource is null)
            {
                await SendTextAsync(stream, 404, "Not Found", "The requested item is not in TrayDrop.", null, cancellationToken);
                return;
            }

            if (request.Method.Equals("PROPFIND", StringComparison.OrdinalIgnoreCase))
            {
                await SendPropfindAsync(stream, path, resource, request.Headers, cancellationToken);
                return;
            }

            if (request.Method.Equals("GET", StringComparison.OrdinalIgnoreCase) ||
                request.Method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
            {
                if (resource.IsDirectory)
                {
                    await SendDirectoryPageAsync(stream, path, resource, cancellationToken);
                    return;
                }

                await SendFileAsync(stream, resource.Path, request.Method.Equals("HEAD", StringComparison.OrdinalIgnoreCase), cancellationToken);
                return;
            }

            await SendTextAsync(stream, 405, "Method Not Allowed", "TrayDrop LAN access is read-only.",
                new Dictionary<string, string> { ["Allow"] = "OPTIONS, GET, HEAD, PROPFIND" }, cancellationToken);
        }

        private async Task<Resource?> ResolveResourceAsync(string path)
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0 || (segments.Length == 1 && segments[0].Equals("tray", StringComparison.OrdinalIgnoreCase)))
            {
                return Resource.Directory(string.Empty, "TrayDrop 暂存文件");
            }

            if (!segments[0].Equals("tray", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var entries = await GetTrayEntriesAsync();
            var entry = entries.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, segments[1], StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return null;
            }

            var resolvedPath = entry.Path;
            if (segments.Length > 2)
            {
                if (!entry.IsDirectory)
                {
                    return null;
                }

                var relativePath = Path.Combine(segments.Skip(2).ToArray());
                resolvedPath = Path.GetFullPath(Path.Combine(entry.Path, relativePath));
                var rootPath = Path.GetFullPath(entry.Path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!resolvedPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }

            if (Directory.Exists(resolvedPath))
            {
                return Resource.Directory(resolvedPath, Path.GetFileName(resolvedPath.TrimEnd(Path.DirectorySeparatorChar)));
            }

            return File.Exists(resolvedPath)
                ? Resource.File(resolvedPath, Path.GetFileName(resolvedPath))
                : null;
        }

        private async Task<IReadOnlyList<Resource>> GetTrayEntriesAsync()
        {
            var items = await _persistenceService.LoadAsync();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<Resource>();
            foreach (var item in items)
            {
                var path = item.SourcePath;
                var isDirectory = item.IsFolder && Directory.Exists(path);
                if ((!isDirectory && !File.Exists(path)) || string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                var name = MakeUniqueName(Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)), usedNames);
                result.Add(isDirectory ? Resource.Directory(path, name) : Resource.File(path, name));
            }

            return result;
        }

        private static string MakeUniqueName(string name, ISet<string> usedNames)
        {
            var baseName = string.IsNullOrWhiteSpace(name) ? "未命名项目" : name;
            var candidate = baseName;
            var suffix = 2;
            while (!usedNames.Add(candidate))
            {
                candidate = $"{baseName} ({suffix++})";
            }

            return candidate;
        }

        private async Task SendDirectoryPageAsync(NetworkStream stream, string path, Resource resource, CancellationToken cancellationToken)
        {
            var entries = await GetDirectoryEntriesAsync(path, resource);
            var builder = new StringBuilder();
            builder.Append("<!doctype html><meta charset=\"utf-8\"><title>TrayDrop</title>");
            builder.Append("<style>body{font:16px system-ui;margin:2rem;max-width:56rem}a{display:block;padding:.55rem 0;color:#1666c5;text-decoration:none}small{color:#666}</style>");
            builder.Append("<h1>TrayDrop 暂存文件</h1><small>局域网只读访问</small>");
            if (!string.IsNullOrEmpty(path))
            {
                builder.Append("<a href=\"/tray/\">← 返回暂存列表</a>");
            }

            foreach (var entry in entries)
            {
                var entryPath = BuildChildPath(path, entry.Name, entry.IsDirectory);
                builder.Append("<a href=\"").Append(WebUtility.HtmlEncode(entryPath)).Append("\">")
                    .Append(WebUtility.HtmlEncode(entry.Name)).Append(entry.IsDirectory ? " /" : string.Empty)
                    .Append("</a>");
            }

            await SendTextAsync(stream, 200, "OK", builder.ToString(),
                new Dictionary<string, string> { ["Content-Type"] = "text/html; charset=utf-8" }, cancellationToken);
        }

        private async Task<IReadOnlyList<Resource>> GetDirectoryEntriesAsync(string path, Resource resource)
        {
            if (string.IsNullOrEmpty(resource.Path))
            {
                return await GetTrayEntriesAsync();
            }

            try
            {
                return Directory.EnumerateFileSystemEntries(resource.Path)
                    .Select(entry => Directory.Exists(entry)
                        ? Resource.Directory(entry, Path.GetFileName(entry))
                        : Resource.File(entry, Path.GetFileName(entry)))
                    .OrderBy(entry => !entry.IsDirectory)
                    .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch
            {
                return Array.Empty<Resource>();
            }
        }

        private async Task SendPropfindAsync(NetworkStream stream, string path, Resource resource, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
        {
            var depth = headers.TryGetValue("Depth", out var value) && value == "0" ? 0 : 1;
            var resources = new List<(string Path, Resource Resource)> { (path, resource) };
            if (depth > 0 && resource.IsDirectory)
            {
                resources.AddRange((await GetDirectoryEntriesAsync(path, resource))
                    .Select(entry => (BuildChildPath(path, entry.Name, entry.IsDirectory), entry)));
            }

            var response = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?><D:multistatus xmlns:D=\"DAV:\">");
            foreach (var (resourcePath, item) in resources)
            {
                response.Append("<D:response><D:href>").Append(SecurityElement.Escape(resourcePath)).Append("</D:href><D:propstat><D:prop><D:displayname>")
                    .Append(SecurityElement.Escape(item.Name)).Append("</D:displayname><D:resourcetype>");
                if (item.IsDirectory)
                {
                    response.Append("<D:collection/>");
                }
                response.Append("</D:resourcetype>");
                if (!item.IsDirectory && File.Exists(item.Path))
                {
                    response.Append("<D:getcontentlength>").Append(new FileInfo(item.Path).Length).Append("</D:getcontentlength>");
                }
                response.Append("</D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>");
            }
            response.Append("</D:multistatus>");
            await SendTextAsync(stream, 207, "Multi-Status", response.ToString(),
                new Dictionary<string, string> { ["Content-Type"] = "application/xml; charset=utf-8", ["DAV"] = "1" }, cancellationToken);
        }

        private static async Task SendFileAsync(NetworkStream stream, string path, bool headersOnly, CancellationToken cancellationToken)
        {
            var fileInfo = new FileInfo(path);
            var headers = new Dictionary<string, string>
            {
                ["Content-Type"] = GetContentType(path),
                ["Content-Length"] = fileInfo.Length.ToString(),
                ["Content-Disposition"] = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(fileInfo.Name)}"
            };
            await SendHeadersAsync(stream, 200, "OK", headers, cancellationToken);
            if (!headersOnly)
            {
                await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                await file.CopyToAsync(stream, cancellationToken);
            }
        }

        private static async Task SendTextAsync(NetworkStream stream, int statusCode, string statusText, string content, IReadOnlyDictionary<string, string>? additionalHeaders, CancellationToken cancellationToken)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            var headers = new Dictionary<string, string>
            {
                ["Content-Type"] = "text/plain; charset=utf-8",
                ["Content-Length"] = bytes.Length.ToString()
            };
            if (additionalHeaders is not null)
            {
                foreach (var pair in additionalHeaders) headers[pair.Key] = pair.Value;
            }
            await SendHeadersAsync(stream, statusCode, statusText, headers, cancellationToken);
            if (bytes.Length > 0) await stream.WriteAsync(bytes, cancellationToken);
        }

        private static Task SendHeadersAsync(NetworkStream stream, int statusCode, string statusText, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
        {
            var builder = new StringBuilder($"HTTP/1.1 {statusCode} {statusText}\r\nConnection: close\r\n");
            foreach (var pair in headers) builder.Append(pair.Key).Append(": ").Append(pair.Value).Append("\r\n");
            builder.Append("\r\n");
            return stream.WriteAsync(Encoding.UTF8.GetBytes(builder.ToString()), cancellationToken).AsTask();
        }

        private static async Task<HttpRequest?> ReadRequestAsync(NetworkStream stream, CancellationToken cancellationToken)
        {
            var bytes = new List<byte>();
            var buffer = new byte[1];
            while (bytes.Count < MaximumHeaderBytes)
            {
                if (await stream.ReadAsync(buffer, cancellationToken) != 1) return null;
                bytes.Add(buffer[0]);
                var count = bytes.Count;
                if (count >= 4 && bytes[count - 4] == '\r' && bytes[count - 3] == '\n' && bytes[count - 2] == '\r' && bytes[count - 1] == '\n') break;
            }

            var lines = Encoding.ASCII.GetString(bytes.ToArray()).Split("\r\n", StringSplitOptions.None);
            var requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (requestLine.Length < 2) return null;
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines.Skip(1))
            {
                var separator = line.IndexOf(':');
                if (separator > 0) headers[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
            return new HttpRequest(requestLine[0], requestLine[1], headers);
        }

        private static string? NormalizePath(string target)
        {
            try
            {
                var rawPath = target.Split('?', 2)[0];
                var decoded = Uri.UnescapeDataString(rawPath).Replace('\\', '/');
                if (!decoded.StartsWith('/') || decoded.Split('/').Any(segment => segment == "..")) return null;
                return string.Join('/', decoded.Split('/', StringSplitOptions.RemoveEmptyEntries));
            }
            catch
            {
                return null;
            }
        }

        private static string BuildChildPath(string parentPath, string name, bool isDirectory)
        {
            var prefix = string.IsNullOrEmpty(parentPath) ? "tray" : parentPath.TrimEnd('/');
            return "/" + prefix + "/" + Uri.EscapeDataString(name) + (isDirectory ? "/" : string.Empty);
        }

        private static string GetContentType(string path)
        {
            return Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".gif" => "image/gif",
                ".pdf" => "application/pdf", ".txt" or ".log" or ".md" => "text/plain; charset=utf-8",
                ".mp3" => "audio/mpeg", ".mp4" => "video/mp4", _ => "application/octet-stream"
            };
        }

        private sealed record HttpRequest(string Method, string Target, IReadOnlyDictionary<string, string> Headers);

        private sealed record Resource(string Path, string Name, bool IsDirectory)
        {
            public static Resource Directory(string path, string name) => new(path, name, true);
            public static Resource File(string path, string name) => new(path, name, false);
        }
    }
}
