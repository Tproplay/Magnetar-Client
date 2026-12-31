using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Utils;

/// <summary>
/// Unified read abstraction over a language pack stored either as an extracted folder
/// (<c>TranslationRootDir/&lt;lang&gt;/</c>) or a zip archive (<c>TranslationRootDir/&lt;lang&gt;.lang</c>).
/// Extracted folders always take precedence over archives with the same language name.
/// </summary>
public sealed class TranslationPack
{
    /// <summary>
    /// File extension used for zipped translation packs.
    /// </summary>
    public const string ArchiveExtension = ".lang";

    private static readonly object _cacheLock = new();
    private static readonly Dictionary<string, CachedArchive> _archiveCache = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, string> _archiveEntries;

    /// <summary>
    /// Display/folder name of the language (without the <c>.lang</c> extension).
    /// </summary>
    public string LanguageName { get; }

    /// <summary>
    /// Full path to either the language directory or the <c>.lang</c> archive file.
    /// </summary>
    public string SourcePath { get; }

    /// <summary>
    /// True when backed by a read-only <c>.lang</c> zip archive; false when backed by a writable folder.
    /// </summary>
    public bool IsArchive { get; }

    private sealed class CachedArchive
    {
        public string ArchivePath;
        public long LastWriteTicks;
        public long Length;
        public TranslationPack Pack;
    }

    private TranslationPack(string languageName, string sourcePath, bool isArchive, Dictionary<string, string> archiveEntries = null)
    {
        LanguageName = languageName;
        SourcePath = sourcePath;
        IsArchive = isArchive;
        _archiveEntries = archiveEntries;
    }

    /// <summary>
    /// Clears cached archive contents so modified <c>.lang</c> files are re-read on next access.
    /// </summary>
    public static void InvalidateCache()
    {
        lock (_cacheLock)
        {
            _archiveCache.Clear();
        }
    }

    /// <summary>
    /// Discovers all available languages in <see cref="TranslationData.TranslationRootDir"/>,
    /// combining extracted folders and <c>.lang</c> archives. When both exist for the same name,
    /// the extracted folder wins.
    /// </summary>
    public static List<string> GetAvailableLanguages()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string root = TranslationData.TranslationRootDir;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            return result;

        // 1. Folders take priority over .lang archives
        foreach (string dir in Directory.GetDirectories(root))
        {
            string name = Path.GetFileName(dir);
            if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
            {
                result.Add(name);
            }
        }

