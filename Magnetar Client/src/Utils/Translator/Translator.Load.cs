using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Utils;

public static partial class Translator
{
    private static readonly object _loadLock = new();
    private static readonly object _queueLock = new();
    private static Task _runningWorker = null;
    private static bool _needsAnotherPass = false;
    private static readonly List<Action> _callbacks = new();
    private static readonly ConcurrentQueue<Action> _mainThreadQueue = new();

    /// <summary>
    /// Is new translation files being loaded
    /// </summary>
    public static bool IsLoading { get; private set; }

    internal static void Update()
    {
        while (_mainThreadQueue.TryDequeue(out var action))
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception ex)
            {
                TranslatorLogger.Error($"Error in main thread callback: {ex}");
            }
        }
    }

    private static Task LoadTranslationsAsync(Action onComplete = null)
    {
        lock (_queueLock)
        {
            if (onComplete != null)
            {
                _callbacks.Add(onComplete);
            }

            if (_runningWorker != null && !_runningWorker.IsCompleted)
            {
                _needsAnotherPass = true;
                return _runningWorker;
            }

            IsLoading = true;
            _runningWorker = Task.Run(RunTranslationWorker);
            return _runningWorker;
        }
    }

    private static void RunTranslationWorker()
    {
        IntPtr threadPtr = IntPtr.Zero;

        try
        {
            IntPtr domain = Il2CppInterop.Runtime.IL2CPP.il2cpp_domain_get();
            if (domain != IntPtr.Zero)
            {
                threadPtr = Il2CppInterop.Runtime.IL2CPP.il2cpp_thread_attach(domain);
            }
        }
        catch { }

        try
        {
            while (true)
            {
                lock (_queueLock)
                {
                    _needsAnotherPass = false;
                }

                lock (_loadLock)
                {
                    LoadTranslationsInternal();
                }

                lock (_queueLock)
                {
                    if (_needsAnotherPass)
                    {
                        continue;
                    }

                    IsLoading = false;
                    _runningWorker = null;
                    break;
                }
            }

            List<Action> callbacksToFire;
            lock (_queueLock)
            {
                callbacksToFire = new List<Action>(_callbacks);
                _callbacks.Clear();
            }

            _mainThreadQueue.Enqueue(() =>
            {
                foreach (var cb in callbacksToFire)
                {
                    try
                    {
                        cb?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        TranslatorLogger.Error($"Callback error: {ex}");
                    }
                }
            });
        }
        finally
        {
            if (threadPtr != IntPtr.Zero)
            {
                try
                {
                    Il2CppInterop.Runtime.IL2CPP.il2cpp_thread_detach(threadPtr);
                }
                catch { }
            }
        }
    }

    private static void LoadTranslations()
    {
        lock (_loadLock)
        {
            LoadTranslationsInternal();
        }
    }

    private static void LoadTranslationsInternal()
    {
        try
        {
            string targetLanguage = CurrentLanguage;

            TranslationPack.InvalidateCache();
            InvalidateBlacklist();
            if (!TranslationPack.IsLanguageArchive("English"))
            {
                DumpEnglishTemplate();
            }
            TranslationData.ResetForReload();

            var targetPack = TranslationPack.Get(targetLanguage);
            if (targetPack == null || !targetPack.IsArchive)
            {
                string baseDir = Path.Combine(TranslationRootDir, targetLanguage);
                if (!Directory.Exists(baseDir))
                {
                    Directory.CreateDirectory(baseDir);
                    TranslatorLogger.Msg($"Created Magnetar Translation directory for: {targetLanguage}");
                }

                SyncWithEnglishTemplate(targetLanguage);
                targetPack = TranslationPack.Get(targetLanguage);
            }

            if (targetPack != null)
            {
                string stringsJson = targetPack.ReadAllText("translation_strings.json");
                if (!string.IsNullOrEmpty(stringsJson))
                {
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(stringsJson);
                        if (parsed != null)
                        {
                            foreach (var kvp in parsed)
                            {
                                TranslationData.ExactTranslations[kvp.Key] = kvp.Value;
                                TranslationData.DumpedUntranslated.Add(kvp.Key);
                            }
                            TranslatorLogger.Msg($"Loaded {parsed.Count} exact strings for {targetLanguage}.");
                        }
                    }
                    catch (Exception ex)
                    {
                        TranslatorLogger.Error($"Failed to load exact strings: {ex.Message}");
                    }
                }

                LoadHudJsonContent(targetPack.ReadAllText("hud_translations.json"), "hud_translations.json");

                string untranslatedJson = targetPack.ReadAllText("untranslated_strings.json");
                if (!string.IsNullOrEmpty(untranslatedJson))
                {
                    try
                    {
                        var existing = JsonConvert.DeserializeObject<Dictionary<string, string>>(untranslatedJson);
                        if (existing != null)
                        {
                            foreach (var key in existing.Keys)
                                TranslationData.DumpedUntranslated.Add(key);
                        }
                    }
                    catch { }
                }

                string regexJson = targetPack.ReadAllText("translation_regexs.json");
                if (!string.IsNullOrEmpty(regexJson))
                {
                    try
                    {
                        var rawData = JsonConvert.DeserializeObject<Dictionary<string, string>>(regexJson);
                        if (rawData != null)
                        {
                            foreach (var entry in rawData)
                            {
                                TranslationData.RegexTranslations.Add(new Regex(entry.Key, RegexOptions.Compiled), entry.Value);
                            }
                            TranslatorLogger.Msg($"Loaded {TranslationData.RegexTranslations.Count} regex rules for {targetLanguage}.");
                        }
                    }
                    catch (Exception ex)
                    {
                        TranslatorLogger.Error($"Failed to load regex strings: {ex.Message}");
                    }
                }
            }

            foreach (var domain in _domains.Values)
            {
                try { domain.Load(targetLanguage); } catch { }
            }

            if (Core.ModuleManager.IsInitialized)
            {
                LinkModuleTranslations();
            }

            if (Core.HUDManager.IsInitialized)
            {
                LinkHudTranslations();
            }

            TranslationData.IsLoaded = true;
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"Load translations failed: {ex.Message}");
            TranslationData.IsLoaded = true;
        }
    }

    private static void LoadHudJsonFile(string filePath)
    {
        if (!File.Exists(filePath)) return;
        LoadHudJsonContent(SafeReadAllText(filePath), Path.GetFileName(filePath));
    }

    private static void LoadHudJsonContent(string json, string sourceName)
    {
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            var token = JToken.Parse(json);
            int count = 0;

            if (token is JObject obj)
            {
                foreach (var prop in obj.Properties())
                {
                    string key = prop.Name;
                    string value = null;

                    if (prop.Value.Type == JTokenType.String)
                    {
                        value = prop.Value.ToString();
                    }
                    else if (prop.Value is JObject childObj)
                    {
                        value = childObj["Name"]?.ToString() ?? childObj.Properties().FirstOrDefault()?.Value?.ToString();
                    }

                    if (!string.IsNullOrEmpty(value))
                    {
                        TranslationData.ExactTranslations[key] = value;
                        TranslationData.DumpedUntranslated.Add(key);
                        count++;
                    }
                }
            }

            TranslatorLogger.Msg($"Loaded {count} HUD entries from '{sourceName}'.");
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"Failed parsing HUD file '{sourceName}': {ex.Message}");
        }
    }

    /// <summary>
    /// Links, syncs, and reloads HUD translations across all languages.
    /// </summary>
    public static void LinkHudTranslations()
    {
        if (!Core.HUDManager.IsInitialized || Core.HUDManager_.HUDRenderer.Elements == null || Core.HUDManager_.HUDRenderer.Elements.Count == 0) return;

        lock (_loadLock)
        {
            // 1. Ensure English HUD templates are dumped (only when English is a writable folder)
            if (!TranslationPack.IsLanguageArchive("English"))
            {
                DumpHudEnglishTemplate(Path.Combine(TranslationRootDir, "English"));
            }

            // 2. Sync to all target writable language directories
            var engPack = TranslationPack.Get("English");
            string engHudJson = engPack?.ReadAllText("hud_translations.json");
            if (!string.IsNullOrEmpty(engHudJson) && Directory.Exists(TranslationRootDir))
            {
                foreach (string langDir in Directory.GetDirectories(TranslationRootDir))
                {
                    string lang = Path.GetFileName(langDir);
                    if (string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase)) continue;
                    if (TranslationPack.IsLanguageArchive(lang)) continue;
                    SyncHudJsonContent(engHudJson, Path.Combine(langDir, "hud_translations.json"));
                }
            }

            string currentLang = CurrentLanguage;
            if (!string.Equals(currentLang, "English", StringComparison.OrdinalIgnoreCase))
            {
                var currentPack = TranslationPack.Get(currentLang);
                LoadHudJsonContent(currentPack?.ReadAllText("hud_translations.json"), "hud_translations.json");
            }

            // 3. Reload element-specific translations and regexes for all HUD elements
            Core.HUDManager_.HudTranslationHandler.ReloadAllHudTranslations(currentLang);

            if (Core.HUDManager_.HUDRenderer.Elements != null)
            {
                var elements = Core.HUDManager_.HUDRenderer.GetElementsSnapshot();
                foreach (var element in elements)
                {
                    if (element == null) continue;
                    string typeName = element.GetType().Name;

                    if (TranslationData.ExactTranslations.TryGetValue(element.Name, out var transName))
                    {
                        TranslationData.ExactTranslations[typeName] = transName;
                        TranslationData.DumpedUntranslated.Add(typeName);
                    }
                    else if (TranslationData.ExactTranslations.TryGetValue(typeName, out var transType))
                    {
                        TranslationData.ExactTranslations[element.Name] = transType;
                        TranslationData.DumpedUntranslated.Add(element.Name);
                    }
                }
            }

            TranslationData.HudLinked = true;
            InvalidateBlacklist();
        }
    }

    /// <summary>
    /// Links, syncs, and reloads module translations across all languages.
    /// </summary>
    public static void LinkModuleTranslations()
    {
        if (!Core.ModuleManager.IsInitialized || Core.ModuleManager.Modules == null || Core.ModuleManager.Modules.Count == 0) return;

        lock (_loadLock)
        {
            // 1. Ensure English module templates are dumped (only when English is a writable folder)
            if (!TranslationPack.IsLanguageArchive("English"))
            {
                DumpModulesEnglishTemplate(Path.Combine(TranslationRootDir, "English"));
            }

            // 2. Sync to all target writable language directories
            var engPack = TranslationPack.Get("English");
            if (engPack != null && Directory.Exists(TranslationRootDir))
            {
                foreach (string langDir in Directory.GetDirectories(TranslationRootDir))
                {
                    string lang = Path.GetFileName(langDir);
                    if (string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase)) continue;
                    if (TranslationPack.IsLanguageArchive(lang)) continue;
                    SyncModulesFromPack(engPack, Path.Combine(langDir, "Modules"));
                }
            }

            string currentLang = CurrentLanguage;

            // 3. If English, reload any user-customized translations from English JSON files
            if (string.Equals(currentLang, "English", StringComparison.OrdinalIgnoreCase))
            {
                var modules = Core.ModuleManager.GetModulesSnapshot();
                foreach (var mod in modules)
                {
                    if (mod == null) continue;
                    Core.ModuleManager_.ModuleTranslationHandler.ReloadModuleTranslations(mod, "English");
                }
                TranslationData.ModulesLinked = true;
                return;
            }

            var currentPack = TranslationPack.Get(currentLang);
            if (currentPack == null) return;

            try
            {
                var moduleFiles = currentPack.ListJsonFiles("Modules");
                var modulesDict = new Dictionary<string, ModuleTranslationNode>(StringComparer.OrdinalIgnoreCase);

                foreach (var relPath in moduleFiles)
                {
                    try
                    {
                        string json = currentPack.ReadAllText(relPath);
                        if (string.IsNullOrEmpty(json)) continue;

                        var node = JsonConvert.DeserializeObject<ModuleTranslationNode>(json);
                        if (node != null && !string.IsNullOrEmpty(node.Name))
                        {
                            modulesDict[Path.GetFileNameWithoutExtension(relPath)] = node;
                        }
                    }
                    catch { }
                }

                var modules = Core.ModuleManager.GetModulesSnapshot();
                foreach (var mod in modules)
                {
                    if (mod == null) continue;

                    string sanitizedName = SanitizeFileName(mod.Name);
                    if (!modulesDict.TryGetValue(sanitizedName, out var node))
                        modulesDict.TryGetValue(mod.Name, out node);

                    if (node != null)
                    {
                        if (!string.IsNullOrEmpty(node.Name)) TranslationData.ExactTranslations[mod.Name] = node.Name;
                        if (!string.IsNullOrEmpty(node.Description)) TranslationData.ExactTranslations[mod.Description] = node.Description;
                        if (!string.IsNullOrEmpty(node.SearchHints) && !string.IsNullOrEmpty(mod.SearchHints)) TranslationData.ExactTranslations[mod.SearchHints] = node.SearchHints;

                        if (mod.Settings != null)
                        {
                            LinkSettingTranslationNodes(mod.Settings, node.Settings);
                        }

                        if (mod.CustomWindows != null)
                        {
                            foreach (var window in mod.CustomWindows)
                            {
                                if (window == null) continue;

                                CustomWindowTranslationNode cwNode = null;
                                if (!string.IsNullOrWhiteSpace(window.Title) && node.CustomWindows != null)
                                {
                                    node.CustomWindows.TryGetValue(window.Title, out cwNode);
                                }

                                window.TranslationNode = cwNode;

                                if (cwNode == null && window.TranslateTitle && !string.IsNullOrWhiteSpace(window.Title)
                                    && node.Settings != null && node.Settings.TryGetValue(window.Title, out var legacyTitleNode)
                                    && !string.IsNullOrEmpty(legacyTitleNode?.Name))
                                {
                                    window.TranslationNode = new CustomWindowTranslationNode { Name = legacyTitleNode.Name };
                                }

                                if (window.Settings != null && window.Settings.Count > 0)
                                {
                                    LinkSettingTranslationNodes(window.Settings, cwNode?.Settings, node.Settings);
                                }
                            }
                        }
                    }

                    // Reload translated custom phrases and regexes into the module
                    Core.ModuleManager_.ModuleTranslationHandler.ReloadModuleTranslations(mod, currentLang);
                }

                TranslationData.ModulesLinked = true;
                InvalidateBlacklist();
            }
            catch (Exception ex)
            {
                TranslatorLogger.Error($"Failed to link module translations: {ex.Message}");
            }
        }
    }

    private static string GetEnumFileBaseName(Type enumType)
    {
        bool isPu = enumType.Namespace != null &&
            (enumType.Namespace.StartsWith("NewPVZ", StringComparison.Ordinal) ||
             enumType.Namespace.StartsWith("Il2CppNewPVZ", StringComparison.Ordinal));
        return isPu ? $"PU_{enumType.Name}" : enumType.Name;
    }

    internal static Dictionary<int, string> LoadEnumTranslations(Type enumType)
    {
        string enumBaseName = GetEnumFileBaseName(enumType);
        string relPath = $"Enums/{enumBaseName}.json";

        var engPack = TranslationPack.Get("English");
        bool engIsArchive = engPack != null && engPack.IsArchive;

        Dictionary<int, string> englishEnumDict = new();
        string engJson = engPack?.ReadAllText(relPath);
        if (!string.IsNullOrEmpty(engJson))
        {
            try
            {
                englishEnumDict = JsonConvert.DeserializeObject<Dictionary<int, string>>(engJson) ?? new();
            }
            catch { }
        }

        bool dirtyEnglish = false;
        Array values = Enum.GetValues(enumType);
        foreach (object val in values)
        {
            int intVal = (int)val;
            if (!englishEnumDict.ContainsKey(intVal))
            {
                englishEnumDict[intVal] = Enum.GetName(enumType, intVal) ?? intVal.ToString();
                dirtyEnglish = true;
            }
        }

        if (!engIsArchive)
        {
            string englishEnumsDir = Path.Combine(TranslationRootDir, "English", "Enums");
            if (!Directory.Exists(englishEnumsDir)) Directory.CreateDirectory(englishEnumsDir);

            string englishEnumFile = Path.Combine(englishEnumsDir, $"{enumBaseName}.json");
            if (dirtyEnglish || !File.Exists(englishEnumFile))
            {
                var sortedEnglish = englishEnumDict.OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value);
                engJson = JsonConvert.SerializeObject(sortedEnglish, Formatting.Indented);
                SafeWriteAllText(englishEnumFile, engJson);
            }
        }
        else if (dirtyEnglish || string.IsNullOrEmpty(engJson))
        {
            var sortedEnglish = englishEnumDict.OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value);
            engJson = JsonConvert.SerializeObject(sortedEnglish, Formatting.Indented);
        }

        string activeLang = CurrentLanguage;
        var activePack = TranslationPack.Get(activeLang);
        bool activeIsArchive = activePack != null && activePack.IsArchive;

        string activeJson = null;
        if (!activeIsArchive)
        {
            string activeEnumsDir = Path.Combine(TranslationRootDir, activeLang, "Enums");
            if (!Directory.Exists(activeEnumsDir)) Directory.CreateDirectory(activeEnumsDir);

            string activeEnumFile = Path.Combine(activeEnumsDir, $"{enumBaseName}.json");
            if (!string.Equals(activeLang, "English", StringComparison.OrdinalIgnoreCase))
            {
                SyncEnumJsonContent(engJson, activeEnumFile);
            }

            if (File.Exists(activeEnumFile))
                activeJson = SafeReadAllText(activeEnumFile);
        }
        else
        {
            activeJson = activePack.ReadAllText(relPath);
        }

        Dictionary<int, string> parsedNames = new();
        if (!string.IsNullOrEmpty(activeJson))
        {
            try
            {
                var rawData = JsonConvert.DeserializeObject<Dictionary<int, string>>(activeJson);
                if (rawData != null)
                {
                    foreach (var kvp in rawData)
                        parsedNames[kvp.Key] = Regex.Replace(kvp.Value ?? "", "<.*?>", string.Empty);
                }
            }
            catch (Exception ex)
            {
                TranslatorLogger.Error($"Failed parsing enum file {enumBaseName}.json: {ex.Message}");
            }
        }

        return parsedNames;
    }

    internal static Dictionary<string, string> LoadStructTranslations(Type structType)
    {
        string structBaseName = GetEnumFileBaseName(structType);
        string relPath = $"Structs/{structBaseName}.json";

        var engPack = TranslationPack.Get("English");
        bool engIsArchive = engPack != null && engPack.IsArchive;

        Dictionary<string, string> englishStructDict = new(StringComparer.Ordinal);
        string engJson = engPack?.ReadAllText(relPath);
        if (!string.IsNullOrEmpty(engJson))
        {
            try
            {
                var loaded = JsonConvert.DeserializeObject<Dictionary<string, string>>(engJson);
                if (loaded != null)
                    englishStructDict = new Dictionary<string, string>(loaded, StringComparer.Ordinal);
            }
            catch { }
        }

        bool dirtyEnglish = false;
        FieldInfo[] fields = structType.GetFields(BindingFlags.Public | BindingFlags.Instance);
        foreach (FieldInfo field in fields)
        {
            if (!englishStructDict.ContainsKey(field.Name))
            {
                englishStructDict[field.Name] = field.Name;
                dirtyEnglish = true;
            }
        }

        if (!engIsArchive)
        {
            string englishStructsDir = Path.Combine(TranslationRootDir, "English", "Structs");
            if (!Directory.Exists(englishStructsDir)) Directory.CreateDirectory(englishStructsDir);

            string englishStructFile = Path.Combine(englishStructsDir, $"{structBaseName}.json");
            if (dirtyEnglish || !File.Exists(englishStructFile))
            {
                var sortedEnglish = englishStructDict
                    .OrderBy(x => x.Key, StringComparer.Ordinal)
                    .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
                engJson = JsonConvert.SerializeObject(sortedEnglish, Formatting.Indented);
                SafeWriteAllText(englishStructFile, engJson);
            }
        }
        else if (dirtyEnglish || string.IsNullOrEmpty(engJson))
        {
            var sortedEnglish = englishStructDict
                .OrderBy(x => x.Key, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
            engJson = JsonConvert.SerializeObject(sortedEnglish, Formatting.Indented);
        }

        string activeLang = CurrentLanguage;
        var activePack = TranslationPack.Get(activeLang);
        bool activeIsArchive = activePack != null && activePack.IsArchive;

        string activeJson = null;
        if (!activeIsArchive)
        {
            string activeStructsDir = Path.Combine(TranslationRootDir, activeLang, "Structs");
            if (!Directory.Exists(activeStructsDir)) Directory.CreateDirectory(activeStructsDir);

            string activeStructFile = Path.Combine(activeStructsDir, $"{structBaseName}.json");
            if (!string.Equals(activeLang, "English", StringComparison.OrdinalIgnoreCase))
            {
                SyncStructJsonContent(engJson, activeStructFile);
            }

            if (File.Exists(activeStructFile))
                activeJson = SafeReadAllText(activeStructFile);
        }
        else
        {
            activeJson = activePack.ReadAllText(relPath);
        }

        Dictionary<string, string> parsedNames = new(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(activeJson))
        {
            try
            {
                var rawData = JsonConvert.DeserializeObject<Dictionary<string, string>>(activeJson);
                if (rawData != null)
                {
                    foreach (var kvp in rawData)
                        parsedNames[kvp.Key] = Regex.Replace(kvp.Value ?? "", "<.*?>", string.Empty);
                }
            }
            catch (Exception ex)
            {
                TranslatorLogger.Error($"Failed parsing struct file {structBaseName}.json: {ex.Message}");
            }
        }

        return parsedNames;
    }

    private static void SyncWithEnglishTemplate(string targetLanguage)
    {
        if (string.Equals(targetLanguage, "English", StringComparison.OrdinalIgnoreCase)) return;
        if (TranslationPack.IsLanguageArchive(targetLanguage)) return;

        var engPack = TranslationPack.Get("English");
        if (engPack == null) return;

        string targetDir = Path.Combine(TranslationRootDir, targetLanguage);
        if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

        try
        {
            SyncJsonDictionaryContent(
                engPack.ReadAllText("translation_strings.json"),
                Path.Combine(targetDir, "translation_strings.json")
            );

            SyncModulesFromPack(engPack, Path.Combine(targetDir, "Modules"));

            SyncHudJsonContent(
                engPack.ReadAllText("hud_translations.json"),
                Path.Combine(targetDir, "hud_translations.json")
            );

            string engRegexJson = engPack.ReadAllText("translation_regexs.json");
            string targetRegex = Path.Combine(targetDir, "translation_regexs.json");
            if (!string.IsNullOrEmpty(engRegexJson) && !File.Exists(targetRegex))
                SafeWriteAllText(targetRegex, engRegexJson);

            string[] engEnumFiles = engPack.ListJsonFiles("Enums");
            if (engEnumFiles.Length > 0)
            {
                string targetEnumsDir = Path.Combine(targetDir, "Enums");
                if (!Directory.Exists(targetEnumsDir)) Directory.CreateDirectory(targetEnumsDir);

                foreach (string relPath in engEnumFiles)
                {
                    string fileName = Path.GetFileName(relPath);
                    SyncEnumJsonContent(engPack.ReadAllText(relPath), Path.Combine(targetEnumsDir, fileName));
                }
            }

            string[] engStructFiles = engPack.ListJsonFiles("Structs");
            if (engStructFiles.Length > 0)
            {
                string targetStructsDir = Path.Combine(targetDir, "Structs");
                if (!Directory.Exists(targetStructsDir)) Directory.CreateDirectory(targetStructsDir);

                foreach (string relPath in engStructFiles)
                {
                    string fileName = Path.GetFileName(relPath);
                    SyncStructJsonContent(engPack.ReadAllText(relPath), Path.Combine(targetStructsDir, fileName));
                }
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"SyncWithEnglishTemplate error: {ex.Message}");
        }
    }

    private static void SyncJsonDictionaryContent(string engJson, string targetPath)
    {
        if (string.IsNullOrEmpty(engJson)) return;

        HashSet<string> blacklist = GetCachedBlacklist();
        var engDict = JsonConvert.DeserializeObject<Dictionary<string, string>>(engJson) ?? new();
        var targetDict = new Dictionary<string, string>(StringComparer.Ordinal);

        if (File.Exists(targetPath))
        {
            try { targetDict = JsonConvert.DeserializeObject<Dictionary<string, string>>(SafeReadAllText(targetPath)) ?? new(StringComparer.Ordinal); } catch { }
        }

        int initialCount = targetDict.Count;
        targetDict = targetDict
            .Where(kvp => !blacklist.Contains(kvp.Key))
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal);

        bool dirty = targetDict.Count != initialCount;

        foreach (var kvp in engDict)
        {
            if (blacklist.Contains(kvp.Key)) continue;

            if (!targetDict.ContainsKey(kvp.Key) || string.IsNullOrEmpty(targetDict[kvp.Key]))
            {
                targetDict[kvp.Key] = kvp.Value;
                dirty = true;
            }
        }

        if (dirty || !File.Exists(targetPath))
        {
            SafeWriteAllText(targetPath, JsonConvert.SerializeObject(targetDict, Formatting.Indented));
        }
    }

    internal static void LinkSettingTranslationNodes(
        IEnumerable<UI.Setting.Setting> settings,
        Dictionary<string, SettingTranslationNode> sourceDict,
        Dictionary<string, SettingTranslationNode> legacyFallbackDict = null)
    {
        if (settings == null) return;

        foreach (var setting in settings)
        {
            if (setting == null) continue;

            SettingTranslationNode boundNode = null;
            if (!string.IsNullOrWhiteSpace(setting.Name))
            {
                if (sourceDict == null || !sourceDict.TryGetValue(setting.Name, out boundNode))
                {
                    legacyFallbackDict?.TryGetValue(setting.Name, out boundNode);
                }
            }

            setting.TranslationNode = boundNode;

            if (setting is UI.Setting.SectionSetting sec && sec.Sections != null)
            {
                var childSource = boundNode?.Children;
                foreach (var section in sec.Sections)
                {
                    if (section?.ChildSettings != null)
                        LinkSettingTranslationNodes(section.ChildSettings, childSource, legacyFallbackDict ?? sourceDict);
                }
            }

            if (setting is UI.Setting.StyleSetting style && style.ChildSettings != null)
            {
                LinkSettingTranslationNodes(style.ChildSettings, boundNode?.Children, legacyFallbackDict ?? sourceDict);
            }
        }
    }

    private static SettingTranslationNode CloneSettingTranslationNode(SettingTranslationNode src)
    {
        if (src == null) return null;
        return new SettingTranslationNode
        {
            Name = src.Name,
            Tooltip = src.Tooltip,
            ButtonText = src.ButtonText,
            NoneText = src.NoneText,
            Options = src.Options != null ? new Dictionary<string, string>(src.Options, StringComparer.Ordinal) : null,
            Children = CloneSettingTranslationDict(src.Children)
        };
    }

    private static Dictionary<string, SettingTranslationNode> CloneSettingTranslationDict(Dictionary<string, SettingTranslationNode> src)
    {
        if (src == null) return null;
        var copy = new Dictionary<string, SettingTranslationNode>(StringComparer.Ordinal);
        foreach (var kvp in src)
        {
            copy[kvp.Key] = CloneSettingTranslationNode(kvp.Value);
        }
        return copy;
    }

    private static Dictionary<string, CustomWindowTranslationNode> CloneCustomWindowsDict(Dictionary<string, CustomWindowTranslationNode> src)
    {
        if (src == null) return null;
        var copy = new Dictionary<string, CustomWindowTranslationNode>(StringComparer.Ordinal);
        foreach (var kvp in src)
        {
            if (kvp.Value == null) continue;
            copy[kvp.Key] = new CustomWindowTranslationNode
            {
                Name = kvp.Value.Name,
                Settings = CloneSettingTranslationDict(kvp.Value.Settings)
            };
        }
        return copy;
    }

    private static bool SyncSettingTranslationDict(
        Dictionary<string, SettingTranslationNode> engDict,
        Dictionary<string, SettingTranslationNode> targetDict)
    {
        if (engDict == null || targetDict == null) return false;
        bool dirty = false;

        foreach (var kvp in engDict)
        {
            var eng = kvp.Value;
            if (eng == null) continue;

            if (!targetDict.TryGetValue(kvp.Key, out var target) || target == null)
            {
                targetDict[kvp.Key] = CloneSettingTranslationNode(eng);
                dirty = true;
                continue;
            }

            if (string.IsNullOrEmpty(target.Name) && !string.IsNullOrEmpty(eng.Name))
            {
                target.Name = eng.Name;
                dirty = true;
            }
            if (string.IsNullOrEmpty(target.Tooltip) && !string.IsNullOrEmpty(eng.Tooltip))
            {
                target.Tooltip = eng.Tooltip;
                dirty = true;
            }
            if (string.IsNullOrEmpty(target.ButtonText) && !string.IsNullOrEmpty(eng.ButtonText))
            {
                target.ButtonText = eng.ButtonText;
                dirty = true;
            }
            if (string.IsNullOrEmpty(target.NoneText) && !string.IsNullOrEmpty(eng.NoneText))
            {
                target.NoneText = eng.NoneText;
                dirty = true;
            }

            if (eng.Options != null && eng.Options.Count > 0)
            {
                if (target.Options == null) { target.Options = new(StringComparer.Ordinal); dirty = true; }
                foreach (var opt in eng.Options)
                {
                    if (!target.Options.ContainsKey(opt.Key) || string.IsNullOrEmpty(target.Options[opt.Key]))
                    {
                        target.Options[opt.Key] = opt.Value;
                        dirty = true;
                    }
                }
            }

            if (eng.Children != null && eng.Children.Count > 0)
            {
                if (target.Children == null) { target.Children = new(StringComparer.Ordinal); dirty = true; }
                if (SyncSettingTranslationDict(eng.Children, target.Children))
                    dirty = true;
            }
        }

        return dirty;
    }

    private static bool MigrateLegacyTargetDict(
        Dictionary<string, SettingTranslationNode> engDict,
        Dictionary<string, SettingTranslationNode> targetDict,
        Dictionary<string, SettingTranslationNode> targetRootSettings,
        Dictionary<string, SettingTranslationNode> engRootSettings,
        bool isTopLevel)
    {
        if (engDict == null || targetDict == null || targetRootSettings == null) return false;
        bool dirty = false;

        foreach (var kvp in engDict)
        {
            var eng = kvp.Value;
            if (eng == null || !targetDict.TryGetValue(kvp.Key, out var target) || target == null) continue;

            if (!isTopLevel && TryConsumeLegacyTargetFlatEntry(targetRootSettings, engRootSettings, kvp.Key, out var legacyName))
            {
                if (!string.IsNullOrEmpty(legacyName) && (string.IsNullOrEmpty(target.Name) || target.Name == eng.Name))
                    target.Name = legacyName;
                dirty = true;
            }

            if (!string.IsNullOrEmpty(eng.Tooltip)
                && TryConsumeLegacyTargetFlatEntry(targetRootSettings, engRootSettings, eng.Tooltip, out var legacyTooltip))
            {
                if (!string.IsNullOrEmpty(legacyTooltip) && (string.IsNullOrEmpty(target.Tooltip) || target.Tooltip == eng.Tooltip))
                    target.Tooltip = legacyTooltip;
                dirty = true;
            }

            if (!string.IsNullOrEmpty(eng.ButtonText)
                && TryConsumeLegacyTargetFlatEntry(targetRootSettings, engRootSettings, eng.ButtonText, out var legacyBtn))
            {
                if (!string.IsNullOrEmpty(legacyBtn) && (string.IsNullOrEmpty(target.ButtonText) || target.ButtonText == eng.ButtonText))
                    target.ButtonText = legacyBtn;
                dirty = true;
            }

            if (eng.Children != null && eng.Children.Count > 0 && target.Children != null)
            {
                if (MigrateLegacyTargetDict(eng.Children, target.Children, targetRootSettings, engRootSettings, false))
                    dirty = true;
            }
        }

        return dirty;
    }

    private static bool TryConsumeLegacyTargetFlatEntry(
        Dictionary<string, SettingTranslationNode> targetRootSettings,
        Dictionary<string, SettingTranslationNode> engRootSettings,
        string key,
        out string translatedValue)
    {
        translatedValue = null;
        if (targetRootSettings == null || string.IsNullOrWhiteSpace(key)) return false;
        if (engRootSettings != null && engRootSettings.ContainsKey(key)) return false;

        if (!targetRootSettings.TryGetValue(key, out var legacyNode) || legacyNode == null) return false;

        bool isFlat = string.IsNullOrEmpty(legacyNode.Tooltip)
            && string.IsNullOrEmpty(legacyNode.ButtonText)
            && string.IsNullOrEmpty(legacyNode.NoneText)
            && (legacyNode.Options == null || legacyNode.Options.Count == 0)
            && (legacyNode.Children == null || legacyNode.Children.Count == 0);

        if (!isFlat) return false;

        translatedValue = legacyNode.Name;
        targetRootSettings.Remove(key);
        return true;
    }

    internal static bool SyncModuleNode(ModuleTranslationNode engNode, ModuleTranslationNode targetNode)
    {
        bool dirty = false;

        if (string.IsNullOrEmpty(targetNode.Name)) { targetNode.Name = engNode.Name; dirty = true; }
        if (string.IsNullOrEmpty(targetNode.Description)) { targetNode.Description = engNode.Description; dirty = true; }
        if (string.IsNullOrEmpty(targetNode.SearchHints) && !string.IsNullOrEmpty(engNode.SearchHints)) { targetNode.SearchHints = engNode.SearchHints; dirty = true; }

        if (targetNode.Settings == null) { targetNode.Settings = new(StringComparer.Ordinal); dirty = true; }
        if (engNode.Settings != null && SyncSettingTranslationDict(engNode.Settings, targetNode.Settings))
        {
            dirty = true;
        }

        if (engNode.CustomWindows != null && engNode.CustomWindows.Count > 0)
        {
            if (targetNode.CustomWindows == null) { targetNode.CustomWindows = new(StringComparer.Ordinal); dirty = true; }
            foreach (var cw in engNode.CustomWindows)
            {
                if (cw.Value == null) continue;
                if (!targetNode.CustomWindows.TryGetValue(cw.Key, out var targetCw) || targetCw == null)
                {
                    targetNode.CustomWindows[cw.Key] = new CustomWindowTranslationNode
                    {
                        Name = cw.Value.Name,
                        Settings = CloneSettingTranslationDict(cw.Value.Settings)
                    };
                    dirty = true;
                    continue;
                }

                if (string.IsNullOrEmpty(targetCw.Name) && !string.IsNullOrEmpty(cw.Value.Name))
                {
                    targetCw.Name = cw.Value.Name;
                    dirty = true;
                }

                if (cw.Value.Settings != null && cw.Value.Settings.Count > 0)
                {
                    if (targetCw.Settings == null) { targetCw.Settings = new(StringComparer.Ordinal); dirty = true; }
                    if (SyncSettingTranslationDict(cw.Value.Settings, targetCw.Settings))
                        dirty = true;
                }
            }
        }

        if (engNode.Settings != null && MigrateLegacyTargetDict(engNode.Settings, targetNode.Settings, targetNode.Settings, engNode.Settings, true))
        {
            dirty = true;
        }

        if (engNode.CustomWindows != null && targetNode.CustomWindows != null)
        {
            foreach (var cw in engNode.CustomWindows)
            {
                if (cw.Value == null || !targetNode.CustomWindows.TryGetValue(cw.Key, out var targetCw) || targetCw == null)
                    continue;

                if (TryConsumeLegacyTargetFlatEntry(targetNode.Settings, engNode.Settings, cw.Key, out var legacyCwTitle))
                {
                    if (!string.IsNullOrEmpty(legacyCwTitle) && (string.IsNullOrEmpty(targetCw.Name) || targetCw.Name == cw.Value.Name))
                        targetCw.Name = legacyCwTitle;
                    dirty = true;
                }

                if (cw.Value.Settings != null && targetCw.Settings != null
                    && MigrateLegacyTargetDict(cw.Value.Settings, targetCw.Settings, targetNode.Settings, engNode.Settings, false))
                {
                    dirty = true;
                }
            }
        }

        if (engNode.Translations != null && engNode.Translations.Count > 0)
        {
            if (targetNode.Translations == null) { targetNode.Translations = new(StringComparer.Ordinal); dirty = true; }
            foreach (var t in engNode.Translations)
            {
                if (!targetNode.Translations.ContainsKey(t.Key) || string.IsNullOrEmpty(targetNode.Translations[t.Key]))
                {
                    targetNode.Translations[t.Key] = t.Value;
                    dirty = true;
                }
            }
        }

        if (engNode.RegexTranslations != null && engNode.RegexTranslations.Count > 0)
        {
            if (targetNode.RegexTranslations == null) { targetNode.RegexTranslations = new(); dirty = true; }
            foreach (var r in engNode.RegexTranslations)
            {
                if (!targetNode.RegexTranslations.ContainsKey(r.Key) || string.IsNullOrEmpty(targetNode.RegexTranslations[r.Key]))
                {
                    targetNode.RegexTranslations[r.Key] = r.Value;
                    dirty = true;
                }
            }
        }

        return dirty;
    }

    internal static ModuleTranslationNode CreateSyncedModuleNode(ModuleTranslationNode engNode)
    {
        return new ModuleTranslationNode
        {
            Name = engNode.Name,
            Description = engNode.Description,
            SearchHints = engNode.SearchHints,
            Settings = CloneSettingTranslationDict(engNode.Settings) ?? new(StringComparer.Ordinal),
            CustomWindows = CloneCustomWindowsDict(engNode.CustomWindows),
            Translations = engNode.Translations != null ? new Dictionary<string, string>(engNode.Translations, StringComparer.Ordinal) : null,
            RegexTranslations = engNode.RegexTranslations != null ? new Dictionary<string, string>(engNode.RegexTranslations) : null
        };
    }

    internal static void SyncModulesFromPack(TranslationPack engPack, string targetDir)
    {
        if (engPack == null) return;
        string[] engFiles = engPack.ListJsonFiles("Modules");
        if (engFiles.Length == 0) return;

        if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

        foreach (string relPath in engFiles)
        {
            string engJson = engPack.ReadAllText(relPath);
            if (string.IsNullOrEmpty(engJson)) continue;

            string fileName = Path.GetFileName(relPath);
            string targetFile = Path.Combine(targetDir, fileName);

            var engNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(engJson);
            if (engNode == null) continue;

            ModuleTranslationNode targetNode = null;
            if (File.Exists(targetFile))
            {
                try { targetNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(SafeReadAllText(targetFile)); } catch { }
            }

            bool dirty = false;
            if (targetNode == null)
            {
                targetNode = CreateSyncedModuleNode(engNode);
                dirty = true;
            }
            else
            {
                dirty = SyncModuleNode(engNode, targetNode);
            }

            if (dirty || !File.Exists(targetFile))
            {
                SafeWriteAllText(targetFile, JsonConvert.SerializeObject(targetNode, Formatting.Indented));
            }
        }
    }

    /// <summary>
    /// Synchronizes module translation JSON files from the English directory to the target language directory,
    /// adding missing keys, settings, custom translations, and regex translations.
    /// </summary>
    /// <param name="engDir">Path to the English modules directory.</param>
    /// <param name="targetDir">Path to the target language modules directory.</param>
    public static void SyncModulesDirectory(string engDir, string targetDir)
    {
        if (!Directory.Exists(engDir)) return;
        if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

        foreach (string engFile in Directory.GetFiles(engDir, "*.json"))
        {
            string fileName = Path.GetFileName(engFile);
            string targetFile = Path.Combine(targetDir, fileName);

            var engNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(SafeReadAllText(engFile));
            if (engNode == null) continue;

            ModuleTranslationNode targetNode = null;
            if (File.Exists(targetFile))
            {
                try { targetNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(SafeReadAllText(targetFile)); } catch { }
            }

            bool dirty = false;
            if (targetNode == null)
            {
                targetNode = CreateSyncedModuleNode(engNode);
                dirty = true;
            }
            else
            {
                dirty = SyncModuleNode(engNode, targetNode);
            }

            if (dirty || !File.Exists(targetFile))
            {
                SafeWriteAllText(targetFile, JsonConvert.SerializeObject(targetNode, Formatting.Indented));
            }
        }
    }

    /// <summary>
    /// Synchronizes hud_translations.json from the English template to a target language file,
    /// syncing missing elements, translated element names, and custom translation/regex properties.
    /// </summary>
    /// <param name="engPath">Path to English hud_translations.json</param>
    /// <param name="targetPath">Path to target language hud_translations.json</param>
    public static void SyncHudJson(string engPath, string targetPath)
    {
        if (!File.Exists(engPath)) return;
        SyncHudJsonContent(SafeReadAllText(engPath), targetPath);
    }

    internal static void SyncHudJsonContent(string engJson, string targetPath)
    {
        if (string.IsNullOrEmpty(engJson)) return;

        try
        {
            JToken engToken = JToken.Parse(engJson);
            JToken targetToken = File.Exists(targetPath) ? JToken.Parse(SafeReadAllText(targetPath)) : null;

            bool dirty = false;

            if (engToken is JObject engObj)
            {
                JObject targetObj = targetToken as JObject ?? new JObject();

                foreach (var prop in engObj.Properties())
                {
                    if (targetObj[prop.Name] == null)
                    {
                        targetObj[prop.Name] = prop.Value.DeepClone();
                        dirty = true;
                    }
                    else if (prop.Value is JObject engSub && targetObj[prop.Name] is JObject targetSub)
                    {
                        foreach (var subProp in engSub.Properties())
                        {
                            if (targetSub[subProp.Name] == null || string.IsNullOrEmpty(targetSub[subProp.Name]?.ToString()))
                            {
                                targetSub[subProp.Name] = subProp.Value.DeepClone();
                                dirty = true;
                            }
                        }
                    }
                    else if (prop.Value.Type == JTokenType.String && string.IsNullOrEmpty(targetObj[prop.Name]?.ToString()))
                    {
                        targetObj[prop.Name] = prop.Value;
                        dirty = true;
                    }
                }

                if (dirty || !File.Exists(targetPath))
                {
                    SafeWriteAllText(targetPath, targetObj.ToString(Formatting.Indented));
                }
            }
            else if (engToken is JArray)
            {
                if (!File.Exists(targetPath))
                {
                    SafeWriteAllText(targetPath, engJson);
                }
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[SyncHudJson] Failed syncing '{Path.GetFileName(targetPath)}': {ex.Message}");
        }
    }

    private static void SyncEnumJsonContent(string engJson, string targetPath)
    {
        if (string.IsNullOrEmpty(engJson)) return;

        var engEnum = JsonConvert.DeserializeObject<Dictionary<int, string>>(engJson) ?? new();
        var targetEnum = new Dictionary<int, string>();

        if (File.Exists(targetPath))
        {
            try { targetEnum = JsonConvert.DeserializeObject<Dictionary<int, string>>(SafeReadAllText(targetPath)) ?? new(); } catch { }
        }

        bool dirty = false;
        foreach (var kvp in engEnum)
        {
            if (!targetEnum.ContainsKey(kvp.Key) || string.IsNullOrEmpty(targetEnum[kvp.Key]))
            {
                targetEnum[kvp.Key] = kvp.Value;
                dirty = true;
            }
        }

        if (dirty || !File.Exists(targetPath))
        {
            var sorted = targetEnum.OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value);
            SafeWriteAllText(targetPath, JsonConvert.SerializeObject(sorted, Formatting.Indented));
        }
    }

    private static void SyncStructJsonContent(string engJson, string targetPath)
    {
        if (string.IsNullOrEmpty(engJson)) return;

        var engStruct = JsonConvert.DeserializeObject<Dictionary<string, string>>(engJson) ?? new(StringComparer.Ordinal);
        var targetStruct = new Dictionary<string, string>(StringComparer.Ordinal);

        if (File.Exists(targetPath))
        {
            try
            {
                var loaded = JsonConvert.DeserializeObject<Dictionary<string, string>>(SafeReadAllText(targetPath));
                if (loaded != null)
                    targetStruct = new Dictionary<string, string>(loaded, StringComparer.Ordinal);
            }
            catch { }
        }

        bool dirty = false;
        foreach (var kvp in engStruct)
        {
            if (!targetStruct.TryGetValue(kvp.Key, out var existing) || string.IsNullOrEmpty(existing))
            {
                targetStruct[kvp.Key] = kvp.Value;
                dirty = true;
            }
        }

        if (dirty || !File.Exists(targetPath))
        {
            var sorted = targetStruct
                .OrderBy(x => x.Key, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
            SafeWriteAllText(targetPath, JsonConvert.SerializeObject(sorted, Formatting.Indented));
        }
    }
}