        // 2. Add any .lang archives that don't have an extracted folder alongside them
        foreach (string file in Directory.GetFiles(root, $"*{ArchiveExtension}"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
            {
                result.Add(name);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns true if <paramref name="language"/> resolves to a <c>.lang</c> archive
    /// (i.e. no extracted folder exists with the same name).
    /// </summary>
    public static bool IsLanguageArchive(string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return false;

        string root = TranslationData.TranslationRootDir;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return false;

        if (FindLanguageDirectory(root, language) != null)
            return false;

        return FindLanguageArchive(root, language) != null;
    }

    /// <summary>
    /// Opens/resolves the translation pack for <paramref name="language"/>.
    /// Prefers an extracted folder over a <c>.lang</c> archive of the same name.
    /// Returns null if neither exists.
    /// </summary>
    public static TranslationPack Get(string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return null;

        string root = TranslationData.TranslationRootDir;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return null;

        // 1. Prefer extracted folder
        string dirPath = FindLanguageDirectory(root, language);
        if (dirPath != null)
        {
            return new TranslationPack(Path.GetFileName(dirPath), dirPath, isArchive: false);
        }

        // 2. Fall back to .lang zip archive
        string archivePath = FindLanguageArchive(root, language);
        if (archivePath == null) return null;

        return GetOrLoadArchive(Path.GetFileNameWithoutExtension(archivePath), archivePath);
    }

    private static string FindLanguageDirectory(string root, string language)
    {
        string direct = Path.Combine(root, language);
        if (Directory.Exists(direct))
            return direct;

        try
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                if (string.Equals(Path.GetFileName(dir), language, StringComparison.OrdinalIgnoreCase))
                    return dir;
            }
        }
        catch { }

        return null;
    }

    private static string FindLanguageArchive(string root, string language)
    {
        string direct = Path.Combine(root, language + ArchiveExtension);
        if (File.Exists(direct))
            return direct;

        try
        {
            foreach (string file in Directory.GetFiles(root, $"*{ArchiveExtension}"))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(file), language, StringComparison.OrdinalIgnoreCase))
                    return file;
            }
        }
        catch { }

        return null;
    }

    private static TranslationPack GetOrLoadArchive(string languageName, string archivePath)
    {
        long lastWriteTicks = 0;
        long length = 0;
        try
        {
            var fi = new FileInfo(archivePath);
            lastWriteTicks = fi.LastWriteTimeUtc.Ticks;
            length = fi.Length;
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[TranslationPack] Failed inspecting archive '{archivePath}': {ex.Message}");
            return null;
        }

        lock (_cacheLock)
        {
            if (_archiveCache.TryGetValue(languageName, out var cached)
                && string.Equals(cached.ArchivePath, archivePath, StringComparison.OrdinalIgnoreCase)
                && cached.LastWriteTicks == lastWriteTicks
                && cached.Length == length)
            {
                return cached.Pack;
            }
        }

        var entries = LoadArchiveEntries(archivePath);
        if (entries == null) return null;

        var pack = new TranslationPack(languageName, archivePath, isArchive: true, entries);

        lock (_cacheLock)
        {
            _archiveCache[languageName] = new CachedArchive
            {
                ArchivePath = archivePath,
                LastWriteTicks = lastWriteTicks,
                Length = length,
                Pack = pack
            };
        }

        return pack;
    }

    private static Dictionary<string, string> LoadArchiveEntries(string archivePath)
    {
        try
        {
            var rawEntries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            using (var stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue; // skip directory entries

                    string normalized = NormalizeRelativePath(entry.FullName);
                    if (string.IsNullOrEmpty(normalized)) continue;

                    using var entryStream = entry.Open();
                    using var reader = new StreamReader(entryStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                    rawEntries[normalized] = reader.ReadToEnd();
                }
            }

            // Strip a single wrapping root folder if present (e.g. "English/translation_strings.json")
            string commonPrefix = DetectSingleRootPrefix(rawEntries.Keys);
            if (commonPrefix == null)
                return rawEntries;

            var stripped = new Dictionary<string, string>(rawEntries.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in rawEntries)
            {
                string key = kvp.Key.Substring(commonPrefix.Length);
                if (!string.IsNullOrEmpty(key))
                    stripped[key] = kvp.Value;
            }
            return stripped;
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[TranslationPack] Failed reading archive '{Path.GetFileName(archivePath)}': {ex.Message}");
            return null;
        }
    }

    private static string DetectSingleRootPrefix(ICollection<string> keys)
    {
        if (keys == null || keys.Count == 0) return null;

        string candidate = null;
        foreach (string key in keys)
        {
            int slash = key.IndexOf('/');
            if (slash <= 0) return null; // at least one file lives at the archive root

            string root = key.Substring(0, slash + 1);
            if (candidate == null)
                candidate = root;
            else if (!string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase))
                return null; // multiple top-level folders (e.g. Enums/ and Modules/)
        }

        return candidate;
    }

    /// <summary>
    /// Normalizes a relative path to use forward slashes with no leading or trailing slashes.
    /// </summary>
    public static string NormalizeRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return string.Empty;
        return relativePath.Replace('\\', '/').Trim('/');
    }

    /// <summary>
    /// Returns true if the specified relative file exists inside this translation pack.
    /// </summary>
    public bool Exists(string relativePath)
    {
        string normalized = NormalizeRelativePath(relativePath);
        if (string.IsNullOrEmpty(normalized)) return false;

        if (IsArchive)
            return _archiveEntries.ContainsKey(normalized);

        return File.Exists(ToFullPath(normalized));
    }

    /// <summary>
    /// Reads the UTF-8 contents of the specified relative file, or null if it does not exist.
    /// </summary>
    public string ReadAllText(string relativePath)
    {
        string normalized = NormalizeRelativePath(relativePath);
        if (string.IsNullOrEmpty(normalized)) return null;

        if (IsArchive)
            return _archiveEntries.TryGetValue(normalized, out string content) ? content : null;

        string fullPath = ToFullPath(normalized);
        if (!File.Exists(fullPath)) return null;

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Lists all <c>.json</c> files directly inside <paramref name="relativeDir"/>,
    /// returning normalized relative paths (e.g. <c>"Modules/AutoPlant.json"</c>).
    /// </summary>
    public string[] ListJsonFiles(string relativeDir)
    {
        string normalizedDir = NormalizeRelativePath(relativeDir);

        if (IsArchive)
        {
            string prefix = string.IsNullOrEmpty(normalizedDir) ? string.Empty : normalizedDir + "/";
            var matches = new List<string>();

            foreach (string key in _archiveEntries.Keys)
            {
                if (!key.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(prefix) && !key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;

                // Direct children only (match Directory.GetFiles default TopDirectoryOnly)
                string remainder = prefix.Length == 0 ? key : key.Substring(prefix.Length);
                if (remainder.IndexOf('/') >= 0) continue;

                matches.Add(key);
            }

            return matches.ToArray();
        }

        string fullDir = string.IsNullOrEmpty(normalizedDir) ? SourcePath : ToFullPath(normalizedDir);
        if (!Directory.Exists(fullDir)) return Array.Empty<string>();

        return Directory.GetFiles(fullDir, "*.json")
            .Select(p =>
            {
                string fileName = Path.GetFileName(p);
                return string.IsNullOrEmpty(normalizedDir) ? fileName : $"{normalizedDir}/{fileName}";
            })
            .ToArray();
    }

    private string ToFullPath(string normalizedRelativePath)
    {
        return Path.Combine(SourcePath, normalizedRelativePath.Replace('/', Path.DirectorySeparatorChar));
    }
}
