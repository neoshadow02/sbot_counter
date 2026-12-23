// =============================================================================
// Streamer.bot Counter System (sbot_counter) - Core Engine & WPF Settings GUI
// Version: 2.0.0-dev
// Author: NEoShadow02
// Repository: https://github.com/neoshadow02/sbot_counter
// Compatible with: C# 7.3 / .NET Framework 4.8 (Streamer.bot v1.0.7+)
// Required References:
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll
//   - .\Newtonsoft.Json.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    private const string ScriptVersion = "2.1.1";
    private const string DefaultUpdateChannel = "dev";
    private const string LogTag = "[Counter]";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_counter";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevCommitUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits/dev";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevBranchUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/tree/dev";
    private const string GitHubDevCommitsListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits?sha=dev&per_page=20";
    private const string GitHubReleasesListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases?per_page=15";
    private const string GitHubDevCommitsWebUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits/dev";
    private const string GitHubReleasesWebUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";
    private const bool RequireSha256Verification = true; // Strict supply-chain integrity check against SHA256SUMS
    private const string Sha256SumsFileName = "SHA256SUMS";
    private const int MaxSha256SumsBytes = 64 * 1024;

    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginDataFolderName = "data";
    private const string PluginBackupsFolderName = "backups";
    private const string PluginSettingsFileName = "settings.json";
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_COUNTER_GITHUB_TOKEN";

    private const int MaxSettingsBackups = 10;
    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 8000;
    private const int UpdateDownloadTimeoutMs = 15000;
    private const int DefaultDeleteConfirmSeconds = 60;
    private const int MaxChatMessageLength = 490;
    private const int MaxCounterNameLength = 48;
    private const int MaxCategoryLength = 64;
    private const int MaxReleaseJsonBytes = 512 * 1024;             // 512 KB
    private const int MaxChangelogJsonBytes = 512 * 1024;           // 512 KB
    private const int MaxImportDownloadBytes = 2 * 1024 * 1024;     // 2 MB
    private const int MaxImportDecompressedBytes = 4 * 1024 * 1024; // 4 MB (zip-bomb protection)

    // Reserved exclusively for Counter JSON persisted globals (read by overlays such as sbot_overlay_zelda)
    private const string CounterDataPrefix = "COUNTER_";

    // Reserved for internal settings, i18n, registry, and updater globals (never collides with COUNTER_* overlay JSONs)
    private const string GlobalPrefix = "sbot_counter_";
    private const string LegacyGlobalPrefix = "SBOT_COUNTER_";
    private const string VarPendingDeletePrefix = GlobalPrefix + "pending_delete_";
    private const string VarLanguage = GlobalPrefix + "counterLanguage";
    private const string VarCheckForUpdates = GlobalPrefix + "counterCheckForUpdates";
    private const string VarUpdateNotifyChat = GlobalPrefix + "counterUpdateNotifyChat";
    private const string VarUpdateChannel = GlobalPrefix + "counterUpdateChannel";
    private const string VarAllowNegative = GlobalPrefix + "counterAllowNegative";
    private const string VarDeleteConfirmSeconds = GlobalPrefix + "counterDeleteConfirmSeconds";
    private const string VarScriptVersion = GlobalPrefix + "script_version";
    private const string VarLatestVersion = GlobalPrefix + "latest_version";
    private const string VarUpdateAvailable = GlobalPrefix + "update_available";
    private const string VarLastUpdateCheckIso = GlobalPrefix + "last_update_check_iso";
    private const string VarLastManualUpdateIso = GlobalPrefix + "last_manual_update_iso";
    private const string VarInstalledDevSha = GlobalPrefix + "installed_dev_sha";
    private const string VarLatestDevSha = GlobalPrefix + "latest_dev_sha";
    private const string VarKnownCounters = GlobalPrefix + "known_counters";

    private static readonly object StateLock = new object();
    private static readonly object UiLock = new object();
    private static Window ActiveSettingsWindow;
    private static CounterSettings CachedSettings;
    private static DateTime CachedSettingsWriteUtc = DateTime.MinValue;
    private static string CachedSettingsPath = "";
    private static readonly Dictionary<string, List<ChangelogEntry>> ChangelogCache = new Dictionary<string, List<ChangelogEntry>>(StringComparer.OrdinalIgnoreCase);

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private static readonly Regex SanitizeNameRegex = new Regex(
        @"[^a-zA-Z0-9]",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictTagNameRegex = new Regex(
        @"^[vV]?\d+\.\d+(?:\.\d+){0,2}(?:-[0-9A-Za-z.-]+)?$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCleanVersionRegex = new Regex(
        @"^\d+\.\d+(?:\.\d+){0,2}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCommitShaRegex = new Regex(
        @"^[0-9a-fA-F]{7,64}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictUpdateFolderNameRegex = new Regex(
        @"^(?:\d+\.\d+(?:\.\d+){0,2}|dev-[0-9a-fA-F]{7,12})$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly string[] CustomMessageKeys = new string[]
    {
        "counterMsgStatus",
        "counterMsgUpdated",
        "counterMsgVisibilityChanged",
        "counterMsgVisibilityChangedAll",
        "counterMsgStateVisible",
        "counterMsgStateHidden",
        "counterMsgCreated",
        "counterMsgAlreadyExists",
        "counterMsgNotFound",
        "counterMsgDeleteConfirm",
        "counterMsgDeleted",
        "counterMsgPermissionDenied",
        "counterMsgInvalidNumber",
        "counterMsgNegativeNotAllowed",
        "counterMsgSetSyntax",
        "counterMsgUnknownAction",
        "counterMsgError",
        "counterMsgUpdateAvailable",
        "counterMsgUpdateUpToDate",
        "counterMsgUpdateCheckFailed",
        "counterMsgUpdateDenied",
        "counterMsgUpdateDownloadSuccess",
        "counterMsgUpdateDownloadFileOnly",
        "counterMsgUpdateDownloadFailed",
        "counterMsgUpdateDownloadDenied"
    };

    // =========================================================================
    // SETTINGS MODEL (data\settings.json)
    // =========================================================================
    public class CounterSettings
    {
        public string DefaultAction { get; set; } = "status";
        public bool AllowNegative { get; set; } = true;
        public int DeleteConfirmSeconds { get; set; } = DefaultDeleteConfirmSeconds;
        public bool BroadcastWebSocketEvents { get; set; } = true;

        public string PlusMinRights { get; set; } = "Moderator";
        public string MinusMinRights { get; set; } = "Moderator";
        public string SetMinRights { get; set; } = "Moderator";
        public string CreateMinRights { get; set; } = "Moderator";
        public string DeleteMinRights { get; set; } = "Moderator";
        public string ShowMinRights { get; set; } = "Moderator";
        public string HideMinRights { get; set; } = "Moderator";

        public string Language { get; set; } = "";
        public Dictionary<string, string> CustomMessages { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public string UpdateChannel { get; set; } = DefaultUpdateChannel;
        public bool CheckForUpdates { get; set; } = true;
        public bool UpdateNotifyChat { get; set; } = true;
        public bool DebugMode { get; set; } = false;

        public static CounterSettings CreateDefaults()
        {
            return new CounterSettings();
        }

        public CounterSettings Clone()
        {
            var copy = new CounterSettings
            {
                DefaultAction = DefaultAction,
                AllowNegative = AllowNegative,
                DeleteConfirmSeconds = DeleteConfirmSeconds,
                BroadcastWebSocketEvents = BroadcastWebSocketEvents,
                PlusMinRights = PlusMinRights,
                MinusMinRights = MinusMinRights,
                SetMinRights = SetMinRights,
                CreateMinRights = CreateMinRights,
                DeleteMinRights = DeleteMinRights,
                ShowMinRights = ShowMinRights,
                HideMinRights = HideMinRights,
                Language = Language,
                UpdateChannel = UpdateChannel,
                CheckForUpdates = CheckForUpdates,
                UpdateNotifyChat = UpdateNotifyChat,
                DebugMode = DebugMode,
                CustomMessages = new Dictionary<string, string>(StringComparer.Ordinal)
            };
            if (CustomMessages != null)
            {
                foreach (var kv in CustomMessages)
                {
                    if (!string.IsNullOrEmpty(kv.Key))
                        copy.CustomMessages[kv.Key] = kv.Value ?? "";
                }
            }
            return copy;
        }
    }

    // =========================================================================
    // MAIN ENTRY POINT: Counter Command Execution
    // Returns true on 'status' and '+/-/=' so downstream sub-actions (sound/OBS) run.
    // Returns false on 'create', 'delete', 'show', 'hide', denied, or error.
    // =========================================================================
    public bool Execute()
    {
        try
        {
            CounterSettings settings = LoadSettings();
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            // Scheduled 24h update check runs outside StateLock so HTTP never blocks counter state
            TryRunScheduledUpdateCheck(lang);

            string rawCommand = GetArgString("command");
            string explicitName = GetArgString("COUNTER_name");
            if (string.IsNullOrEmpty(explicitName))
                explicitName = GetArgString("counterName");

            string rawCounterName = !string.IsNullOrEmpty(explicitName)
                ? explicitName
                : rawCommand.TrimStart('!');

            string counterName = SanitizeCounterName(rawCounterName);
            if (string.IsNullOrEmpty(counterName))
            {
                CPH.LogWarn($"{LogTag} Execute aborted: empty counter name (command/COUNTER_name missing).");
                return false;
            }

            string rawInput = GetArgString("rawInput");
            string[] parts = rawInput.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            string firstArg = parts.Length > 0 ? parts[0] : "";

            // Fallback to default action when no parameter was passed
            if (string.IsNullOrEmpty(firstArg))
            {
                string defaultAction = GetArgString("COUNTER_default_action");
                if (string.IsNullOrEmpty(defaultAction))
                    defaultAction = settings.DefaultAction;
                if (string.IsNullOrEmpty(defaultAction))
                    defaultAction = "status";

                parts = defaultAction.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                firstArg = parts.Length > 0 ? parts[0] : "status";
            }

            // Support compact math syntax like "+5", "-2", "=10"
            string compactOperand = null;
            if (firstArg.Length > 1 && (firstArg[0] == '+' || firstArg[0] == '-' || firstArg[0] == '='))
            {
                string rest = firstArg.Substring(1);
                if (int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int _))
                {
                    compactOperand = rest;
                    firstArg = firstArg.Substring(0, 1);
                }
            }

            string twitchCategory = GetCurrentTwitchCategory();
            LogDebug($"Execute: counter='{counterName}', action='{firstArg}', category='{twitchCategory}'");

            lock (StateLock)
            {
                // 1. CREATE
                if (string.Equals(firstArg, "create", StringComparison.OrdinalIgnoreCase))
                {
                    return HandleCreate(counterName, parts, twitchCategory, lang, settings);
                }

                // 2. SHOW / HIDE (supports current default, explicit category, 'global'/'general', or 'all'/'alle')
                if (string.Equals(firstArg, "show", StringComparison.OrdinalIgnoreCase))
                {
                    return HandleVisibility(counterName, parts, true, twitchCategory, lang, settings);
                }
                if (string.Equals(firstArg, "hide", StringComparison.OrdinalIgnoreCase))
                {
                    return HandleVisibility(counterName, parts, false, twitchCategory, lang, settings);
                }

                // Resolve existing counter (Specific for current category first, then Global)
                string targetVarName = ResolveVarName(counterName, twitchCategory, out Dictionary<string, object> counter);
                if (counter == null || string.IsNullOrEmpty(targetVarName))
                {
                    LogDebug($"Counter '{counterName}' not found (category='{twitchCategory}').");
                    SafeSendMessage(Msg("counterMsgNotFound", lang)
                        .Replace("%name%", counterName)
                        .Replace("%category%", twitchCategory));
                    return false;
                }

                // 3. STATUS
                if (string.Equals(firstArg, "status", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(firstArg))
                {
                    SetOutputArguments(counter);
                    int currentVal = GetCounterAmount(counter);
                    LogDebug($"Status '{counterName}' (var='{targetVarName}'): amount={currentVal}, type='{GetCounterField(counter, "Type", "Global")}'");
                    SafeSendMessage(Msg("counterMsgStatus", lang)
                        .Replace("%name%", GetCounterField(counter, "Name", counterName))
                        .Replace("%category%", GetCounterField(counter, "Category", "General"))
                        .Replace("%type%", GetCounterField(counter, "Type", "Global"))
                        .Replace("%amount%", currentVal.ToString(CultureInfo.InvariantCulture)));
                    return true;
                }

                // 4. DELETE (Two-step confirmation with expiry)
                if (string.Equals(firstArg, "delete", StringComparison.OrdinalIgnoreCase))
                {
                    LogDebug($"Delete requested for '{counterName}' (var='{targetVarName}').");
                    return HandleDelete(targetVarName, counterName, counter, lang, settings);
                }

                // 5. MATH OPERATORS (+, -, =)
                if (firstArg == "+" || firstArg == "-" || firstArg == "=")
                {
                    LogDebug($"Math operator '{firstArg}' on '{counterName}' (var='{targetVarName}', compactOperand='{compactOperand}').");
                    return HandleMathOperator(targetVarName, counterName, counter, firstArg, parts, compactOperand, lang, settings);
                }

                LogDebug($"Unknown action '{firstArg}' for counter '{counterName}'.");

                SafeSendMessage(Msg("counterMsgUnknownAction", lang)
                    .Replace("%name%", counterName)
                    .Replace("%action%", StripControlChars(firstArg)));
                return false;
            }
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in Execute: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(Msg("counterMsgError", GetStoredLanguageFast()));
            return false;
        }
    }

    private bool HandleCreate(string counterName, string[] parts, string twitchCategory, string lang, CounterSettings settings)
    {
        if (!CheckPermission("COUNTER_create_min_rights", settings.CreateMinRights, lang))
            return false;

        string explicitCategory = parts.Length > 1
            ? string.Join(" ", parts, 1, parts.Length - 1).Trim()
            : "";

        bool forceGlobal = string.Equals(explicitCategory, "global", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(explicitCategory, "general", StringComparison.OrdinalIgnoreCase);

        string inputCategory = !string.IsNullOrEmpty(explicitCategory) ? explicitCategory : twitchCategory;
        bool isSpecific = !forceGlobal &&
                          !string.Equals(inputCategory, "General", StringComparison.OrdinalIgnoreCase);

        string type = isSpecific ? "Specific" : "Global";
        string category = isSpecific ? TruncateString(inputCategory, MaxCategoryLength) : "General";
        string varName = BuildVarName(counterName, type, category);

        if (!string.IsNullOrEmpty(CPH.GetGlobalVar<string>(varName, true)))
        {
            RegisterKnownCounter(varName);
            SafeSendMessage(Msg("counterMsgAlreadyExists", lang)
                .Replace("%name%", counterName)
                .Replace("%category%", category)
                .Replace("%type%", type));
            return false;
        }

        var newCounter = new Dictionary<string, object>
        {
            { "Visible", true },
            { "Name", counterName },
            { "Type", type },
            { "Category", category },
            { "Amount", 0 }
        };

        SaveCounter(varName, newCounter);
        SetOutputArguments(newCounter);
        BroadcastCounterEvent("create", newCounter);

        SafeSendMessage(Msg("counterMsgCreated", lang)
            .Replace("%name%", counterName)
            .Replace("%type%", type)
            .Replace("%category%", category)
            .Replace("%amount%", "0"));
        return false; // Stop downstream sub-actions (e.g. sound/notification) on create
    }

    private bool HandleVisibility(string counterName, string[] parts, bool visible, string twitchCategory, string lang, CounterSettings settings)
    {
        string permArg = visible ? "COUNTER_show_min_rights" : "COUNTER_hide_min_rights";
        string permDefault = visible ? settings.ShowMinRights : settings.HideMinRights;
        if (!CheckPermission(permArg, permDefault, lang))
            return false;

        string explicitTarget = parts.Length > 1
            ? string.Join(" ", parts, 1, parts.Length - 1).Trim()
            : "";

        // 1. Default (no parameter): current Twitch category first, fallback to Global
        if (string.IsNullOrEmpty(explicitTarget))
        {
            string resolvedVar = ResolveVarName(counterName, twitchCategory, out Dictionary<string, object> resolvedCounter);
            if (resolvedCounter == null || string.IsNullOrEmpty(resolvedVar))
            {
                SafeSendMessage(Msg("counterMsgNotFound", lang)
                    .Replace("%name%", counterName)
                    .Replace("%category%", twitchCategory));
                return false;
            }

            SetVisibility(resolvedVar, counterName, resolvedCounter, visible, lang);
            SetOutputArguments(resolvedCounter);
            return false;
        }

        // 2. All variants of this counter (Global + all Specific categories)
        if (string.Equals(explicitTarget, "all", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(explicitTarget, "alle", StringComparison.OrdinalIgnoreCase))
        {
            List<KeyValuePair<string, Dictionary<string, object>>> matches = FindAllCountersForName(counterName);
            if (matches.Count == 0)
            {
                SafeSendMessage(Msg("counterMsgNotFound", lang)
                    .Replace("%name%", counterName)
                    .Replace("%category%", explicitTarget));
                return false;
            }

            string currentSpecVar = BuildVarName(counterName, "Specific", twitchCategory);
            string globalVar = BuildVarName(counterName, "Global", "General");
            Dictionary<string, object> preferredOutput = null;
            Dictionary<string, object> globalOutput = null;

            for (int i = 0; i < matches.Count; i++)
            {
                string varName = matches[i].Key;
                Dictionary<string, object> data = matches[i].Value;
                data["Visible"] = visible;
                SaveCounter(varName, data);
                BroadcastCounterEvent("visibility", data);

                if (string.Equals(varName, currentSpecVar, StringComparison.OrdinalIgnoreCase))
                    preferredOutput = data;
                else if (string.Equals(varName, globalVar, StringComparison.OrdinalIgnoreCase))
                    globalOutput = data;
            }

            SetOutputArguments(preferredOutput ?? globalOutput ?? matches[0].Value);

            string stateText = visible ? Msg("counterMsgStateVisible", lang) : Msg("counterMsgStateHidden", lang);
            SafeSendMessage(Msg("counterMsgVisibilityChangedAll", lang)
                .Replace("%name%", counterName)
                .Replace("%count%", matches.Count.ToString(CultureInfo.InvariantCulture))
                .Replace("%state%", stateText));
            return false;
        }

        // 3. Explicit Global counter
        if (string.Equals(explicitTarget, "global", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(explicitTarget, "general", StringComparison.OrdinalIgnoreCase))
        {
            string globalVarName = BuildVarName(counterName, "Global", "General");
            Dictionary<string, object> globalCounter = GetCounter(globalVarName);
            if (globalCounter == null)
            {
                SafeSendMessage(Msg("counterMsgNotFound", lang)
                    .Replace("%name%", counterName)
                    .Replace("%category%", "General"));
                return false;
            }

            SetVisibility(globalVarName, counterName, globalCounter, visible, lang);
            SetOutputArguments(globalCounter);
            return false;
        }

        // 4. Explicit category-specific counter (exact lookup + case-insensitive fallback)
        string targetCategory = TruncateString(explicitTarget, MaxCategoryLength);
        string specificVarName = BuildVarName(counterName, "Specific", targetCategory);
        Dictionary<string, object> specificCounter = GetCounter(specificVarName);
        string matchedVarName = specificVarName;

        if (specificCounter == null)
        {
            List<KeyValuePair<string, Dictionary<string, object>>> allForName = FindAllCountersForName(counterName);
            for (int i = 0; i < allForName.Count; i++)
            {
                string candidateVar = allForName[i].Key;
                Dictionary<string, object> candidateData = allForName[i].Value;
                if (string.Equals(candidateVar, specificVarName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(GetCounterField(candidateData, "Category", ""), targetCategory, StringComparison.OrdinalIgnoreCase))
                {
                    matchedVarName = candidateVar;
                    specificCounter = candidateData;
                    break;
                }
            }
        }

        if (specificCounter == null)
        {
            SafeSendMessage(Msg("counterMsgNotFound", lang)
                .Replace("%name%", counterName)
                .Replace("%category%", targetCategory));
            return false;
        }

        SetVisibility(matchedVarName, counterName, specificCounter, visible, lang);
        SetOutputArguments(specificCounter);
        return false;
    }

    private bool HandleDelete(string targetVarName, string counterName, Dictionary<string, object> counter, string lang, CounterSettings settings)
    {
        if (!CheckPermission("COUNTER_delete_min_rights", settings.DeleteMinRights, lang))
            return false;

        int confirmWindowSec = GetConfigInt("counterDeleteConfirmSeconds", VarDeleteConfirmSeconds, settings.DeleteConfirmSeconds, 5, 300);
        string pendingKey = VarPendingDeletePrefix + targetVarName;
        string pendingIso = GetGlobalStringRawNonPersisted(pendingKey);
        DateTime nowUtc = GetUtcNow();

        bool hasValidPending = TryParseIsoUtc(pendingIso, out DateTime pendingTimeUtc) &&
                               (nowUtc - pendingTimeUtc).TotalSeconds >= 0 &&
                               (nowUtc - pendingTimeUtc).TotalSeconds <= confirmWindowSec;

        string category = GetCounterField(counter, "Category", "General");

        if (hasValidPending)
        {
            CPH.UnsetGlobalVar(targetVarName, true);
            CPH.UnsetGlobalVar(pendingKey, false);
            UnregisterKnownCounter(targetVarName);
            BroadcastCounterEvent("delete", counter);

            SafeSendMessage(Msg("counterMsgDeleted", lang)
                .Replace("%name%", counterName)
                .Replace("%category%", category));
        }
        else
        {
            CPH.SetGlobalVar(pendingKey, nowUtc.ToString("o", CultureInfo.InvariantCulture), false);
            SafeSendMessage(Msg("counterMsgDeleteConfirm", lang)
                .Replace("%name%", counterName)
                .Replace("%category%", category)
                .Replace("%seconds%", confirmWindowSec.ToString(CultureInfo.InvariantCulture)));
        }

        SetOutputArguments(counter);
        return false; // Stop downstream sub-actions on delete
    }

    private bool HandleMathOperator(
        string targetVarName,
        string counterName,
        Dictionary<string, object> counter,
        string op,
        string[] parts,
        string compactOperand,
        string lang,
        CounterSettings settings)
    {
        string requiredRight = "Moderator";
        if (op == "+") requiredRight = GetArgOrDefault("COUNTER_plus_min_rights", settings.PlusMinRights);
        else if (op == "-") requiredRight = GetArgOrDefault("COUNTER_minus_min_rights", settings.MinusMinRights);
        else if (op == "=") requiredRight = GetArgOrDefault("COUNTER_set_min_rights", settings.SetMinRights);

        if (!CheckPermissionCustom(requiredRight, lang))
            return false;

        string operandStr = compactOperand;
        if (operandStr == null && parts.Length > 1)
            operandStr = parts[1];

        int value = 1;
        if (operandStr != null)
        {
            if (!int.TryParse(operandStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                SafeSendMessage(Msg("counterMsgInvalidNumber", lang)
                    .Replace("%name%", counterName));
                return false;
            }
        }
        else if (op == "=")
        {
            SafeSendMessage(Msg("counterMsgSetSyntax", lang)
                .Replace("%name%", counterName));
            return false;
        }

        int currentAmount = GetCounterAmount(counter);
        long computed = currentAmount;

        switch (op)
        {
            case "+":
                computed = (long)currentAmount + (long)value;
                break;
            case "-":
                computed = (long)currentAmount - (long)value;
                break;
            case "=":
                computed = value;
                break;
        }

        if (computed > int.MaxValue) computed = int.MaxValue;
        if (computed < int.MinValue) computed = int.MinValue;

        bool allowNegative = IsConfigBoolTrue("counterAllowNegative", VarAllowNegative, settings.AllowNegative);
        if (!allowNegative && computed < 0)
        {
            SafeSendMessage(Msg("counterMsgNegativeNotAllowed", lang)
                .Replace("%name%", counterName));
            return false;
        }

        int newAmount = (int)computed;
        counter["Amount"] = newAmount;
        SaveCounter(targetVarName, counter);
        SetOutputArguments(counter);
        BroadcastCounterEvent("update", counter);

        SafeSendMessage(Msg("counterMsgUpdated", lang)
            .Replace("%name%", counterName)
            .Replace("%category%", GetCounterField(counter, "Category", "General"))
            .Replace("%type%", GetCounterField(counter, "Type", "Global"))
            .Replace("%oldAmount%", currentAmount.ToString(CultureInfo.InvariantCulture))
            .Replace("%newAmount%", newAmount.ToString(CultureInfo.InvariantCulture)));
        return true; // Allow downstream sub-actions (e.g. sound, OBS notification) to run
    }

    // =========================================================================
    // ENTRY POINT: SETTINGS GUI (Native WPF + XAML Dark Mode on STA Thread)
    // =========================================================================
    public bool OpenSettingsGui()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            LoadSettings();

            lock (UiLock)
            {
                if (ActiveSettingsWindow != null)
                {
                    try
                    {
                        ActiveSettingsWindow.Dispatcher.Invoke((Action)delegate
                        {
                            if (ActiveSettingsWindow.WindowState == WindowState.Minimized)
                                ActiveSettingsWindow.WindowState = WindowState.Normal;
                            ActiveSettingsWindow.Activate();
                            ActiveSettingsWindow.Topmost = true;
                            ActiveSettingsWindow.Topmost = false;
                        });
                        return true;
                    }
                    catch
                    {
                        ActiveSettingsWindow = null;
                    }
                }
            }

            var uiThread = new Thread(RunSettingsGuiThread);
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.IsBackground = true;
            uiThread.Start();
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error opening Settings GUI: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // STREAMER.BOT BROADCASTER / ROLE PERMISSION HELPERS (Defense-in-Depth)
    // NOTE: Streamer.bot Twitch 'Command Triggered' does NOT populate %isBroadcaster%!
    //       Always check role=4, %broadcastUserId%/%broadcastUserName%/%broadcastUser%,
    //       and CPH.TwitchGetBroadcaster() fallback (while blocking Shared Chat guests).
    // =========================================================================
    private bool IsCurrentUserBroadcaster()
    {
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        // 1. Explicit boolean flags (YouTube isOwner, custom/test triggers)
        if (IsArgTrue("isBroadcaster") || IsArgTrue("isOwner") || IsArgTrue("isChannelOwner") || IsArgTrue("isTwitchBroadcaster"))
            return true;

        // 2. Streamer.bot Twitch/Kick role argument (4 = Broadcaster, 3 = Moderator, 2 = VIP, 1 = Viewer)
        string role = GetArgString("role");
        if (role == "4" || string.Equals(role, "broadcaster", StringComparison.OrdinalIgnoreCase))
            return true;

        // 3. Streamer.bot Command Triggered broadcaster variables (%broadcastUserId%, %broadcastUserName%, %broadcastUser%)
        string userId = GetArgString("userId");
        string userLogin = GetArgString("userName");
        string userDisplay = GetArgString("user");
        string effectiveLogin = !string.IsNullOrEmpty(userLogin) ? userLogin : userDisplay;

        string bcId = GetArgString("broadcastUserId");
        string bcLogin = GetArgString("broadcastUserName");
        string bcDisplay = GetArgString("broadcastUser");

        if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bcId))
            return string.Equals(userId, bcId, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(effectiveLogin) && !string.IsNullOrEmpty(bcLogin))
            return string.Equals(effectiveLogin, bcLogin, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bcDisplay))
            return string.Equals(userDisplay, bcDisplay, StringComparison.OrdinalIgnoreCase);

        // 4. Fallback: query connected Twitch broadcaster directly via CPH.TwitchGetBroadcaster()
        return IsConnectedTwitchBroadcaster(userId, effectiveLogin, userDisplay);
    }

    protected virtual bool IsConnectedTwitchBroadcaster(string userId, string userLogin, string userDisplay)
    {
        try
        {
            string source = GetArgString("commandSource").ToLowerInvariant();
            if (!string.IsNullOrEmpty(source) && source != "twitch" && source != "twitchwhisper" && source != "whisper")
                return false;

            var bc = CPH.TwitchGetBroadcaster();
            if (bc == null)
                return false;

            if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bc.UserId))
                return string.Equals(userId, bc.UserId, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userLogin) && !string.IsNullOrEmpty(bc.UserLogin))
                return string.Equals(userLogin, bc.UserLogin, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bc.UserName))
                return string.Equals(userDisplay, bc.UserName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} TwitchGetBroadcaster fallback failed: {SanitizeLogText(ex.Message)}");
        }
        return false;
    }

    private bool IsCurrentUserMod()
    {
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        if (IsArgTrue("isMod") || IsArgTrue("isModerator"))
            return true;

        string role = GetArgString("role");
        return role == "3" ||
               string.Equals(role, "moderator", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "mod", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsCurrentUserVip()
    {
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        if (IsArgTrue("isVip"))
            return true;

        string role = GetArgString("role");
        return role == "2" || string.Equals(role, "vip", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsCurrentUserSub()
    {
        if (IsArgTrue("isFromSharedChatGuest"))
            return false;

        return IsArgTrue("isSubscribed") || IsArgTrue("isSubscriber") || IsArgTrue("isSub");
    }

    private bool HasBroadcasterPermission(out string userName)
    {
        string userId = GetArgString("userId");
        userName = GetArgString("user");
        if (string.IsNullOrEmpty(userName))
            userName = GetArgString("userName");

        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        return IsCurrentUserBroadcaster() || isDirectEditorTest;
    }

    private int GetUserLevel()
    {
        string userId = GetArgString("userId");
        string userName = GetArgString("user");
        if (string.IsNullOrEmpty(userName))
            userName = GetArgString("userName");

        bool isDirectEditorTest = string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(userName);
        if (isDirectEditorTest || IsCurrentUserBroadcaster()) return 4;
        if (IsCurrentUserMod()) return 3;
        if (IsCurrentUserVip()) return 2;
        if (IsCurrentUserSub()) return 1;
        return 0;
    }

    private bool CheckPermission(string argKey, string defaultRight, string lang)
    {
        string requiredRight = GetArgOrDefault(argKey, defaultRight);
        return CheckPermissionCustom(requiredRight, lang);
    }

    private bool CheckPermissionCustom(string requiredRight, string lang)
    {
        int userLevel = GetUserLevel();
        int requiredLevel = ParseRightLevel(requiredRight);

        if (userLevel < requiredLevel)
        {
            string user = GetArgString("user");
            if (string.IsNullOrEmpty(user)) user = GetArgString("userName");
            SafeSendMessage(Msg("counterMsgPermissionDenied", lang)
                .Replace("%user%", SanitizeUserName(user))
                .Replace("%requiredRight%", StripControlChars(requiredRight)));
            return false;
        }
        return true;
    }

    private int ParseRightLevel(string right)
    {
        if (string.IsNullOrWhiteSpace(right)) return 0;
        switch (right.Trim().ToLowerInvariant())
        {
            case "broadcaster":
            case "streamer":
            case "owner":
                return 4;
            case "moderator":
            case "mod":
                return 3;
            case "vip":
                return 2;
            case "subscriber":
            case "sub":
                return 1;
            default:
                return 0;
        }
    }

    // =========================================================================
    // UPDATE CHECKER & 1-CLICK DOWNLOADER (Dual-Channel: stable/dev + Rollback)
    // =========================================================================

    // ENTRY POINT: Streamer.bot Started trigger (optional)
    public bool CheckForUpdate()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            CounterSettings settings = LoadSettings();
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            if (!IsConfigBoolTrue("counterCheckForUpdates", VarCheckForUpdates, settings.CheckForUpdates))
                return true;

            RunUpdateCheck(lang, isManualCommand: false, channelOverride: null);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in CheckForUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // ENTRY POINT: Manual Check (!counterUpdate [stable|dev] - Broadcaster only)
    public bool CheckUpdateManual()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string rawInput = GetArgString("rawInput");
            string lowerInput = rawInput.ToLowerInvariant();
            string[] tokens = lowerInput.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0 && (tokens[0] == "get" || tokens[0] == "getupdate" || tokens[0] == "download"))
            {
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport, out string dlChannel);
                bool allowDowngrade = string.Equals(dlChannel, "stable", StringComparison.OrdinalIgnoreCase);
                HandleGetUpdateCommand(lang, forceDownload, fullImport, dlChannel, allowDowngrade);
                return true;
            }

            if (!HasBroadcasterPermission(out string userName))
            {
                SafeSendMessage(Msg("counterMsgUpdateDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (IsManualUpdateRateLimited())
            {
                CPH.LogInfo($"{LogTag} Manual update check throttled (cooldown active).");
                return true;
            }

            ParseUpdateDownloadFlags(rawInput, out bool _, out bool _, out string channelOverride);
            SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
            RunUpdateCheck(lang, isManualCommand: true, channelOverride: channelOverride);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in CheckUpdateManual: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // ENTRY POINT: 1-Click Download (!counterGetUpdate [force] [full] [stable|dev] - Broadcaster only)
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport, out string channelOverride);
            bool allowDowngrade = string.Equals(channelOverride, "stable", StringComparison.OrdinalIgnoreCase);
            HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride, allowDowngrade);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    private string NormalizeUpdateChannel(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DefaultUpdateChannel;
        string s = raw.Trim().ToLowerInvariant();
        if (s == "stable" || s == "release" || s == "main") return "stable";
        if (s == "dev" || s == "beta") return "dev";
        return DefaultUpdateChannel;
    }

    private string GetEffectiveUpdateChannel(string channelOverride = null)
    {
        if (!string.IsNullOrWhiteSpace(channelOverride))
            return NormalizeUpdateChannel(channelOverride);

        string argChan = GetArgString("counterUpdateChannel");
        if (!string.IsNullOrWhiteSpace(argChan))
            return NormalizeUpdateChannel(argChan);

        CounterSettings settings = LoadSettings();
        if (HasSettingsFile())
            return NormalizeUpdateChannel(settings.UpdateChannel);

        string globalChan = GetGlobalStringRaw(VarUpdateChannel);
        if (!string.IsNullOrWhiteSpace(globalChan))
            return NormalizeUpdateChannel(globalChan);

        return NormalizeUpdateChannel(settings.UpdateChannel);
    }

    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport, out string channelOverride)
    {
        forceDownload = false;
        fullImport = false;
        channelOverride = null;
        if (string.IsNullOrWhiteSpace(rawInput)) return;

        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
            else if (p == "stable" || p == "dev") channelOverride = p;
        }
    }

    private class UpdateCheckResult
    {
        public bool Success;
        public string Channel = DefaultUpdateChannel;
        public bool UpdateAvailable;
        public string LatestVersion = "";
        public string DisplayVersion = "";
        public string RefForRaw = "";
        public string FolderName = "";
        public string ReleaseUrl = "";
        public string ShortSha = "";
        public string ErrorMessage = "";
    }

    private UpdateCheckResult QueryUpdateInfo(string channelOverride = null)
    {
        string channel = GetEffectiveUpdateChannel(channelOverride);
        var res = new UpdateCheckResult { Channel = channel };

        try
        {
            if (channel == "dev")
            {
                string json = FetchLatestReleaseJson(GitHubDevCommitUrl, UpdateCheckTimeoutMs);
                if (string.IsNullOrEmpty(json))
                {
                    res.ErrorMessage = "Keine Antwort von GitHub (dev-Branch).";
                    return res;
                }

                JObject obj = JObject.Parse(json);
                string fullSha = obj["sha"] != null ? obj["sha"].ToString().Trim() : "";
                if (!IsSafeCommitSha(fullSha))
                {
                    res.ErrorMessage = "Ungültige Commit-SHA vom dev-Branch erhalten: '" + SanitizeLogText(fullSha) + "'.";
                    return res;
                }

                string shortSha = fullSha.Substring(0, 7).ToLowerInvariant();
                string htmlUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
                if (htmlUrl == GitHubReleasesFallbackUrl)
                    htmlUrl = GitHubDevBranchUrl;

                string installedSha = GetGlobalStringRaw(VarInstalledDevSha).Trim().ToLowerInvariant(); installedSha = ResolveInstalledDevShaWithFolderFallback(installedSha);
                bool updateAvailable = string.IsNullOrEmpty(installedSha) ||
                                       !installedSha.StartsWith(shortSha, StringComparison.OrdinalIgnoreCase);

                res.Success = true;
                res.UpdateAvailable = updateAvailable;
                res.LatestVersion = "dev-" + shortSha;
                res.DisplayVersion = ScriptVersion + " (" + shortSha + ")";
                res.RefForRaw = "dev";
                res.FolderName = "dev-" + shortSha;
                res.ShortSha = shortSha;
                res.ReleaseUrl = htmlUrl;

                SetVar(VarScriptVersion, ScriptVersion);
                SetVar(VarLatestDevSha, shortSha);
                SetVar(VarLatestVersion, "dev-" + shortSha);
                SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
                SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
                return res;
            }
            else
            {
                string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
                if (string.IsNullOrEmpty(json))
                {
                    res.ErrorMessage = "Keine Antwort von GitHub Releases.";
                    return res;
                }

                JObject obj = JObject.Parse(json);
                string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
                string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
                string cleanLatest = NormalizeVersionString(tagName);

                if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
                {
                    res.ErrorMessage = "Ungültiges tag_name '" + SanitizeLogText(tagName) + "'.";
                    return res;
                }

                bool updateAvailable = IsNewerVersion(ScriptVersion, tagName);

                res.Success = true;
                res.UpdateAvailable = updateAvailable;
                res.LatestVersion = cleanLatest;
                res.DisplayVersion = cleanLatest;
                res.RefForRaw = tagName;
                res.FolderName = cleanLatest;
                res.ReleaseUrl = releaseUrl;

                SetVar(VarScriptVersion, ScriptVersion);
                SetVar(VarLatestVersion, cleanLatest);
                SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
                SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
                return res;
            }
        }
        catch (Exception ex)
        {
            res.ErrorMessage = SanitizeLogText(ex.Message);
            return res;
        }
    }

    private class UpdateDownloadResult
    {
        public bool Success;
        public bool UpToDate;
        public bool CopiedToClipboard;
        public string Channel = DefaultUpdateChannel;
        public string FilePath = "";
        public string DisplayVersion = "";
        public string ReleaseUrl = "";
        public string ErrorMessage = "";
    }

    private UpdateDownloadResult ExecuteUpdateDownload(bool forceDownload, bool fullImport, string channelOverride, bool allowDowngrade)
    {
        var dl = new UpdateDownloadResult();
        UpdateCheckResult info = QueryUpdateInfo(channelOverride);
        dl.Channel = info.Channel;
        if (!info.Success)
        {
            dl.ErrorMessage = info.ErrorMessage;
            return dl;
        }

        dl.DisplayVersion = info.DisplayVersion;
        dl.ReleaseUrl = info.ReleaseUrl;

        if (!info.UpdateAvailable && !forceDownload && !allowDowngrade)
        {
            dl.UpToDate = true;
            return dl;
        }

        if (!StrictUpdateFolderNameRegex.IsMatch(info.FolderName))
        {
            dl.ErrorMessage = "Unsicherer Update-Ordnername.";
            return dl;
        }

        string targetFileKind = fullImport ? "import" : "update";
        string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(info.RefForRaw), targetFileKind + ".sb");
        string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);

        if (string.IsNullOrEmpty(importContent) && !fullImport)
        {
            CPH.LogInfo($"{LogTag} No update.sb found for {SanitizeLogText(info.RefForRaw)}, falling back to full import.sb.");
            targetFileKind = "import";
            rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(info.RefForRaw), "import.sb");
            importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
        }

        if (string.IsNullOrEmpty(importContent))
        {
            dl.ErrorMessage = "Download von " + targetFileKind + ".sb fehlgeschlagen.";
            return dl;
        }

        importContent = importContent.Trim();
        if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
        {
            dl.ErrorMessage = "Integritätsprüfung fehlgeschlagen: " + validationError;
            return dl;
        }

        if (RequireSha256Verification)
        {
            string shaFileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string sumsUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(info.RefForRaw), Sha256SumsFileName);
            string sumsContent = DownloadImportString(sumsUrl, UpdateCheckTimeoutMs);
            if (!VerifyPayloadSha256(importContent, shaFileName, sumsContent, out string shaError))
            {
                dl.ErrorMessage = "SHA-256-Prüfung fehlgeschlagen: " + shaError;
                return dl;
            }
        }

        EnsurePluginDirectoryAndReadmeLink();

        string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
        string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(info.FolderName));
        string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? updatesBaseDir
            : updatesBaseDir + Path.DirectorySeparatorChar;
        if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
        {
            dl.ErrorMessage = "Zielordner außerhalb des Update-Verzeichnisses.";
            return dl;
        }

        Directory.CreateDirectory(versionDir);
        string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
        string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

        string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? versionDir
            : versionDir + Path.DirectorySeparatorChar;
        if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            dl.ErrorMessage = "Zieldateipfad außerhalb des Versions-Verzeichnisses.";
            return dl;
        }

        File.WriteAllText(filePath, importContent, Encoding.ASCII);

        if (info.Channel == "dev" && info.FolderName.StartsWith("dev-", StringComparison.OrdinalIgnoreCase))
        {
            SetVar(VarInstalledDevSha, info.FolderName.Substring(4));
        }

        dl.CopiedToClipboard = TryCopyToClipboard(importContent);
        dl.FilePath = filePath;
        dl.Success = true;
        CPH.LogInfo($"{LogTag} Downloaded {info.DisplayVersion} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {dl.CopiedToClipboard}).");
        return dl;
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false, string channelOverride = null, bool allowDowngrade = false)
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("counterMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        string displayLatest = ScriptVersion;
        try
        {
            UpdateDownloadResult dl = ExecuteUpdateDownload(forceDownload, fullImport, channelOverride, allowDowngrade);
            if (!string.IsNullOrEmpty(dl.DisplayVersion))
                displayLatest = dl.DisplayVersion;

            if (dl.UpToDate)
            {
                SafeSendMessage(Msg("counterMsgUpdateUpToDate", lang)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%latestVersion%", displayLatest)
                    .Replace("%url%", dl.ReleaseUrl));
                return;
            }

            if (!dl.Success)
            {
                CPH.LogError($"{LogTag} Update download failed: {SanitizeLogText(dl.ErrorMessage)}");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", displayLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            string templateKey = dl.CopiedToClipboard ? "counterMsgUpdateDownloadSuccess" : "counterMsgUpdateDownloadFileOnly";
            string safePath = FormatChatSafePath(dl.FilePath, false);
            string downloadMsg = Msg(templateKey, lang)
                .Replace("%latestVersion%", displayLatest)
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%url%", dl.ReleaseUrl);
            downloadMsg = FormatTemplateWithFallback(downloadMsg, "%filePath%", safePath, " (" + safePath + ")");
            SafeSendMessage(downloadMsg);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Update download error: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                .Replace("%latestVersion%", displayLatest)
                .Replace("%currentVersion%", ScriptVersion));
        }
    }

    private void TryRunScheduledUpdateCheck(string lang)
    {
        try
        {
            CounterSettings settings = LoadSettings();
            if (!IsConfigBoolTrue("counterCheckForUpdates", VarCheckForUpdates, settings.CheckForUpdates))
                return;

            string rawLastCheck = GetGlobalStringRaw(VarLastUpdateCheckIso);
            if (TryParseIsoUtc(rawLastCheck, out DateTime lastCheckUtc))
            {
                if ((GetUtcNow() - lastCheckUtc).TotalHours < UpdateCheckIntervalHours)
                    return;
            }

            RunUpdateCheck(lang, isManualCommand: false, channelOverride: null);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Scheduled update check skipped: {SanitizeLogText(ex.Message)}");
        }
    }

    private void RunUpdateCheck(string lang, bool isManualCommand, string channelOverride = null)
    {
        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        try
        {
            UpdateCheckResult info = QueryUpdateInfo(channelOverride);
            if (!info.Success)
            {
                CPH.LogWarn($"{LogTag} Update check failed ({SanitizeLogText(info.ErrorMessage)}). Current: v{ScriptVersion}");
                if (isManualCommand)
                    SafeSendMessage(Msg("counterMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            if (info.UpdateAvailable)
            {
                CPH.LogWarn($"{LogTag} Update available ({info.Channel})! Current: v{ScriptVersion} -> Latest: v{info.DisplayVersion} | {info.ReleaseUrl}");
                CounterSettings settings = LoadSettings();
                if (isManualCommand || IsConfigBoolTrue("counterUpdateNotifyChat", VarUpdateNotifyChat, settings.UpdateNotifyChat))
                {
                    string updateMsg = Msg("counterMsgUpdateAvailable", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", info.DisplayVersion);
                    updateMsg = FormatTemplateWithFallback(updateMsg, "%url%", info.ReleaseUrl, " | " + info.ReleaseUrl);
                    SafeSendMessage(updateMsg);
                }
            }
            else
            {
                CPH.LogInfo($"{LogTag} Up to date ({info.Channel}, v{ScriptVersion}, latest: v{info.DisplayVersion}).");
                if (isManualCommand)
                {
                    SafeSendMessage(Msg("counterMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", info.DisplayVersion)
                        .Replace("%url%", info.ReleaseUrl));
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Update check failed: {SanitizeLogText(ex.Message)}");
            if (isManualCommand)
                SafeSendMessage(Msg("counterMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
        }
    }

    // =========================================================================
    // PROTECTED VIRTUAL HOOKS (for deterministic C# unit tests)
    // =========================================================================
    protected virtual DateTime GetUtcNow() { return DateTime.UtcNow; }

    protected virtual string FetchLatestReleaseJson(string apiUrl, int timeoutMs)
    {
        return HttpGetBounded(apiUrl, "api.github.com", "application/vnd.github+json", timeoutMs, MaxReleaseJsonBytes);
    }

    protected virtual string FetchChangelogJson(string apiUrl, int timeoutMs)
    {
        return HttpGetBounded(apiUrl, "api.github.com", "application/vnd.github+json", timeoutMs, MaxChangelogJsonBytes);
    }

    protected virtual string DownloadImportString(string rawUrl, int timeoutMs)
    {
        return HttpGetBounded(rawUrl, "raw.githubusercontent.com", "text/plain", timeoutMs, MaxImportDownloadBytes);
    }

    protected virtual string GetBaseDirectory()
    {
        return AppDomain.CurrentDomain.BaseDirectory;
    }

    protected virtual string GetPluginRootDirectory()
    {
        return Path.Combine(Path.Combine(GetBaseDirectory(), PluginsRootFolderName), GitHubRepoName);
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginUpdatesFolderName);
    }

    protected virtual string GetUpdateVersionDirectory(string folderName)
    {
        return Path.Combine(GetUpdateOutputDirectory(), folderName);
    }

    protected virtual string GetDataDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginDataFolderName);
    }

    protected virtual string GetSettingsBackupsDirectory()
    {
        return Path.Combine(GetDataDirectory(), PluginBackupsFolderName);
    }

    protected virtual string GetSettingsFilePath()
    {
        return Path.Combine(GetDataDirectory(), PluginSettingsFileName);
    }

    protected virtual bool HasSettingsFile()
    {
        try
        {
            return File.Exists(GetSettingsFilePath());
        }
        catch
        {
            return false;
        }
    }

    private void EnsurePluginDirectoryAndReadmeLink()
    {
        try
        {
            string pluginRoot = Path.GetFullPath(GetPluginRootDirectory());
            Directory.CreateDirectory(pluginRoot);

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            if (File.Exists(lnkPath))
                return;

            if (TryCreatePluginReadmeShortcut(pluginRoot, GitHubRepoUrl))
                return;

            string urlFallbackPath = Path.Combine(pluginRoot, PluginReadmeUrlFallbackFileName);
            if (!File.Exists(urlFallbackPath))
            {
                string content = "[InternetShortcut]\r\nURL=" + GitHubRepoUrl + "\r\n";
                File.WriteAllText(urlFallbackPath, content, new UTF8Encoding(false));
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not create plugin readme link: {SanitizeLogText(ex.Message)}");
        }
    }

    protected virtual bool TryCreatePluginReadmeShortcut(string pluginRoot, string repoUrl)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(pluginRoot) || string.IsNullOrWhiteSpace(repoUrl))
                return false;
            if (!repoUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                return false;

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            if (string.IsNullOrEmpty(systemDir))
                return false;

            string psPath = Path.Combine(Path.Combine(Path.Combine(systemDir, "WindowsPowerShell"), "v1.0"), "powershell.exe");
            if (!File.Exists(psPath))
                return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = psPath,
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"$w = New-Object -ComObject WScript.Shell; $s = $w.CreateShortcut($env:SBOT_LNK_PATH); $s.TargetPath = Join-Path $env:SystemRoot 'explorer.exe'; $s.Arguments = $env:SBOT_LNK_URL; $s.Description = $env:SBOT_LNK_URL; $s.Save()\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.EnvironmentVariables["SBOT_LNK_PATH"] = lnkPath;
            startInfo.EnvironmentVariables["SBOT_LNK_URL"] = repoUrl;

            using (var process = Process.Start(startInfo))
            {
                if (process == null)
                    return false;
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0 && File.Exists(lnkPath);
            }
        }
        catch
        {
            return false;
        }
    }

    private const string DpapiSecretPrefix = "dpapi:";

    private static bool ResolveProtectedDataTypes(out Type pdType, out Type scopeType)
    {
        pdType = Type.GetType("System.Security.Cryptography.ProtectedData, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security", false);
        scopeType = Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security", false);
        if (pdType == null || scopeType == null)
        {
            try
            {
                System.Reflection.Assembly asm = System.Reflection.Assembly.Load("System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a");
                if (asm != null)
                {
                    pdType = asm.GetType("System.Security.Cryptography.ProtectedData", false);
                    scopeType = asm.GetType("System.Security.Cryptography.DataProtectionScope", false);
                }
            }
            catch { }
        }
        return pdType != null && scopeType != null;
    }

    private static bool TryProtectSecretDpapi(string plainText, out string protectedText)
    {
        protectedText = null;
        try
        {
            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Protect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] plainBytes = new UTF8Encoding(false).GetBytes(plainText);
            byte[] cipherBytes = (byte[])method.Invoke(null, new object[] { plainBytes, null, currentUserScope });
            if (cipherBytes == null || cipherBytes.Length == 0)
                return false;

            protectedText = DpapiSecretPrefix + Convert.ToBase64String(cipherBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryUnprotectSecretDpapi(string storedText, out string plainText)
    {
        plainText = null;
        try
        {
            if (string.IsNullOrEmpty(storedText) || !storedText.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                return false;

            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Unprotect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] cipherBytes = Convert.FromBase64String(storedText.Substring(DpapiSecretPrefix.Length).Trim());
            byte[] plainBytes = (byte[])method.Invoke(null, new object[] { cipherBytes, null, currentUserScope });
            if (plainBytes == null)
                return false;

            plainText = new UTF8Encoding(false).GetString(plainBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    protected string ReadSecretFile(string fileName)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return "";
            string dataDir = GetDataDirectory();
            if (string.IsNullOrEmpty(dataDir)) return "";
            string path = Path.Combine(dataDir, safeName);
            if (!File.Exists(path)) return "";
            string raw = StripControlChars(File.ReadAllText(path, Encoding.UTF8)).Trim();
            if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                return TryUnprotectSecretDpapi(raw, out string decrypted)
                    ? StripControlChars(decrypted).Trim()
                    : "";
            }
            if (!string.IsNullOrEmpty(raw))
            {
                try { SaveSecretFile(safeName, raw); } catch { }
            }
            return raw;
        }
        catch
        {
            return "";
        }
    }

    protected bool SaveSecretFile(string fileName, string secretValue)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return false;
            string dataDir = GetDataDirectory();
            if (string.IsNullOrEmpty(dataDir)) return false;
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, safeName);
            string cleaned = StripControlChars(secretValue ?? "").Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            if (!TryProtectSecretDpapi(cleaned, out string toWrite) || string.IsNullOrEmpty(toWrite) || !toWrite.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                CPH.LogWarn($"{LogTag} DPAPI nicht verfügbar - Secret wurde NICHT gespeichert (kein Klartext-Fallback).");
                return false;
            }
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, toWrite, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(tmpPath, path, null);
            else
                File.Move(tmpPath, path);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Failed to save secret file: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    protected virtual string GetOptionalGitHubToken()
    {
        string fileToken = ReadSecretFile(GitHubTokenFileName);
        if (!string.IsNullOrEmpty(fileToken)) return fileToken;

        try
        {
            string envToken = Environment.GetEnvironmentVariable(GitHubTokenEnvVar);
            string cleaned = StripControlChars(envToken).Trim();
            if (!string.IsNullOrEmpty(cleaned)) return cleaned;
        }
        catch { }

        return "";
    }

    protected virtual bool TryCopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        try
        {
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string clipPath = !string.IsNullOrEmpty(systemDir) ? Path.Combine(systemDir, "clip.exe") : "clip.exe";
            if (!File.Exists(clipPath)) return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = clipPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true
            };
            using (var process = Process.Start(startInfo))
            {
                if (process == null) return false;
                using (StreamWriter writer = process.StandardInput) { writer.Write(text); }
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Clipboard copy failed: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    protected virtual string QueryTwitchBroadcasterGame()
    {
        try
        {
            var broadcaster = CPH.TwitchGetBroadcaster();
            if (broadcaster != null && !string.IsNullOrEmpty(broadcaster.UserId))
            {
                var extended = CPH.TwitchGetExtendedUserInfoById(broadcaster.UserId);
                if (extended != null && !string.IsNullOrEmpty(extended.Game))
                    return extended.Game;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not query Twitch broadcaster game: {SanitizeLogText(ex.Message)}");
        }
        return "";
    }

    // =========================================================================
    // SETTINGS PERSISTENCE, ATOMIC SAVE, BACKUP ROTATION & LEGACY MIGRATION
    // =========================================================================
    private string NormalizeRight(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Moderator";
        switch (raw.Trim().ToLowerInvariant())
        {
            case "broadcaster":
            case "streamer":
            case "owner":
                return "Broadcaster";
            case "moderator":
            case "mod":
                return "Moderator";
            case "vip":
                return "VIP";
            case "subscriber":
            case "sub":
                return "Subscriber";
            case "user":
            case "viewer":
            case "everyone":
            case "alle":
                return "User";
            default:
                return "Moderator";
        }
    }

    private string NormalizeDefaultAction(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "status";
        string trimmed = StripControlChars(raw).Trim();
        return string.IsNullOrEmpty(trimmed) ? "status" : trimmed;
    }

    private CounterSettings NormalizeSettings(CounterSettings raw)
    {
        CounterSettings s = raw != null ? raw.Clone() : new CounterSettings();
        s.DefaultAction = NormalizeDefaultAction(s.DefaultAction);
        s.DeleteConfirmSeconds = ClampInt(s.DeleteConfirmSeconds, 5, 300);
        s.PlusMinRights = NormalizeRight(s.PlusMinRights);
        s.MinusMinRights = NormalizeRight(s.MinusMinRights);
        s.SetMinRights = NormalizeRight(s.SetMinRights);
        s.CreateMinRights = NormalizeRight(s.CreateMinRights);
        s.DeleteMinRights = NormalizeRight(s.DeleteMinRights);
        s.ShowMinRights = NormalizeRight(s.ShowMinRights);
        s.HideMinRights = NormalizeRight(s.HideMinRights);
        s.Language = NormalizeLanguage(s.Language);
        s.UpdateChannel = NormalizeUpdateChannel(s.UpdateChannel);
        if (s.CustomMessages == null)
            s.CustomMessages = new Dictionary<string, string>(StringComparer.Ordinal);
        return s;
    }

    protected CounterSettings LoadSettings(bool forceReload = false)
    {
        string path = GetSettingsFilePath();
        lock (StateLock)
        {
            try
            {
                if (File.Exists(path))
                {
                    DateTime writeUtc = File.GetLastWriteTimeUtc(path);
                    if (!forceReload &&
                        CachedSettings != null &&
                        string.Equals(CachedSettingsPath, path, StringComparison.OrdinalIgnoreCase) &&
                        writeUtc == CachedSettingsWriteUtc)
                    {
                        return CachedSettings;
                    }

                    string json = File.ReadAllText(path, Encoding.UTF8);
                    CounterSettings loaded = JsonConvert.DeserializeObject<CounterSettings>(json);
                    CachedSettings = NormalizeSettings(loaded);
                    CachedSettingsWriteUtc = writeUtc;
                    CachedSettingsPath = path;
                    return CachedSettings;
                }
            }
            catch (Exception ex)
            {
                CPH.LogWarn($"{LogTag} Failed to read settings.json: {SanitizeLogText(ex.Message)}");
            }

            if (CachedSettings != null &&
                !forceReload &&
                string.Equals(CachedSettingsPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return CachedSettings;
            }

            CounterSettings defaults = new CounterSettings();
            int discoveredCounters = DiscoverAndSyncKnownCounters();
            if (HasLegacySettings())
            {
                ApplyLegacySettingsTo(defaults);
                try
                {
                    SaveSettingsInternal(defaults, createBackup: false);
                    CPH.LogInfo($"{LogTag} Migrated legacy GlobalVars to settings.json (discovered counters: {discoveredCounters}).");
                }
                catch { }
            }
            else if (discoveredCounters > 0)
            {
                CPH.LogInfo($"{LogTag} Auto-discovered {discoveredCounters} existing counter(s) from Streamer.bot GlobalVars.");
            }
            CachedSettings = NormalizeSettings(defaults);
            CachedSettingsPath = path;
            if (!File.Exists(path))
                CachedSettingsWriteUtc = DateTime.MinValue;
            return CachedSettings;
        }
    }

    private string GetLegacyOrCurrentGlobal(string unifiedKey)
    {
        string v = GetGlobalStringRaw(unifiedKey);
        if (!string.IsNullOrEmpty(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringRaw(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    private string GetLegacyOrCurrentGlobalPreserveSpaces(string unifiedKey)
    {
        string v = GetGlobalStringPreserveSpaces(unifiedKey);
        if (!string.IsNullOrEmpty(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringPreserveSpaces(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    protected bool HasLegacySettings()
    {
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarLanguage))) return true;
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarAllowNegative))) return true;
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarDeleteConfirmSeconds))) return true;
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarCheckForUpdates))) return true;
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarUpdateNotifyChat))) return true;
        if (!string.IsNullOrEmpty(GetLegacyOrCurrentGlobal(VarUpdateChannel))) return true;

        for (int i = 0; i < CustomMessageKeys.Length; i++)
        {
            string key = CustomMessageKeys[i];
            string val = GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(val) &&
                !string.Equals(val, GetMessagesDe(key), StringComparison.Ordinal) &&
                !string.Equals(val, GetMessagesEn(key), StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private void ApplyLegacySettingsTo(CounterSettings target)
    {
        if (target == null) return;

        string legacyLang = GetLegacyOrCurrentGlobal(VarLanguage);
        if (!string.IsNullOrEmpty(legacyLang)) target.Language = NormalizeLanguage(legacyLang);

        string legacyAllowNeg = GetLegacyOrCurrentGlobal(VarAllowNegative);
        if (!string.IsNullOrEmpty(legacyAllowNeg)) target.AllowNegative = ParseBoolLoose(legacyAllowNeg, true);

        string legacyDelSec = GetLegacyOrCurrentGlobal(VarDeleteConfirmSeconds);
        if (!string.IsNullOrEmpty(legacyDelSec) && int.TryParse(legacyDelSec, NumberStyles.Integer, CultureInfo.InvariantCulture, out int delSec))
            target.DeleteConfirmSeconds = ClampInt(delSec, 5, 300);

        string legacyCheck = GetLegacyOrCurrentGlobal(VarCheckForUpdates);
        if (!string.IsNullOrEmpty(legacyCheck)) target.CheckForUpdates = ParseBoolLoose(legacyCheck, true);

        string legacyNotify = GetLegacyOrCurrentGlobal(VarUpdateNotifyChat);
        if (!string.IsNullOrEmpty(legacyNotify)) target.UpdateNotifyChat = ParseBoolLoose(legacyNotify, true);

        string legacyChan = GetLegacyOrCurrentGlobal(VarUpdateChannel);
        if (!string.IsNullOrEmpty(legacyChan)) target.UpdateChannel = NormalizeUpdateChannel(legacyChan);

        if (target.CustomMessages == null)
            target.CustomMessages = new Dictionary<string, string>(StringComparer.Ordinal);

        for (int i = 0; i < CustomMessageKeys.Length; i++)
        {
            string key = CustomMessageKeys[i];
            string val = GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(val) &&
                !string.Equals(val, GetMessagesDe(key), StringComparison.Ordinal) &&
                !string.Equals(val, GetMessagesEn(key), StringComparison.Ordinal))
            {
                target.CustomMessages[key] = val;
            }
        }
    }

    protected bool SaveSettings(CounterSettings settings)
    {
        lock (StateLock)
        {
            return SaveSettingsInternal(settings, createBackup: true);
        }
    }

    private bool SaveSettingsInternal(CounterSettings settings, bool createBackup)
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            CounterSettings normalized = NormalizeSettings(settings);
            string dataDir = GetDataDirectory();
            Directory.CreateDirectory(dataDir);

            string settingsPath = GetSettingsFilePath();
            if (createBackup && File.Exists(settingsPath))
            {
                try
                {
                    string backupsDir = GetSettingsBackupsDirectory();
                    Directory.CreateDirectory(backupsDir);
                    string stamp = GetUtcNow().ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                    string backupPath = Path.Combine(backupsDir, "settings_" + stamp + ".json");
                    int suffix = 1;
                    while (File.Exists(backupPath))
                    {
                        backupPath = Path.Combine(backupsDir, "settings_" + stamp + "_" + suffix.ToString("D3", CultureInfo.InvariantCulture) + ".json");
                        suffix++;
                    }
                    File.Copy(settingsPath, backupPath, true);

                    string[] existingBackups = Directory.GetFiles(backupsDir, "settings_*.json");
                    if (existingBackups.Length > MaxSettingsBackups)
                    {
                        Array.Sort(existingBackups, StringComparer.OrdinalIgnoreCase);
                        int toDelete = existingBackups.Length - MaxSettingsBackups;
                        for (int i = 0; i < toDelete; i++)
                        {
                            try { File.Delete(existingBackups[i]); } catch { }
                        }
                    }
                }
                catch { }
            }

            string json = JsonConvert.SerializeObject(normalized, Formatting.Indented);
            string tmpPath = settingsPath + ".tmp";
            File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
            if (File.Exists(settingsPath))
            {
                File.Copy(tmpPath, settingsPath, true);
                File.Delete(tmpPath);
            }
            else
            {
                File.Move(tmpPath, settingsPath);
            }

            CachedSettings = normalized;
            CachedSettingsWriteUtc = File.GetLastWriteTimeUtc(settingsPath);
            CachedSettingsPath = settingsPath;

            // Synchronize relevant sbot_counter_* GlobalVars (no Msg* GlobalVars written)
            SetVar(VarLanguage, normalized.Language);
            SetVar(VarAllowNegative, normalized.AllowNegative ? "true" : "false");
            SetVar(VarDeleteConfirmSeconds, normalized.DeleteConfirmSeconds.ToString(CultureInfo.InvariantCulture));
            SetVar(VarCheckForUpdates, normalized.CheckForUpdates ? "true" : "false");
            SetVar(VarUpdateNotifyChat, normalized.UpdateNotifyChat ? "true" : "false");
            SetVar(VarUpdateChannel, normalized.UpdateChannel);

            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Failed to save settings.json: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    private bool IsDebugModeEnabled()
    {
        try
        {
            if (CachedSettings != null) return CachedSettings.DebugMode;
            return LoadSettings().DebugMode;
        }
        catch
        {
            return false;
        }
    }

    private void LogDebug(string message)
    {
        if (IsDebugModeEnabled())
            CPH.LogInfo($"{LogTag} [DEBUG] {SanitizeLogText(message)}");
    }

    // =========================================================================
    // COUNTER STORAGE, REGISTRY, CATEGORY & WEBSOCKET HELPERS
    // =========================================================================
    private string GetCurrentTwitchCategory()
    {
        string[] candidateArgs = new string[] { "category", "twitchCategory", "gameName", "twitchGame", "twitch.game", "twitch.category" };
        for (int i = 0; i < candidateArgs.Length; i++)
        {
            string val = GetArgString(candidateArgs[i]);
            if (!string.IsNullOrEmpty(val))
                return TruncateString(val, MaxCategoryLength);
        }

        string game = QueryTwitchBroadcasterGame();
        if (!string.IsNullOrWhiteSpace(game))
            return TruncateString(game.Trim(), MaxCategoryLength);

        return "General";
    }

    private string SanitizeCounterName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string trimmed = TruncateString(raw.Trim().ToLowerInvariant(), MaxCounterNameLength);
        try
        {
            string cleaned = SanitizeNameRegex.Replace(trimmed, "_").Trim('_');
            return cleaned;
        }
        catch
        {
            return "";
        }
    }

    private string SanitizeCategoryName(string category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "General";
        string trimmed = TruncateString(category.Trim(), MaxCategoryLength);
        try
        {
            string cleaned = SanitizeNameRegex.Replace(trimmed, "_").Trim('_');
            return string.IsNullOrEmpty(cleaned) ? "General" : cleaned;
        }
        catch
        {
            return "General";
        }
    }

    private string BuildVarName(string counterName, string type, string category)
    {
        if (string.Equals(type, "Specific", StringComparison.OrdinalIgnoreCase))
        {
            string cleanCat = SanitizeCategoryName(category);
            return CounterDataPrefix + counterName + "_" + cleanCat;
        }
        return CounterDataPrefix + counterName;
    }

    private string ResolveVarName(string counterName, string currentCategory, out Dictionary<string, object> counterData)
    {
        string specificVarName = CounterDataPrefix + counterName + "_" + SanitizeCategoryName(currentCategory);
        counterData = GetCounter(specificVarName);
        if (counterData != null)
        {
            RegisterKnownCounter(specificVarName);
            return specificVarName;
        }

        string globalVarName = CounterDataPrefix + counterName;
        counterData = GetCounter(globalVarName);
        if (counterData != null)
        {
            RegisterKnownCounter(globalVarName);
            return globalVarName;
        }

        return null;
    }

    private List<KeyValuePair<string, Dictionary<string, object>>> FindAllCountersForName(string counterName)
    {
        var results = new List<KeyValuePair<string, Dictionary<string, object>>>();
        if (string.IsNullOrEmpty(counterName)) return results;

        DiscoverAndSyncKnownCounters();

        string globalVarName = CounterDataPrefix + counterName;
        string specificPrefix = globalVarName + "_";

        var candidates = new List<string>(GetKnownCounterVarNames());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (!candidates.Contains(globalVarName))
            candidates.Add(globalVarName);

        for (int i = 0; i < candidates.Count; i++)
        {
            string varName = candidates[i];
            if (string.IsNullOrEmpty(varName) || !seen.Add(varName))
                continue;

            bool isExactGlobal = string.Equals(varName, globalVarName, StringComparison.OrdinalIgnoreCase);
            bool hasSpecificPrefix = varName.StartsWith(specificPrefix, StringComparison.OrdinalIgnoreCase);
            if (!isExactGlobal && !hasSpecificPrefix)
                continue;

            Dictionary<string, object> data = GetCounter(varName);
            if (!IsValidCounterData(data))
                continue;

            // Verify JSON Name field so e.g. COUNTER_fail_hard (Name="fail_hard") never collides with 'fail'
            string storedName = SanitizeCounterName(GetCounterField(data, "Name", ""));
            if (!string.IsNullOrEmpty(storedName))
            {
                if (!string.Equals(storedName, counterName, StringComparison.OrdinalIgnoreCase))
                    continue;
            }
            else if (!isExactGlobal)
            {
                continue;
            }

            results.Add(new KeyValuePair<string, Dictionary<string, object>>(varName, data));
        }

        results.Sort(delegate (KeyValuePair<string, Dictionary<string, object>> a, KeyValuePair<string, Dictionary<string, object>> b)
        {
            bool aGlobal = string.Equals(GetCounterField(a.Value, "Type", ""), "Global", StringComparison.OrdinalIgnoreCase);
            bool bGlobal = string.Equals(GetCounterField(b.Value, "Type", ""), "Global", StringComparison.OrdinalIgnoreCase);
            if (aGlobal != bGlobal) return aGlobal ? -1 : 1;
            int cmp = StringComparer.OrdinalIgnoreCase.Compare(
                GetCounterField(a.Value, "Category", ""),
                GetCounterField(b.Value, "Category", ""));
            return cmp != 0 ? cmp : StringComparer.OrdinalIgnoreCase.Compare(a.Key, b.Key);
        });

        return results;
    }

    private Dictionary<string, object> GetCounter(string varName)
    {
        string rawJson = CPH.GetGlobalVar<string>(varName, true);
        if (string.IsNullOrEmpty(rawJson)) return null;

        try
        {
            return JsonConvert.DeserializeObject<Dictionary<string, object>>(rawJson);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Corrupted counter JSON for '{SanitizeLogText(varName)}': {SanitizeLogText(ex.Message)}");
            return null;
        }
    }

    private void SaveCounter(string varName, Dictionary<string, object> counter)
    {
        string json = JsonConvert.SerializeObject(counter);
        CPH.SetGlobalVar(varName, json, true);
        RegisterKnownCounter(varName);
    }

    protected List<string> GetKnownCounterVarNames()
    {
        var result = new List<string>();
        try
        {
            string raw = GetGlobalStringRaw(VarKnownCounters);
            if (!string.IsNullOrEmpty(raw))
            {
                List<string> parsed = JsonConvert.DeserializeObject<List<string>>(raw);
                if (parsed != null)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < parsed.Count; i++)
                    {
                        string item = parsed[i];
                        if (!string.IsNullOrEmpty(item) &&
                            item.StartsWith(CounterDataPrefix, StringComparison.Ordinal) &&
                            seen.Add(item))
                        {
                            result.Add(item);
                        }
                    }
                }
            }
        }
        catch { }
        return result;
    }

    private bool IsValidCounterData(Dictionary<string, object> data)
    {
        if (data == null || data.Count == 0) return false;
        return data.ContainsKey("Name") || data.ContainsKey("Amount");
    }

    protected int DiscoverAndSyncKnownCounters()
    {
        int newlyAdded = 0;
        try
        {
            List<string> existing = GetKnownCounterVarNames();
            var existingSet = new HashSet<string>(existing, StringComparer.Ordinal);
            var merged = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < existing.Count; i++)
            {
                string key = existing[i];
                if (IsValidCounterData(GetCounter(key)))
                    merged.Add(key);
            }

            var allGlobals = CPH.GetGlobalVarValues(true);
            if (allGlobals != null)
            {
                foreach (var gv in allGlobals)
                {
                    if (gv == null) continue;
                    string varName = gv.VariableName;
                    if (string.IsNullOrEmpty(varName) ||
                        varName.Length <= CounterDataPrefix.Length ||
                        !varName.StartsWith(CounterDataPrefix, StringComparison.Ordinal))
                        continue;

                    if (merged.Contains(varName))
                        continue;

                    string rawVal = CPH.GetGlobalVar<string>(varName, true);
                    if (string.IsNullOrWhiteSpace(rawVal) ||
                        !rawVal.TrimStart().StartsWith("{", StringComparison.Ordinal))
                        continue;

                    Dictionary<string, object> parsed = GetCounter(varName);
                    if (IsValidCounterData(parsed))
                    {
                        merged.Add(varName);
                        if (!existingSet.Contains(varName))
                            newlyAdded++;
                    }
                }
            }

            var finalList = new List<string>(merged);
            finalList.Sort(StringComparer.OrdinalIgnoreCase);

            bool changed = finalList.Count != existing.Count;
            if (!changed)
            {
                for (int i = 0; i < finalList.Count; i++)
                {
                    if (!string.Equals(finalList[i], existing[i], StringComparison.Ordinal))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
                SetVar(VarKnownCounters, JsonConvert.SerializeObject(finalList));
        }
        catch (Exception ex)
        {
            LogDebug($"DiscoverAndSyncKnownCounters skipped: {ex.Message}");
        }
        return newlyAdded;
    }

    private void RegisterKnownCounter(string varName)
    {
        if (string.IsNullOrEmpty(varName) || !varName.StartsWith(CounterDataPrefix, StringComparison.Ordinal))
            return;
        try
        {
            List<string> list = GetKnownCounterVarNames();
            if (!list.Contains(varName))
            {
                list.Add(varName);
                list.Sort(StringComparer.OrdinalIgnoreCase);
                SetVar(VarKnownCounters, JsonConvert.SerializeObject(list));
            }
        }
        catch { }
    }

    private void UnregisterKnownCounter(string varName)
    {
        if (string.IsNullOrEmpty(varName))
            return;
        try
        {
            List<string> list = GetKnownCounterVarNames();
            if (list.Remove(varName))
            {
                SetVar(VarKnownCounters, JsonConvert.SerializeObject(list));
            }
        }
        catch { }
    }

    private void SetVisibility(string varName, string counterName, Dictionary<string, object> counter, bool visible, string lang)
    {
        counter["Visible"] = visible;
        SaveCounter(varName, counter);
        BroadcastCounterEvent("visibility", counter);

        string stateText = visible ? Msg("counterMsgStateVisible", lang) : Msg("counterMsgStateHidden", lang);
        SafeSendMessage(Msg("counterMsgVisibilityChanged", lang)
            .Replace("%name%", counterName)
            .Replace("%category%", GetCounterField(counter, "Category", "General"))
            .Replace("%state%", stateText));
    }

    private void SetOutputArguments(Dictionary<string, object> counter)
    {
        if (counter == null) return;
        CPH.SetArgument("COUNTER_Name", GetCounterField(counter, "Name", ""));
        CPH.SetArgument("COUNTER_Amount", GetCounterAmount(counter));
        CPH.SetArgument("COUNTER_Visible", GetCounterBool(counter, "Visible", true));
        CPH.SetArgument("COUNTER_Type", GetCounterField(counter, "Type", "Global"));
        CPH.SetArgument("COUNTER_Category", GetCounterField(counter, "Category", "General"));
    }

    private void BroadcastCounterEvent(string action, Dictionary<string, object> counter)
    {
        if (counter == null) return;
        try
        {
            CounterSettings settings = LoadSettings();
            if (!settings.BroadcastWebSocketEvents) return;

            var payload = new
            {
                @event = "counter_update",
                action = action,
                name = GetCounterField(counter, "Name", ""),
                amount = GetCounterAmount(counter),
                visible = GetCounterBool(counter, "Visible", true),
                type = GetCounterField(counter, "Type", "Global"),
                category = GetCounterField(counter, "Category", "General")
            };
            CPH.WebsocketBroadcastJson(JsonConvert.SerializeObject(payload));
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} WebSocket broadcast skipped: {SanitizeLogText(ex.Message)}");
        }
    }

    private int GetCounterAmount(Dictionary<string, object> counter)
    {
        if (counter == null || !counter.ContainsKey("Amount") || counter["Amount"] == null) return 0;
        try { return Convert.ToInt32(counter["Amount"], CultureInfo.InvariantCulture); }
        catch { return 0; }
    }

    private bool GetCounterBool(Dictionary<string, object> counter, string key, bool defaultVal)
    {
        if (counter == null || !counter.ContainsKey(key) || counter[key] == null) return defaultVal;
        try { return Convert.ToBoolean(counter[key], CultureInfo.InvariantCulture); }
        catch { return defaultVal; }
    }

    private string GetCounterField(Dictionary<string, object> counter, string key, string defaultVal)
    {
        if (counter == null || !counter.ContainsKey(key) || counter[key] == null) return defaultVal;
        string s = counter[key].ToString();
        return string.IsNullOrEmpty(s) ? defaultVal : s;
    }

    // =========================================================================
    // SECURITY, HTTP & VALIDATION HELPERS
    // =========================================================================
    private string HttpGetBounded(string url, string expectedHost, string acceptHeader, int timeoutMs, int maxBytes)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsedUri) ||
                !string.Equals(parsedUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parsedUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError($"{LogTag} Blocked unexpected URL/host: '{SanitizeLogText(url)}'");
                return null;
            }

            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var request = (HttpWebRequest)WebRequest.Create(parsedUri);
            request.Method = "GET";
            if (!string.IsNullOrEmpty(acceptHeader)) request.Accept = acceptHeader;
            request.UserAgent = "Streamer.bot-" + GitHubRepoName + "/" + ScriptVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            if (string.Equals(parsedUri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parsedUri.Host, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
            {
                string token = GetOptionalGitHubToken();
                if (!string.IsNullOrEmpty(token))
                    request.Headers["Authorization"] = "Bearer " + token;
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            {
                Uri finalUri = response.ResponseUri;
                if (finalUri == null ||
                    !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    (!string.Equals(finalUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase) &&
                     !finalUri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
                {
                    CPH.LogError($"{LogTag} Blocked unexpected HTTP redirect target.");
                    return null;
                }

                using (var responseStream = response.GetResponseStream())
                {
                    return responseStream == null ? "" : ReadStreamBoundedUtf8(responseStream, maxBytes);
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} HTTP GET failed for '{expectedHost}': {SanitizeLogText(ex.Message)}");
            LogGitHubTokenHint(ex);
            return null;
        }
    }

    protected void LogGitHubTokenHint(Exception ex)
    {
        try
        {
            var webEx = ex as WebException;
            var httpResp = webEx != null ? webEx.Response as HttpWebResponse : null;
            if (httpResp == null) return;

            int code = (int)httpResp.StatusCode;
            if (code != 404 && code != 401 && code != 403) return;

            string tokenPath = Path.Combine(GetDataDirectory(), GitHubTokenFileName);
            if (string.IsNullOrEmpty(GetOptionalGitHubToken()))
            {
                CPH.LogWarn($"{LogTag} HINT: HTTP {code} from GitHub. If the repository '{GitHubRepoOwner}/{GitHubRepoName}' is PRIVATE, a GitHub token is required. " +
                    $"Create the file '{SanitizeLogText(tokenPath)}' (1 line: Fine-Grained PAT with 'Contents: Read-only' for this repo) " +
                    $"or set the environment variable '{GitHubTokenEnvVar}' and restart Streamer.bot.");
            }
            else
            {
                CPH.LogWarn($"{LogTag} HINT: HTTP {code} from GitHub although a token was found. Check that the token is valid, not expired, and has 'Contents: Read-only' access to '{GitHubRepoOwner}/{GitHubRepoName}'.");
            }
        }
        catch { }
    }

    private string ReadStreamBoundedUtf8(Stream stream, int maxBytes)
    {
        using (var ms = new MemoryStream())
        {
            byte[] buffer = new byte[8192];
            int totalRead = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalRead += read;
                if (totalRead > maxBytes)
                    throw new InvalidOperationException("HTTP response exceeded maximum allowed size.");
                ms.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    private bool VerifyPayloadSha256(string payloadText, string expectedFileName, string sha256SumsContent, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(sha256SumsContent))
        {
            error = "SHA256SUMS fehlt oder konnte nicht geladen werden.";
            return false;
        }

        string expectedHash = null;
        string[] lines = sha256SumsContent.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            int sep = line.IndexOfAny(new char[] { ' ', '\t' });
            if (sep <= 0)
                continue;

            string hashPart = line.Substring(0, sep).Trim().ToLowerInvariant();
            string namePart = line.Substring(sep).Trim().TrimStart('*');
            if (string.Equals(Path.GetFileName(namePart), expectedFileName, StringComparison.OrdinalIgnoreCase) &&
                hashPart.Length == 64)
            {
                expectedHash = hashPart;
                break;
            }
        }

        if (string.IsNullOrEmpty(expectedHash))
        {
            error = "Kein SHA-256-Eintrag für '" + expectedFileName + "' in SHA256SUMS gefunden.";
            return false;
        }

        using (var sha = SHA256.Create())
        {
            Func<string, string> computeHex = delegate (string txt)
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(txt ?? ""));
                var hex = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++)
                    hex.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            };
            string rawPayload = payloadText ?? "";
            string actualHash = computeHex(rawPayload);
            bool matched = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched && !rawPayload.EndsWith("\n", StringComparison.Ordinal))
                matched = string.Equals(computeHex(rawPayload + "\n"), expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                string trimmedPayload = rawPayload.Trim();
                if (trimmedPayload.Length != rawPayload.Length)
                    matched = string.Equals(computeHex(trimmedPayload), expectedHash, StringComparison.OrdinalIgnoreCase);
            }

            if (!matched)
            {
                error = "Hash-Abweichung für '" + expectedFileName + "' (erwartet: " + expectedHash.Substring(0, 12) + "..., erhalten: " + actualHash.Substring(0, 12) + "...).";
                return false;
            }
        }
        return true;
    }

    private bool ValidateStreamerBotImportPayload(string importContent, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(importContent) || !importContent.StartsWith("U0JBRR", StringComparison.Ordinal))
        {
            error = "Missing Streamer.bot SBAE header.";
            return false;
        }
        if (importContent.Length > MaxImportDownloadBytes)
        {
            error = "Import string exceeds maximum allowed length.";
            return false;
        }
        try
        {
            byte[] rawBytes = Convert.FromBase64String(importContent);
            if (rawBytes.Length < 14 ||
                rawBytes[0] != (byte)'S' || rawBytes[1] != (byte)'B' ||
                rawBytes[2] != (byte)'A' || rawBytes[3] != (byte)'E' ||
                rawBytes[4] != 0x1F || rawBytes[5] != 0x8B)
            {
                error = "Invalid SBAE/GZip binary header.";
                return false;
            }
            string jsonText;
            using (var inputMs = new MemoryStream(rawBytes, 4, rawBytes.Length - 4))
            using (var gzip = new GZipStream(inputMs, CompressionMode.Decompress))
            {
                jsonText = ReadStreamBoundedUtf8(gzip, MaxImportDecompressedBytes);
            }
            JObject parsed = JObject.Parse(jsonText);
            if (parsed["version"] == null || parsed["meta"] == null || parsed["data"] == null)
            {
                error = "Decompressed JSON missing required 'version', 'meta', or 'data' fields.";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private string ValidateReleaseUrl(string rawUrl)
    {
        if (!string.IsNullOrEmpty(rawUrl) &&
            rawUrl.StartsWith(GitHubReleaseUrlPrefix, StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return rawUrl;
        }
        return GitHubReleasesFallbackUrl;
    }

    private bool IsSafeTagName(string tagName)
    {
        return !string.IsNullOrEmpty(tagName) && tagName.Length <= 32 && StrictTagNameRegex.IsMatch(tagName);
    }

    private bool IsSafeCleanVersion(string cleanVersion)
    {
        return !string.IsNullOrEmpty(cleanVersion) && cleanVersion.Length <= 24 && StrictCleanVersionRegex.IsMatch(cleanVersion);
    }

    private bool IsSafeCommitSha(string sha)
    {
        return !string.IsNullOrEmpty(sha) && sha.Length <= 40 && StrictCommitShaRegex.IsMatch(sha);
    }

    private bool IsManualUpdateRateLimited()
    {
        string raw = GetGlobalStringRaw(VarLastManualUpdateIso);
        if (TryParseIsoUtc(raw, out DateTime lastUtc))
        {
            double delta = (GetUtcNow() - lastUtc).TotalSeconds;
            return delta >= 0 && delta < ManualUpdateCooldownSeconds;
        }
        return false;
    }

    private string NormalizeVersionString(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        string s = raw.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
        int idx = s.IndexOfAny(new char[] { '-', '+' });
        if (idx >= 0) s = s.Substring(0, idx);
        return s.Trim();
    }

    private bool IsNewerVersion(string currentRaw, string latestRaw)
    {
        if (!Version.TryParse(NormalizeVersionString(currentRaw), out Version cur) ||
            !Version.TryParse(NormalizeVersionString(latestRaw), out Version lat))
        {
            return false;
        }
        if (lat > cur) return true;
        if (lat == cur)
        {
            bool currentIsPre = !string.IsNullOrEmpty(currentRaw) && currentRaw.IndexOf("-", StringComparison.Ordinal) >= 0;
            bool latestIsPre = !string.IsNullOrEmpty(latestRaw) && latestRaw.IndexOf("-", StringComparison.Ordinal) >= 0;
            if (currentIsPre && !latestIsPre) return true;
        }
        return false;
    }

    private string FormatChatSafePath(string fullPath, bool isDirectory)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return isDirectory ? ".\\" : "";
        try
        {
            string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd('\\', '/');
            string baseDirRaw = GetBaseDirectory();
            if (!string.IsNullOrWhiteSpace(baseDirRaw))
            {
                string baseDir = Path.GetFullPath(baseDirRaw).TrimEnd('\\', '/');
                string basePrefix = baseDir + Path.DirectorySeparatorChar;
                if (normalizedTarget.StartsWith(basePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = normalizedTarget.Substring(basePrefix.Length).Replace('/', '\\').Trim('\\');
                    string baseFolderName = Path.GetFileName(baseDir);
                    string combined = !string.IsNullOrEmpty(baseFolderName) ? ".\\" + baseFolderName + "\\" + rel : ".\\" + rel;
                    return isDirectory ? combined + "\\" : combined;
                }
            }
            if (isDirectory)
            {
                string leaf = Path.GetFileName(normalizedTarget);
                return !string.IsNullOrEmpty(leaf) ? ".\\" + leaf + "\\" : ".\\";
            }
            string fileName = Path.GetFileName(normalizedTarget);
            string parentDir = Path.GetDirectoryName(normalizedTarget);
            string parentName = !string.IsNullOrEmpty(parentDir) ? Path.GetFileName(parentDir.TrimEnd('\\', '/')) : "";
            return !string.IsNullOrEmpty(parentName) && !string.IsNullOrEmpty(fileName)
                ? ".\\" + parentName + "\\" + fileName
                : (!string.IsNullOrEmpty(fileName) ? ".\\" + fileName : ".\\");
        }
        catch { return isDirectory ? ".\\" + PluginsRootFolderName + "\\" + GitHubRepoName + "\\" : "update.sb"; }
    }

    private string FormatTemplateWithFallback(string template, string placeholder, string value, string fallbackSuffix)
    {
        if (string.IsNullOrEmpty(template)) return value;
        if (template.IndexOf(placeholder, StringComparison.Ordinal) >= 0)
            return template.Replace(placeholder, value);
        return template.TrimEnd() + fallbackSuffix;
    }

    private void SafeSendMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        string sanitized = StripControlChars(message).Trim();
        if (string.IsNullOrEmpty(sanitized)) return;
        if (sanitized.StartsWith("/", StringComparison.Ordinal) || sanitized.StartsWith(".", StringComparison.Ordinal))
            sanitized = LogTag + " " + sanitized;
        if (sanitized.Length > MaxChatMessageLength)
            sanitized = sanitized.Substring(0, MaxChatMessageLength);
        try { CPH.SendMessage(sanitized, true); }
        catch (Exception ex) { CPH.LogWarn($"{LogTag} SendMessage failed: {SanitizeLogText(ex.Message)}"); }
    }

    private string StripControlChars(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
            else if (!char.IsControl(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    private string SanitizeLogText(string input)
    {
        string cleaned = StripControlChars(input).Trim();
        return cleaned.Length > 300 ? cleaned.Substring(0, 300) + "..." : cleaned;
    }

    private string SanitizeUserName(string userName)
    {
        string cleaned = StripControlChars(userName).Trim();
        return string.IsNullOrEmpty(cleaned) ? "User" : TruncateString(cleaned, 40);
    }

    private string TruncateString(string s, int maxLen)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length <= maxLen ? s : s.Substring(0, maxLen);
    }

    // =========================================================================
    // ARGUMENT & GLOBAL VARIABLE HELPERS
    // =========================================================================
    private string GetArgString(string key)
    {
        if (CPH.TryGetArg(key, out object val) && val != null)
            return val.ToString().Trim();
        return "";
    }

    private string GetArgStringRaw(string key)
    {
        if (CPH.TryGetArg(key, out object val) && val != null)
            return val.ToString();
        return "";
    }

    private string GetArgOrDefault(string key, string defaultValue)
    {
        string v = GetArgString(key);
        return string.IsNullOrEmpty(v) ? defaultValue : v;
    }

    private bool IsArgTrue(string key)
    {
        if (!CPH.TryGetArg(key, out object val) || val == null) return false;
        if (val is bool b) return b;
        string s = val.ToString().Trim().ToLowerInvariant();
        return s == "true" || s == "1" || s == "yes";
    }

    private string GetGlobalStringRaw(string varName)
    {
        try
        {
            string val = CPH.GetGlobalVar<string>(varName, true);
            return val != null ? val.Trim() : "";
        }
        catch { return ""; }
    }

    private string GetGlobalStringPreserveSpaces(string varName)
    {
        try
        {
            string val = CPH.GetGlobalVar<string>(varName, true);
            return val ?? "";
        }
        catch { return ""; }
    }

    private string GetGlobalStringRawNonPersisted(string varName)
    {
        try
        {
            string val = CPH.GetGlobalVar<string>(varName, false);
            return val != null ? val.Trim() : "";
        }
        catch { return ""; }
    }

    private void SetVar(string varName, string value)
    {
        CPH.SetGlobalVar(varName, value ?? "", true);
    }

    private bool IsConfigBoolTrue(string argName, string globalVarName, bool defaultValue)
    {
        string argVal = GetArgString(argName);
        if (!string.IsNullOrEmpty(argVal))
        {
            bool parsed = ParseBoolLoose(argVal, defaultValue);
            SetVar(globalVarName, parsed ? "true" : "false");
            return parsed;
        }
        if (HasSettingsFile())
            return defaultValue;
        string globalVal = GetGlobalStringRaw(globalVarName);
        if (!string.IsNullOrEmpty(globalVal))
            return ParseBoolLoose(globalVal, defaultValue);
        return defaultValue;
    }

    private int GetConfigInt(string argName, string globalVarName, int defaultValue, int minValue, int maxValue)
    {
        string argVal = GetArgString(argName);
        if (!string.IsNullOrEmpty(argVal) && int.TryParse(argVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedArg))
        {
            int clamped = ClampInt(parsedArg, minValue, maxValue);
            SetVar(globalVarName, clamped.ToString(CultureInfo.InvariantCulture));
            return clamped;
        }
        if (HasSettingsFile())
            return ClampInt(defaultValue, minValue, maxValue);
        string globalVal = GetGlobalStringRaw(globalVarName);
        if (!string.IsNullOrEmpty(globalVal) && int.TryParse(globalVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedGlobal))
            return ClampInt(parsedGlobal, minValue, maxValue);

        return ClampInt(defaultValue, minValue, maxValue);
    }

    private int ClampInt(int v, int min, int max)
    {
        if (v < min) return min;
        if (v > max) return max;
        return v;
    }

    private bool ParseBoolLoose(string raw, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        string s = raw.Trim().ToLowerInvariant();
        if (s == "true" || s == "1" || s == "yes" || s == "on" || s == "ja") return true;
        if (s == "false" || s == "0" || s == "no" || s == "off" || s == "nein") return false;
        return defaultValue;
    }

    private bool TryParseIsoUtc(string raw, out DateTime utcTime)
    {
        if (!string.IsNullOrWhiteSpace(raw) &&
            DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utcTime))
        {
            return true;
        }
        utcTime = DateTime.MinValue;
        return false;
    }

    // =========================================================================
    // MULTILINGUAL SYSTEM (8 Built-in Languages + custom)
    // Languages: de (default), en, es, fr, pt-br, tr, nl, pl, custom
    // =========================================================================
    // =========================================================================
    // MULTILINGUAL WPF GUI ENGINE (8 Languages + OS Auto-Detection + custom->en)
    // =========================================================================
    protected virtual string GetOsCultureName()
    {
        try
        {
            var ui = CultureInfo.CurrentUICulture;
            if (ui != null && !string.IsNullOrEmpty(ui.Name)) return ui.Name;
            var inst = CultureInfo.InstalledUICulture;
            if (inst != null && !string.IsNullOrEmpty(inst.Name)) return inst.Name;
        }
        catch { }
        return "en";
    }

    protected string DetectSystemLanguage()
    {
        string raw = (GetOsCultureName() ?? "").Trim().ToLowerInvariant().Replace("_", "-");
        if (string.IsNullOrEmpty(raw)) return "en";
        if (raw == "de" || raw.StartsWith("de-")) return "de";
        if (raw == "en" || raw.StartsWith("en-")) return "en";
        if (raw == "es" || raw.StartsWith("es-")) return "es";
        if (raw == "fr" || raw.StartsWith("fr-")) return "fr";
        if (raw == "pt" || raw.StartsWith("pt-")) return "pt-br";
        if (raw == "tr" || raw.StartsWith("tr-")) return "tr";
        if (raw == "nl" || raw.StartsWith("nl-")) return "nl";
        if (raw == "pl" || raw.StartsWith("pl-")) return "pl";
        return "en";
    }

    protected string ResolveGuiLanguage(string lang)
    {
        string normalized = NormalizeLanguage(lang);
        return normalized == "custom" ? "en" : normalized;
    }

    private static int GetGuiLangIndex(string lang)
    {
        if (string.IsNullOrEmpty(lang)) return 1;
        switch (lang.Trim().ToLowerInvariant())
        {
            case "de": return 0;
            case "en": return 1;
            case "es": return 2;
            case "fr": return 3;
            case "pt-br": return 4;
            case "tr": return 5;
            case "nl": return 6;
            case "pl": return 7;
            default: return 1;
        }
    }

    // [0]=de, [1]=en, [2]=es, [3]=fr, [4]=pt-br, [5]=tr, [6]=nl, [7]=pl
    private static readonly Dictionary<string, string[]> GuiTexts = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["hdr_title"] = new[] { "🔢 Counter System Settings", "🔢 Counter System Settings", "🔢 Ajustes del Sistema de Contadores", "🔢 Paramètres du Système de Compteurs", "🔢 Configurações do Sistema de Contadores", "🔢 Sayaç Sistemi Ayarları", "🔢 Counter Systeem Instellingen", "🔢 Ustawienia Systemu Liczników" },
        ["hdr_chan_dev"] = new[] { "CHANNEL: DEV", "CHANNEL: DEV", "CANAL: DEV", "CANAL : DEV", "CANAL: DEV", "KANAL: DEV", "KANAAL: DEV", "KANAŁ: DEV" },
        ["hdr_chan_stable"] = new[] { "CHANNEL: STABLE", "CHANNEL: STABLE", "CANAL: STABLE", "CANAL : STABLE", "CANAL: STABLE", "KANAL: STABLE", "KANAAL: STABLE", "KANAŁ: STABLE" },
        ["nav_0"] = new[] { "1. Allgemein & Rechte", "1. General & Rights", "1. General y Permisos", "1. Général & Droits", "1. Geral e Permissões", "1. Genel ve Yetkiler", "1. Algemeen & Rechten", "1. Ogólne i Uprawnienia" },
        ["nav_1"] = new[] { "2. Counter-Verwaltung", "2. Counter Manager", "2. Gestor de Contadores", "2. Gestion des Compteurs", "2. Gerenciar Contadores", "2. Sayaç Yönetimi", "2. Counterbeheer", "2. Zarządzanie Licznikami" },
        ["nav_2"] = new[] { "3. Sprache & Texte", "3. Language & Texts", "3. Idioma y Textos", "3. Langue & Textes", "3. Idioma e Textos", "3. Dil ve Metinler", "3. Taal & Teksten", "3. Język i Teksty" },
        ["nav_3"] = new[] { "4. Update & Kanal", "4. Update & Channel", "4. Actualización y Canal", "4. Mise à jour & Canal", "4. Atualização e Canal", "4. Güncelleme ve Kanal", "4. Update & Kanaal", "4. Aktualizacja i Kanał" },
        ["nav_4"] = new[] { "5. System & Status", "5. System & Status", "5. Sistema y Estado", "5. Système & Statut", "5. Sistema e Status", "5. Sistem ve Durum", "5. Systeem & Status", "5. System i Status" },
        ["nav_5"] = new[] { "6. Changelog", "6. Changelog", "6. Historial", "6. Changelog", "6. Changelog", "6. Değişiklikler", "6. Changelog", "6. Zmiany" },
        ["btn_defaults"] = new[] { "↺ Standardwerte", "↺ Defaults", "↺ Predeterminados", "↺ Par défaut", "↺ Padrões", "↺ Varsayılanlar", "↺ Standaard", "↺ Domyślne" },
        ["btn_close"] = new[] { "Schließen", "Close", "Cerrar", "Fermer", "Fechar", "Kapat", "Sluiten", "Zamknij" },
        ["btn_save"] = new[] { "💾 Speichern", "💾 Save", "💾 Guardar", "💾 Enregistrer", "💾 Salvar", "💾 Kaydet", "💾 Opslaan", "💾 Zapisz" },
        ["subtab_general"] = new[] { "⚙️ Allgemein", "⚙️ General", "⚙️ General", "⚙️ Général", "⚙️ Geral", "⚙️ Genel", "⚙️ Algemeen", "⚙️ Ogólne" },
        ["subtab_vars"] = new[] { "🔧 Erweitert (Variablen)", "🔧 Advanced (Variables)", "🔧 Avanzado (Variables)", "🔧 Avancé (Variables)", "🔧 Avançado (Variáveis)", "🔧 Gelişmiş (Değişkenler)", "🔧 Geavanceerd (Variabelen)", "🔧 Zaawansowane (Zmienne)" },
        ["t1_gen_title"] = new[] { "⚙️ ALLGEMEINES VERHALTEN", "⚙️ GENERAL BEHAVIOR", "⚙️ COMPORTAMIENTO GENERAL", "⚙️ COMPORTEMENT GÉNÉRAL", "⚙️ COMPORTAMENTO GERAL", "⚙️ GENEL DAVRANIŞ", "⚙️ ALGEMEEN GEDRAG", "⚙️ OGÓLNE ZACHOWANIE" },
        ["t1_def_act_lbl"] = new[] { "Standard-Aktion ohne Parameter (COUNTER_default_action)", "Default action without parameter (COUNTER_default_action)", "Acción predeterminada sin parámetro (COUNTER_default_action)", "Action par défaut sans paramètre (COUNTER_default_action)", "Ação padrão sem parâmetro (COUNTER_default_action)", "Parametresiz varsayılan eylem (COUNTER_default_action)", "Standaardactie zonder parameter (COUNTER_default_action)", "Domyślna akcja bez parametru (COUNTER_default_action)" },
        ["t1_def_act_hint"] = new[] { "Wird ausgeführt, wenn nur '!counter' ohne Argument geschrieben wird.", "Executed when only '!counter' is typed without arguments.", "Se ejecuta al escribir solo '!counter' sin argumentos.", "Exécuté lorsque '!counter' est tapé sans argument.", "Executado quando apenas '!counter' é digitado sem argumentos.", "Argümansız yalnızca '!counter' yazıldığında çalışır.", "Wordt uitgevoerd bij alleen '!counter' zonder argument.", "Wykonywane po wpisaniu samego '!counter' bez argumentów." },
        ["t1_del_sec_lbl"] = new[] { "Lösch-Bestätigungsfenster (Sekunden, 5–300)", "Delete confirmation window (seconds, 5–300)", "Ventana de confirmación al borrar (seg., 5–300)", "Délai de confirmation de suppression (sec., 5–300)", "Janela de confirmação de exclusão (seg., 5–300)", "Silme onay süresi (saniye, 5–300)", "Bevestigingsvenster verwijderen (sec., 5–300)", "Okno potwierdzenia usunięcia (sek., 5–300)" },
        ["t1_chk_neg"] = new[] { "Negative Counter-Werte erlauben (counterAllowNegative)", "Allow negative counter values (counterAllowNegative)", "Permitir valores negativos (counterAllowNegative)", "Autoriser les valeurs négatives (counterAllowNegative)", "Permitir valores negativos (counterAllowNegative)", "Negatif sayaç değerlerine izin ver (counterAllowNegative)", "Negatieve counterwaarden toestaan (counterAllowNegative)", "Zezwalaj na ujemne wartości licznika (counterAllowNegative)" },
        ["t1_chk_ws"] = new[] { "WebSocket-Events senden (counter_update für Overlays)", "Send WebSocket events (counter_update for overlays)", "Enviar eventos WebSocket (counter_update para overlays)", "Envoyer des événements WebSocket (counter_update)", "Enviar eventos WebSocket (counter_update para overlays)", "WebSocket olayları gönder (overlay'ler için counter_update)", "WebSocket-events verzenden (counter_update voor overlays)", "Wysyłaj zdarzenia WebSocket (counter_update dla nakładek)" },
        ["t1_rights_title"] = new[] { "🛡️ RECHTE-MATRIX (MINDESTSTUFE)", "🛡️ PERMISSIONS MATRIX (MINIMUM LEVEL)", "🛡️ MATRIZ DE PERMISOS (NIVEL MÍNIMO)", "🛡️ MATRICE DES DROITS (NIVEAU MIN.)", "🛡️ MATRIZ DE PERMISSÕES (NÍVEL MÍNIMO)", "🛡️ YETKİ MATRİSİ (MİNİMUM SEVİYE)", "🛡️ RECHTENMATRIX (MINIMUMNIVEAU)", "🛡️ MACIERZ UPRAWNIEŃ (MIN. POZIOM)" },
        ["t1_r_plus"] = new[] { "Erhöhen (+)", "Increment (+)", "Incrementar (+)", "Incrémenter (+)", "Incrementar (+)", "Artır (+)", "Verhogen (+)", "Zwiększ (+)" },
        ["t1_r_minus"] = new[] { "Verringern (-)", "Decrement (-)", "Decrementar (-)", "Décrémenter (-)", "Decrementar (-)", "Azalt (-)", "Verlagen (-)", "Zmniejsz (-)" },
        ["t1_r_set"] = new[] { "Wert setzen (=)", "Set Value (=)", "Fijar valor (=)", "Définir valeur (=)", "Definir valor (=)", "Değer ayarla (=)", "Waarde instellen (=)", "Ustaw wartość (=)" },
        ["t1_r_create"] = new[] { "Counter erstellen (create)", "Create counter (create)", "Crear contador (create)", "Créer compteur (create)", "Criar contador (create)", "Sayaç oluştur (create)", "Counter aanmaken (create)", "Utwórz licznik (create)" },
        ["t1_r_delete"] = new[] { "Counter löschen (delete)", "Delete counter (delete)", "Eliminar contador (delete)", "Supprimer compteur (delete)", "Excluir contador (delete)", "Sayaç sil (delete)", "Counter verwijderen (delete)", "Usuń licznik (delete)" },
        ["t1_r_show"] = new[] { "Einblenden (show)", "Show (show)", "Mostrar (show)", "Afficher (show)", "Mostrar (show)", "Göster (show)", "Tonen (show)", "Pokaż (show)" },
        ["t1_r_hide"] = new[] { "Ausblenden (hide)", "Hide (hide)", "Ocultar (hide)", "Masquer (hide)", "Ocultar (hide)", "Gizle (hide)", "Verbergen (hide)", "Ukryj (hide)" },
        ["t1_btn_allmod"] = new[] { "🛡️ Alle auf Moderator", "🛡️ Set All to Moderator", "🛡️ Todos a Moderador", "🛡️ Tout sur Modérateur", "🛡️ Todos para Moderador", "🛡️ Tümünü Moderatör Yap", "🛡️ Alles op Moderator", "🛡️ Wszystko na Moderatora" },
        ["t1_btn_pmuser"] = new[] { "👥 +/- für alle User", "👥 +/- for All Users", "👥 +/- para todos", "👥 +/- pour tous", "👥 +/- para todos", "👥 Herkes için +/-", "👥 +/- voor alle gebruikers", "👥 +/- dla wszystkich" },
        ["t2_active_title"] = new[] { "📊 AKTIVE COUNTER", "📊 ACTIVE COUNTERS", "📊 CONTADORES ACTIVOS", "📊 COMPTEURS ACTIFS", "📊 CONTADORES ATIVOS", "📊 AKTİF SAYAÇLAR", "📊 ACTIEVE COUNTERS", "📊 AKTYWNE LICZNIKI" },
        ["t2_btn_refresh"] = new[] { "🔄 Aktualisieren", "🔄 Refresh", "🔄 Actualizar", "🔄 Actualiser", "🔄 Atualizar", "🔄 Yenile", "🔄 Vernieuwen", "🔄 Odśwież" },
        ["t2_btn_scan"] = new[] { "🔎 Suchen", "🔎 Search", "🔎 Buscar", "🔎 Rechercher", "🔎 Buscar", "🔎 Ara", "🔎 Zoeken", "🔎 Szukaj" },
        ["t2_btn_set"] = new[] { "= Setzen", "= Set", "= Fijar", "= Définir", "= Definir", "= Ayarla", "= Instellen", "= Ustaw" },
        ["t2_btn_reset"] = new[] { "↺ Auf 0", "↺ To 0", "↺ A 0", "↺ À 0", "↺ Para 0", "↺ Sıfırla", "↺ Naar 0", "↺ Na 0" },
        ["t2_btn_vis"] = new[] { "👁️ Sichtbar", "👁️ Visible", "👁️ Visible", "👁️ Visible", "👁️ Visível", "👁️ Görünür", "👁️ Zichtbaar", "👁️ Widoczny" },
        ["t2_btn_del"] = new[] { "🗑️ Löschen", "🗑️ Delete", "🗑️ Eliminar", "🗑️ Supprimer", "🗑️ Excluir", "🗑️ Sil", "🗑️ Verwijderen", "🗑️ Usuń" },
        ["t2_new_title"] = new[] { "➕ NEUEN COUNTER ERSTELLEN", "➕ CREATE NEW COUNTER", "➕ CREAR NUEVO CONTADOR", "➕ CRÉER UN NOUVEAU COMPTEUR", "➕ CRIAR NOVO CONTADOR", "➕ YENİ SAYAÇ OLUŞTUR", "➕ NIEUWE COUNTER AANMAKEN", "➕ UTWÓRZ NOWY LICZNIK" },
        ["t2_name_lbl"] = new[] { "Counter-Name (z. B. deaths, wins, fail)", "Counter Name (e.g. deaths, wins, fail)", "Nombre del contador (ej. deaths, wins, fail)", "Nom du compteur (ex. deaths, wins, fail)", "Nome do contador (ex. deaths, wins, fail)", "Sayaç Adı (örn. deaths, wins, fail)", "Counternaam (bijv. deaths, wins, fail)", "Nazwa licznika (np. deaths, wins, fail)" },
        ["t2_scope_lbl"] = new[] { "Gültigkeitsbereich", "Scope", "Ámbito", "Portée", "Escopo", "Kapsam", "Bereik", "Zakres" },
        ["t2_rb_global"] = new[] { "🌐 Global (General / alle Kategorien)", "🌐 Global (General / all categories)", "🌐 Global (General / todas las categorías)", "🌐 Global (Général / toutes catégories)", "🌐 Global (Geral / todas as categorias)", "🌐 Genel (Tüm kategoriler)", "🌐 Globaal (Alle categorieën)", "🌐 Globalny (Wszystkie kategorie)" },
        ["t2_rb_spec"] = new[] { "🎮 Kategorie-spezifisch (Specific)", "🎮 Category-specific (Specific)", "🎮 Específico de categoría (Specific)", "🎮 Spécifique à la catégorie (Specific)", "🎮 Específico por categoria (Specific)", "🎮 Kategoriye özel (Specific)", "🎮 Categoriespecifiek (Specific)", "🎮 Specyficzny dla kategorii (Specific)" },
        ["t2_cat_lbl"] = new[] { "Kategorie / Spielname", "Category / Game Name", "Categoría / Juego", "Catégorie / Nom du jeu", "Categoria / Nome do jogo", "Kategori / Oyun Adı", "Categorie / Spelnaam", "Kategoria / Nazwa gry" },
        ["t2_btn_twitchcat"] = new[] { "🎮 Twitch-Kategorie", "🎮 Twitch Category", "🎮 Categoría Twitch", "🎮 Catégorie Twitch", "🎮 Categoria Twitch", "🎮 Twitch Kategorisi", "🎮 Twitch-categorie", "🎮 Kategoria Twitch" },
        ["t2_start_lbl"] = new[] { "Startwert", "Start Value", "Valor inicial", "Valeur initiale", "Valor inicial", "Başlangıç Değeri", "Startwaarde", "Wartość początkowa" },
        ["t2_chk_vis"] = new[] { "Im Overlay sichtbar (Visible = true)", "Visible in overlay (Visible = true)", "Visible en overlay (Visible = true)", "Visible dans l'overlay (Visible = true)", "Visível no overlay (Visible = true)", "Overlay'de görünür (Visible = true)", "Zichtbaar in overlay (Visible = true)", "Widoczny w nakładce (Visible = true)" },
        ["t2_btn_create"] = new[] { "✅ Counter jetzt anlegen", "✅ Create Counter Now", "✅ Crear contador ahora", "✅ Créer le compteur", "✅ Criar contador agora", "✅ Sayacı Şimdi Oluştur", "✅ Counter nu aanmaken", "✅ Utwórz licznik teraz" },
        ["var_all_cats"] = new[] { "Alle Kategorien", "All Categories", "Todas las categorías", "Toutes les catégories", "Todas as categorias", "Tüm Kategoriler", "Alle categorieën", "Wszystkie kategorie" },
        ["var_search_tip"] = new[] { "Nach Variablenname oder Beschreibung filtern", "Filter by variable name or description", "Filtrar por nombre de variable o descripción", "Filtrer par nom de variable ou description", "Filtrar por nome da variável ou descrição", "Değişken adına veya açıklamasına göre filtrele", "Filteren op variabelenaam of beschrijving", "Filtruj według nazwy zmiennej lub opisu" },
        ["var_btn_reload"] = new[] { "🔄 Live laden", "🔄 Reload Live", "🔄 Recargar", "🔄 Recharger", "🔄 Recarregar", "🔄 Yenile", "🔄 Herladen", "🔄 Odśwież" },
        ["var_list_title"] = new[] { "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 VARIABLES GLOBALES DE STREAMER.BOT (LIVE)", "📋 VARIABLES GLOBALES STREAMER.BOT (LIVE)", "📋 VARIÁVEIS GLOBAIS DO STREAMER.BOT (LIVE)", "📋 STREAMER.BOT GENEL DEĞİŞKENLERİ (CANLI)", "📋 STREAMER.BOT GLOBALE VARIABELEN (LIVE)", "📋 ZMIENNE GLOBALNE STREAMER.BOT (LIVE)" },
        ["var_edit_title"] = new[] { "✏️ WERT KORRIGIEREN / LIVE SETZEN", "✏️ EDIT / SET LIVE VALUE", "✏️ EDITAR / ESTABLECER VALOR EN VIVO", "✏️ MODIFIER / DÉFINIR EN DIRECT", "✏️ EDITAR / DEFINIR VALOR AO VIVO", "✏️ DEĞERİ DÜZENLE / CANLI AYARLA", "✏️ WAARDE BEWERKEN / LIVE INSTELLEN", "✏️ EDYTUJ / USTAW NA ŻYWO" },
        ["var_select_hint"] = new[] { "Wähle links eine Variable aus.", "Select a variable on the left.", "Selecciona una variable a la izquierda.", "Sélectionnez une variable à gauche.", "Selecione uma variável à esquerda.", "Soldan bir değişken seçin.", "Selecteer links een variabele.", "Wybierz zmienną po lewej." },
        ["var_int_lbl"] = new[] { "Ganzzahl-Wert:", "Integer Value:", "Valor entero:", "Valeur entière :", "Valor inteiro:", "Tam Sayı Değeri:", "Geheel getal:", "Wartość całkowita:" },
        ["var_bool_lbl"] = new[] { "Status (Boolean):", "Status (Boolean):", "Estado (Booleano):", "Statut (Booléen) :", "Status (Booleano):", "Durum (Boolean):", "Status (Boolean):", "Status (Boolean):" },
        ["var_str_lbl"] = new[] { "Text-Wert:", "Text Value:", "Valor de texto:", "Valeur texte :", "Valor de texto:", "Metin Değeri:", "Tekstwaarde:", "Wartość tekstowa:" },
        ["var_btn_apply"] = new[] { "✅ Live setzen", "✅ Set Live", "✅ Aplicar", "✅ Appliquer", "✅ Aplicar", "✅ Uygula", "✅ Toepassen", "✅ Zastosuj" },
        ["var_btn_reset"] = new[] { "↺ Standard", "↺ Default", "↺ Predet.", "↺ Défaut", "↺ Padrão", "↺ Varsayılan", "↺ Standaard", "↺ Domyślna" },
        ["var_unset_tip"] = new[] { "Variable in Streamer.bot löschen (Unset)", "Delete variable in Streamer.bot (Unset)", "Eliminar variable en Streamer.bot (Unset)", "Supprimer la variable dans Streamer.bot (Unset)", "Excluir variável no Streamer.bot (Unset)", "Streamer.bot'ta değişkeni sil (Unset)", "Variabele verwijderen in Streamer.bot (Unset)", "Usuń zmienną w Streamer.bot (Unset)" },
        ["var_custom_title"] = new[] { "➕ Freie Global-Variable setzen", "➕ Set Custom Global Variable", "➕ Establecer variable global libre", "➕ Définir une variable globale libre", "➕ Definir variável global livre", "➕ Özel Genel Değişken Ayarla", "➕ Vrije globale variabele instellen", "➕ Ustaw dowolną zmienną globalną" },
        ["var_custom_apply"] = new[] { "Setzen", "Set", "Fijar", "Définir", "Definir", "Ayarla", "Instellen", "Ustaw" },
        ["lang_lbl"] = new[] { "Sprache (counterLanguage):", "Language (counterLanguage):", "Idioma (counterLanguage):", "Langue (counterLanguage) :", "Idioma (counterLanguage):", "Dil (counterLanguage):", "Taal (counterLanguage):", "Język (counterLanguage):" },
        ["lang_btn_tpl"] = new[] { "📋 Vorlage übernehmen", "📋 Copy Template", "📋 Copiar plantilla", "📋 Copier le modèle", "📋 Copiar modelo", "📋 Şablonu Kopyala", "📋 Sjabloon kopiëren", "📋 Kopiuj szablon" },
        ["lang_btn_reset"] = new[] { "↺ Custom-Texte leeren", "↺ Clear Custom Texts", "↺ Limpiar textos custom", "↺ Effacer textes custom", "↺ Limpar textos custom", "↺ Özel Metinleri Temizle", "↺ Eigen teksten wissen", "↺ Wyczyść własne teksty" },
        ["lang_keys_title"] = new[] { "📂 NACHRICHTEN-KEYS (24 TEXTE)", "📂 MESSAGE KEYS (24 TEXTS)", "📂 CLAVES DE MENSAJE (24 TEXTOS)", "📂 CLÉS DE MESSAGE (24 TEXTES)", "📂 CHAVES DE MENSAGEM (24 TEXTOS)", "📂 MESAJ ANAHTARLARI (24 METİN)", "📂 BERICHTSLEUTELS (24 TEKSTEN)", "📂 KLUCZE WIADOMOŚCI (24 TEKSTÓW)" },
        ["lang_editor_title"] = new[] { "✏️ EDITOR", "✏️ EDITOR", "✏️ EDITOR", "✏️ ÉDITEUR", "✏️ EDITOR", "✏️ DÜZENLEYİCİ", "✏️ EDITOR", "✏️ EDYTOR" },
        ["lang_placeholders_hint"] = new[] { "Klickbare Platzhalter (fügt an Cursor-Position ein):", "Clickable placeholders (inserts at cursor position):", "Marcadores clicables (inserta en el cursor):", "Variables cliquables (insère au curseur) :", "Marcadores clicáveis (insere no cursor):", "Tıklanabilir yer tutucular (imleç konumuna ekler):", "Klikbare tijdelijke aanduidingen (voegt in bij cursor):", "Klikalne znaczniki (wstawia w pozycji kursora):" },
        ["lang_preview_hdr"] = new[] { "💬 Live-Chat-Vorschau:\nBot: ", "💬 Live Chat Preview:\nBot: ", "💬 Vista previa del chat:\nBot: ", "💬 Aperçu du chat en direct :\nBot : ", "💬 Prévia do chat ao vivo:\nBot: ", "💬 Canlı Sohbet Önizlemesi:\nBot: ", "💬 Live chatvoorbeeld:\nBot: ", "💬 Podgląd czatu na żywo:\nBot: " },
        ["lang_tpl_loaded"] = new[] { "Vorlage aus '{0}' in Custom-Texte übernommen.", "Template from '{0}' copied to custom texts.", "Plantilla de '{0}' copiada a textos personalizados.", "Modèle de '{0}' copié dans les textes personnalisés.", "Modelo de '{0}' copiado para textos personalizados.", "'{0}' şablonu özel metinlere kopyalandı.", "Sjabloon van '{0}' gekopieerd naar eigen teksten.", "Szablon z '{0}' skopiowany do własnych tekstów." },
        ["lang_custom_cleared"] = new[] { "Custom-Texte geleert (Standard-Sprachtexte aktiv).", "Custom texts cleared (built-in texts active).", "Textos personalizados borrados (textos integrados activos).", "Textes personnalisés effacés (textes intégrés actifs).", "Textos personalizados limpos (textos padrão ativos).", "Özel metinler temizlendi (yerleşik metinler aktif).", "Eigen teksten gewist (standaardteksten actief).", "Wyczyszczono własne teksty (aktywne wbudowane)." },
        ["upd_chan_title"] = new[] { "📡 UPDATE-KANAL & AUTOMATIK", "📡 UPDATE CHANNEL & AUTOMATION", "📡 CANAL DE ACTUALIZACIÓN Y AUTOMATIZACIÓN", "📡 CANAL DE MISE À JOUR & AUTOMATISATION", "📡 CANAL DE ATUALIZAÇÃO E AUTOMAÇÃO", "📡 GÜNCELLEME KANALI VE OTOMASYON", "📡 UPDATEKANAAL & AUTOMATISERING", "📡 KANAŁ AKTUALIZACJI I AUTOMATYZACJA" },
        ["upd_stable_radio"] = new[] { "📦 Stable (GitHub-Releases)", "📦 Stable (GitHub Releases)", "📦 Stable (Lanzamientos de GitHub)", "📦 Stable (Releases GitHub)", "📦 Stable (Releases do GitHub)", "📦 Stable (GitHub Sürümleri)", "📦 Stable (GitHub Releases)", "📦 Stable (Wydania GitHub)" },
        ["upd_stable_hint"] = new[] { "Stabile Releases von main.", "Stable releases from main.", "Versiones estables desde main.", "Versions stables depuis main.", "Versões estáveis do branch main.", "main dalından kararlı sürümler.", "Stabiele releases van main.", "Stabilne wydania z gałęzi main." },
        ["upd_dev_radio"] = new[] { "🧪 Dev / Beta (dev-Branch)", "🧪 Dev / Beta (dev branch)", "🧪 Dev / Beta (rama dev)", "🧪 Dev / Bêta (branche dev)", "🧪 Dev / Beta (branch dev)", "🧪 Dev / Beta (dev dalı)", "🧪 Dev / Beta (dev-branch)", "🧪 Dev / Beta (gałąź dev)" },
        ["upd_dev_hint"] = new[] { "Neueste Builds direkt vom dev-Branch.", "Latest builds directly from the dev branch.", "Últimas compilaciones directamente de la rama dev.", "Dernières versions directement depuis la branche dev.", "Compilações mais recentes diretamente do branch dev.", "Doğrudan dev dalından en yeni derlemeler.", "Nieuwste builds direct van de dev-branch.", "Najnowsze kompilacje bezpośrednio z gałęzi dev." },
        ["upd_auto_chk"] = new[] { "Automatisch auf Updates prüfen (alle 24h)", "Automatically check for updates (every 24h)", "Comprobar actualizaciones automáticamente (cada 24h)", "Vérifier automatiquement les mises à jour (toutes les 24h)", "Verificar atualizações automaticamente (a cada 24h)", "Güncellemeleri otomatik kontrol et (her 24 saatte)", "Automatisch controleren op updates (elke 24u)", "Automatycznie sprawdzaj aktualizacje (co 24h)" },
        ["upd_notify_chk"] = new[] { "Bei neuem Update im Twitch-Chat benachrichtigen", "Notify in Twitch chat when an update is available", "Notificar en el chat de Twitch si hay actualización", "Notifier dans le chat Twitch en cas de mise à jour", "Notificar no chat da Twitch quando houver atualização", "Yeni güncellemede Twitch sohbetinde bildir", "Melden in Twitch-chat bij een nieuwe update", "Powiadamiaj na czacie Twitch o nowej aktualizacji" },
        ["upd_tok_title"] = new[] { "🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)", "🔑 GITHUB TOKEN (OPTIONAL, DPAPI-ENCRYPTED)", "🔑 TOKEN DE GITHUB (OPCIONAL, CIFRADO DPAPI)", "🔑 JETON GITHUB (OPTIONNEL, CHIFFRÉ DPAPI)", "🔑 TOKEN GITHUB (OPCIONAL, CRIPTOGRAFADO DPAPI)", "🔑 GITHUB TOKENİ (İSTEĞE BAĞLI, DPAPI ŞİFRELİ)", "🔑 GITHUB-TOKEN (OPTIONEEL, DPAPI-VERSLEUTELD)", "🔑 TOKEN GITHUB (OPCJONALNY, SZYFROWANY DPAPI)" },
        ["upd_tok_save"] = new[] { "🔒 Token verschlüsselt speichern", "🔒 Save Encrypted Token", "🔒 Guardar token cifrado", "🔒 Enregistrer le jeton chiffré", "🔒 Salvar token criptografado", "🔒 Şifreli Tokeni Kaydet", "🔒 Token versleuteld opslaan", "🔒 Zapisz zaszyfrowany token" },
        ["upd_tok_clear"] = new[] { "🗑️ Entfernen", "🗑️ Remove", "🗑️ Eliminar", "🗑️ Supprimer", "🗑️ Remover", "🗑️ Kaldır", "🗑️ Verwijderen", "🗑️ Usuń" },
        ["upd_ctrl_title"] = new[] { "🚀 UPDATE-STEUERUNG", "🚀 UPDATE CONTROLS", "🚀 CONTROL DE ACTUALIZACIONES", "🚀 CONTRÔLE DES MISES À JOUR", "🚀 CONTROLE DE ATUALIZAÇÕES", "🚀 GÜNCELLEME KONTROLÜ", "🚀 UPDATEBEHEER", "🚀 STEROWANIE AKTUALIZACJĄ" },
        ["upd_installed_lbl"] = new[] { "Installierte Version:", "Installed Version:", "Versión instalada:", "Version installée :", "Versão instalada:", "Yüklü Sürüm:", "Geïnstalleerde versie:", "Zainstalowana wersja:" },
        ["upd_btn_check"] = new[] { "🔍 Jetzt auf Updates prüfen", "🔍 Check for Updates Now", "🔍 Comprobar actualizaciones ahora", "🔍 Vérifier les mises à jour", "🔍 Verificar atualizações agora", "🔍 Şimdi Güncellemeleri Kontrol Et", "🔍 Nu op updates controleren", "🔍 Sprawdź aktualizacje teraz" },
        ["upd_btn_dl"] = new[] { "⬇️ Update herunterladen (update.sb)", "⬇️ Download Update (update.sb)", "⬇️ Descargar actualización (update.sb)", "⬇️ Télécharger la mise à jour (update.sb)", "⬇️ Baixar atualização (update.sb)", "⬇️ Güncellemeyi İndir (update.sb)", "⬇️ Update downloaden (update.sb)", "⬇️ Pobierz aktualizację (update.sb)" },
        ["upd_btn_rb"] = new[] { "⏪ Rollback auf letztes Stable-Release", "⏪ Rollback to Latest Stable Release", "⏪ Volver a la última versión Stable", "⏪ Revenir à la dernière version Stable", "⏪ Reverter para a última Stable", "⏪ Son Kararlı Sürüme Geri Dön", "⏪ Terugzetten naar laatste Stable", "⏪ Przywróć ostatnią wersję Stable" },
        ["upd_btn_open"] = new[] { "📂 Update-Ordner öffnen", "📂 Open Updates Folder", "📂 Abrir carpeta de actualizaciones", "📂 Ouvrir le dossier des mises à jour", "📂 Abrir pasta de atualizações", "📂 Güncelleme Klasörünü Aç", "📂 Updatemap openen", "📂 Otwórz folder aktualizacji" },
        ["sys_live_title"] = new[] { "📡 LIVE-STATUS & WARTUNG (1s AUTO-REFRESH)", "📡 LIVE STATUS & MAINTENANCE (1s AUTO-REFRESH)", "📡 ESTADO EN VIVO Y MANTENIMIENTO (1s AUTO)", "📡 STATUT EN DIRECT & MAINTENANCE (1s AUTO)", "📡 STATUS AO VIVO E MANUTENÇÃO (1s AUTO)", "📡 CANLI DURUM VE BAKIM (1sn OTOMATİK)", "📡 LIVE STATUS & ONDERHOUD (1s AUTO)", "📡 STATUS NA ŻYWO I KONSERWACJA (1s AUTO)" },
        ["sys_btn_clear_del"] = new[] { "🧹 Offene Lösch-Bestätigungen leeren", "🧹 Clear Pending Delete Confirmations", "🧹 Limpiar confirmaciones de borrado", "🧹 Effacer les confirmations de suppression", "🧹 Limpar confirmações de exclusão", "🧹 Bekleyen Silme Onaylarını Temizle", "🧹 Openstaande verwijderbevestigingen wissen", "🧹 Wyczyść oczekujące potwierdzenia usunięcia" },
        ["sys_btn_reload"] = new[] { "🔄 settings.json von Disk neu laden", "🔄 Reload settings.json from Disk", "🔄 Recargar settings.json del disco", "🔄 Recharger settings.json du disque", "🔄 Recarregar settings.json do disco", "🔄 settings.json Dosyasını Yeniden Yükle", "🔄 settings.json opnieuw laden van schijf", "🔄 Przeładuj settings.json z dysku" },
        ["sys_btn_github"] = new[] { "🌐 GitHub-Repository öffnen", "🌐 Open GitHub Repository", "🌐 Abrir repositorio en GitHub", "🌐 Ouvrir le dépôt GitHub", "🌐 Abrir repositório no GitHub", "🌐 GitHub Deposunu Aç", "🌐 GitHub-repository openen", "🌐 Otwórz repozytorium GitHub" },
        ["sys_save_hint"] = new[] { "Hinweis: Änderungen werden nach Klick auf „Speichern“ sofort von allen laufenden Actions übernommen.", "Note: Changes take effect immediately for all running actions after clicking 'Save'.", "Nota: Los cambios se aplican inmediatamente tras hacer clic en 'Guardar'.", "Note : Les modifications s'appliquent immédiatement après avoir cliqué sur 'Enregistrer'.", "Nota: As alterações entram em vigor imediatamente após clicar em 'Salvar'.", "Not: Değişiklikler 'Kaydet'e tıkladıktan sonra tüm eylemlerde hemen geçerli olur.", "Let op: Wijzigingen worden direct actief na klikken op 'Opslaan'.", "Uwaga: Zmiany działają natychmiast po kliknięciu 'Zapisz'." },
        ["sys_diag_title"] = new[] { "🛠️ DIAGNOSE, DEBUG & ABLAGE", "🛠️ DIAGNOSTICS, DEBUG & STORAGE", "🛠️ DIAGNÓSTICO, DEBUG Y ALMACENAMIENTO", "🛠️ DIAGNOSTIC, DEBUG & STOCKAGE", "🛠️ DIAGNÓSTICO, DEBUG E ARMAZENAMENTO", "🛠️ TANILAMA, HATA AYIKLAMA VE DEPOLAMA", "🛠️ DIAGNOSE, DEBUG & OPSLAG", "🛠️ DIAGNOSTYKA, DEBUG I PLIKI" },
        ["sys_debug_chk"] = new[] { "Erweitertes Debug-Logging im Streamer.bot-Log aktivieren", "Enable verbose debug logging in Streamer.bot log", "Activar registro de depuración detallado en Streamer.bot", "Activer les logs de débogage détaillés dans Streamer.bot", "Ativar log de depuração detalhado no Streamer.bot", "Streamer.bot günlüğünde ayrıntılı hata ayıklamayı etkinleştir", "Uitgebreide debug-logging in Streamer.bot-log inschakelen", "Włącz szczegółowe logowanie debugowania w Streamer.bot" },
        ["sys_btn_plugin_dir"] = new[] { "📂 Plugin-Ordner", "📂 Plugin Folder", "📂 Carpeta Plugin", "📂 Dossier Plugin", "📂 Pasta do Plugin", "📂 Eklenti Klasörü", "📂 Pluginmap", "📂 Folder wtyczki" },
        ["sys_btn_data_dir"] = new[] { "📁 Data-Ordner", "📁 Data Folder", "📁 Carpeta Data", "📁 Dossier Data", "📁 Pasta Data", "📁 Veri Klasörü", "📁 Datamap", "📁 Folder Data" },
        ["sys_btn_backups_dir"] = new[] { "🗂️ Backups-Ordner", "🗂️ Backups Folder", "🗂️ Carpeta Backups", "🗂️ Dossier Backups", "🗂️ Pasta Backups", "🗂️ Yedekler Klasörü", "🗂️ Back-upmap", "🗂️ Folder kopii" },
        ["sys_btn_migrate"] = new[] { "📋 Legacy-Migration", "📋 Legacy Migration", "📋 Migración Legacy", "📋 Migration Legacy", "📋 Migração Legacy", "📋 Eski Veri Aktarımı", "📋 Legacy-migratie", "📋 Migracja Legacy" },
        ["chg_title"] = new[] { "📜 LETZTE FIXES & ÄNDERUNGEN (GITHUB)", "📜 LATEST FIXES & CHANGES (GITHUB)", "📜 ÚLTIMOS CAMBIOS Y CORRECCIONES (GITHUB)", "📜 DERNIERS CORRECTIFS & CHANGEMENTS (GITHUB)", "📜 ÚLTIMAS CORREÇÕES E ALTERAÇÕES (GITHUB)", "📜 SON DÜZELTMELER VE DEĞİŞİKLİKLER (GITHUB)", "📜 LAATSTE FIXES & WIJZIGINGEN (GITHUB)", "📜 OSTATNIE POPRAWKI I ZMIANY (GITHUB)" },
        ["chg_btn_dev"] = new[] { "🧪 Dev-Commits", "🧪 Dev Commits", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Dev Commitleri", "🧪 Dev-commits", "🧪 Commity Dev" },
        ["chg_btn_stable"] = new[] { "📦 Releases", "📦 Releases", "📦 Releases", "📦 Releases", "📦 Releases", "📦 Sürümler", "📦 Releases", "📦 Wydania" },
        ["chg_btn_refresh"] = new[] { "🔄 Aktualisieren", "🔄 Refresh", "🔄 Actualizar", "🔄 Actualiser", "🔄 Atualizar", "🔄 Yenile", "🔄 Vernieuwen", "🔄 Odśwież" },
        ["chg_btn_github"] = new[] { "🌐 Auf GitHub öffnen", "🌐 Open on GitHub", "🌐 Abrir en GitHub", "🌐 Ouvrir sur GitHub", "🌐 Abrir no GitHub", "🌐 GitHub'da Aç", "🌐 Openen op GitHub", "🌐 Otwórz na GitHub" },
        ["status_saved"] = new[] { "Gespeichert (+ Backup erstellt)  •  {0}", "Saved (+ backup created)  •  {0}", "Guardado (+ copia creada)  •  {0}", "Enregistré (+ sauvegarde créée)  •  {0}", "Salvo (+ backup criado)  •  {0}", "Kaydedildi (+ yedek oluşturuldu)  •  {0}", "Opgeslagen (+ back-up gemaakt)  •  {0}", "Zapisano (+ utworzono kopię)  •  {0}" },
        ["status_defaults_loaded"] = new[] { "Standardwerte geladen — zum Übernehmen auf 'Speichern' klicken.", "Defaults loaded — click 'Save' to apply.", "Valores predeterminados cargados — haz clic en 'Guardar'.", "Valeurs par défaut chargées — cliquez sur 'Enregistrer'.", "Padrões carregados — clique em 'Salvar' para aplicar.", "Varsayılanlar yüklendi — uygulamak için 'Kaydet'e tıklayın.", "Standaardwaarden geladen — klik op 'Opslaan' om toe te passen.", "Załadowano wartości domyślne — kliknij 'Zapisz', aby zastosować." },
        ["msg_defaults_title"] = new[] { "Standardwerte", "Defaults", "Valores predeterminados", "Valeurs par défaut", "Padrões", "Varsayılanlar", "Standaardwaarden", "Wartości domyślne" },
        ["msg_defaults_confirm"] = new[] { "Alle Einstellungen auf Standardwerte zurücksetzen? (Wird erst mit 'Speichern' übernommen)", "Reset all settings to default values? (Applied only when you click 'Save')", "¿Restablecer todos los ajustes a los valores predeterminados?", "Réinitialiser tous les paramètres par défaut ?", "Redefinir todas as configurações para os padrões?", "Tüm ayarlar varsayılan değerlere sıfırlansın mı?", "Alle instellingen terugzetten naar standaardwaarden?", "Zresetować wszystkie ustawienia do wartości domyślnych?" },
        ["msg_save_err_title"] = new[] { "Speicherfehler", "Save Error", "Error al guardar", "Erreur d'enregistrement", "Erro ao salvar", "Kaydetme Hatası", "Opslagfout", "Błąd zapisu" },
        ["msg_save_err"] = new[] { "Fehler beim Speichern von settings.json. Details im Streamer.bot-Log.", "Failed to save settings.json. Check the Streamer.bot log for details.", "Error al guardar settings.json. Revisa el registro de Streamer.bot.", "Échec de l'enregistrement de settings.json. Voir les logs Streamer.bot.", "Falha ao salvar settings.json. Veja os logs do Streamer.bot.", "settings.json kaydedilemedi. Ayrıntılar için Streamer.bot günlüğüne bakın.", "Opslaan van settings.json mislukt. Controleer de Streamer.bot-logs.", "Nie udało się zapisać settings.json. Szczegóły w logach Streamer.bot." }
    };

    protected string UiText(string key, string lang)
    {
        if (string.IsNullOrEmpty(key)) return "";
        int idx = GetGuiLangIndex(ResolveGuiLanguage(lang));
        string[] row;
        if (GuiTexts.TryGetValue(key, out row) && row != null)
        {
            if (idx >= 0 && idx < row.Length && !string.IsNullOrEmpty(row[idx])) return row[idx];
            if (row.Length > 1 && !string.IsNullOrEmpty(row[1])) return row[1];
            if (row.Length > 0 && !string.IsNullOrEmpty(row[0])) return row[0];
        }
        return key;
    }

    protected string UiTextFmt(string key, string lang, params object[] args)
    {
        string tpl = UiText(key, lang);
        if (args == null || args.Length == 0) return tpl;
        try { return string.Format(CultureInfo.InvariantCulture, tpl, args); }
        catch { return tpl; }
    }

    private void ApplyGuiLanguageToTree(DependencyObject root, string uiLang)
    {
        if (root == null) return;
        FrameworkElement fe = root as FrameworkElement;
        if (fe != null && fe.Tag is string tagStr && tagStr.StartsWith("i18n:", StringComparison.Ordinal))
        {
            string spec = tagStr.Substring(5);
            string textKey = spec;
            string tipKey = null;
            int sep = spec.IndexOf("|tip:", StringComparison.Ordinal);
            if (sep >= 0)
            {
                textKey = spec.Substring(0, sep);
                tipKey = spec.Substring(sep + 5);
            }
            if (!string.IsNullOrEmpty(textKey))
            {
                string localized = UiText(textKey, uiLang);
                TextBlock tb = fe as TextBlock;
                if (tb != null) tb.Text = localized;
                else
                {
                    ContentControl cc = fe as ContentControl;
                    if (cc != null) cc.Content = localized;
                }
            }
            if (!string.IsNullOrEmpty(tipKey))
                fe.ToolTip = UiText(tipKey, uiLang);
        }

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            DependencyObject dep = child as DependencyObject;
            if (dep != null)
                ApplyGuiLanguageToTree(dep, uiLang);
        }
    }

    private string GetLanguage()
    {
        string argLang = GetArgString("counterLanguage");
        if (!string.IsNullOrEmpty(argLang))
        {
            string normalizedArg = NormalizeLanguage(argLang);
            SetVar(VarLanguage, normalizedArg);
            return normalizedArg;
        }
        return GetStoredLanguageFast();
    }

    private string GetStoredLanguageFast()
    {
        if (HasSettingsFile())
        {
            CounterSettings settings = LoadSettings();
            if (settings != null && !string.IsNullOrEmpty(settings.Language))
                return NormalizeLanguage(settings.Language);
        }
        string globalLang = GetGlobalStringRaw(VarLanguage);
        return !string.IsNullOrEmpty(globalLang) ? NormalizeLanguage(globalLang) : DetectSystemLanguage();
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return DetectSystemLanguage();
        string s = raw.Trim().ToLowerInvariant().Replace("_", "-");
        switch (s)
        {
            case "custom": case "eigen": case "benutzerdefiniert": return "custom";
            case "de": case "german": case "deutsch": case "deu": return "de";
            case "en": case "english": case "eng": return "en";
            case "es": case "spanish": case "espanol": case "español": case "esp": return "es";
            case "fr": case "french": case "francais": case "français": case "fra": return "fr";
            case "pt": case "pt-br": case "ptbr": case "portuguese": case "portugues": case "português": case "por": return "pt-br";
            case "tr": case "turkish": case "turkce": case "türkçe": case "tur": return "tr";
            case "nl": case "dutch": case "nederlands": case "nld": return "nl";
            case "pl": case "polish": case "polski": case "pol": return "pl";
            default: return "en";
        }
    }

    private void SyncSettingsFromArgs(string lang)
    {
        string normalized = NormalizeLanguage(lang);
        if (!string.IsNullOrEmpty(GetArgString("counterLanguage")))
            SetVar(VarLanguage, normalized);

        string chkUpd = GetArgString("counterCheckForUpdates");
        if (!string.IsNullOrEmpty(chkUpd))
            SetVar(VarCheckForUpdates, ParseBoolLoose(chkUpd, true) ? "true" : "false");

        string notifyChat = GetArgString("counterUpdateNotifyChat");
        if (!string.IsNullOrEmpty(notifyChat))
            SetVar(VarUpdateNotifyChat, ParseBoolLoose(notifyChat, true) ? "true" : "false");

        string updChan = GetArgString("counterUpdateChannel");
        if (!string.IsNullOrEmpty(updChan))
            SetVar(VarUpdateChannel, NormalizeUpdateChannel(updChan));

        string allowNeg = GetArgString("counterAllowNegative");
        if (!string.IsNullOrEmpty(allowNeg))
            SetVar(VarAllowNegative, ParseBoolLoose(allowNeg, true) ? "true" : "false");

        string delSec = GetArgString("counterDeleteConfirmSeconds");
        if (!string.IsNullOrEmpty(delSec) && int.TryParse(delSec, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sec))
            SetVar(VarDeleteConfirmSeconds, ClampInt(sec, 5, 300).ToString(CultureInfo.InvariantCulture));

        // Only persist custom messages when language is explicitly set to 'custom'
        if (normalized == "custom")
        {
            for (int i = 0; i < CustomMessageKeys.Length; i++)
            {
                string key = CustomMessageKeys[i];
                string val = GetArgStringRaw(key);
                if (!string.IsNullOrEmpty(val))
                    SetVar(GlobalPrefix + key, val);
            }
        }
    }

    private string Msg(string key, string lang)
    {
        string normalized = NormalizeLanguage(lang);
        if (normalized == "custom")
        {
            string argVal = GetArgStringRaw(key);
            if (!string.IsNullOrEmpty(argVal))
            {
                SetVar(GlobalPrefix + key, argVal);
                return argVal;
            }
            if (HasSettingsFile())
            {
                CounterSettings settings = LoadSettings();
                if (settings != null && settings.CustomMessages != null &&
                    settings.CustomMessages.TryGetValue(key, out string jsonVal) &&
                    !string.IsNullOrEmpty(jsonVal))
                {
                    return jsonVal;
                }
            }
            string savedVal = GetGlobalStringPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(savedVal))
                return savedVal;

            return GetBuiltInMessage(key, "en");
        }
        return GetBuiltInMessage(key, normalized);
    }

    private string GetBuiltInMessage(string key, string lang)
    {
        switch (lang)
        {
            case "en": return GetMessagesEn(key);
            case "es": return GetMessagesEs(key);
            case "fr": return GetMessagesFr(key);
            case "pt-br": return GetMessagesPtBr(key);
            case "tr": return GetMessagesTr(key);
            case "nl": return GetMessagesNl(key);
            case "pl": return GetMessagesPl(key);
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesDe(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Counter '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Counter '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ Counter '%name%' [%category%] ist jetzt %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Alle %count% Counter für '%name%' sind jetzt %state%.";
            case "counterMsgStateVisible": return "eingeblendet";
            case "counterMsgStateHidden": return "ausgeblendet";
            case "counterMsgCreated": return "✅ Counter '%name%' erstellt! [Typ: %type% | Kategorie: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ Counter '%name%' [%category%] existiert bereits!";
            case "counterMsgNotFound": return "❌ Counter '%name%' existiert für die Kategorie '%category%' nicht.";
            case "counterMsgDeleteConfirm": return "⚠️ BIST DU SICHER? Gib '!%name% delete' innerhalb von %seconds%s erneut ein, um den Counter [%category%] zu löschen.";
            case "counterMsgDeleted": return "🗑️ Counter '%name%' [%category%] wurde endgültig gelöscht.";
            case "counterMsgPermissionDenied": return "❌ %user%, du hast keine Berechtigung für diesen Befehl! (Benötigt: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Ungültige Zahl übergeben.";
            case "counterMsgNegativeNotAllowed": return "❌ Der Counter '%name%' darf nicht negativ werden.";
            case "counterMsgSetSyntax": return "ℹ️ Syntax: !%name% = <Wert>";
            case "counterMsgUnknownAction": return "❓ Unbekannter Befehl '%action%'. Nutze: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Es ist ein unerwarteter Fehler aufgetreten.";
            case "counterMsgUpdateAvailable": return "🔔 Counter System-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System ist auf dem neuesten Stand (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.";
            case "counterMsgUpdateDenied": return "❌ %user%, nur der Broadcaster darf den Update-Check ausführen!";
            case "counterMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, nur der Broadcaster darf das Update herunterladen!";
            default: return "";
        }
    }

    private string GetMessagesEn(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Counter '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Counter '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ Counter '%name%' [%category%] is now %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ All %count% counters for '%name%' are now %state%.";
            case "counterMsgStateVisible": return "visible";
            case "counterMsgStateHidden": return "hidden";
            case "counterMsgCreated": return "✅ Counter '%name%' created! [Type: %type% | Category: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ Counter '%name%' [%category%] already exists!";
            case "counterMsgNotFound": return "❌ Counter '%name%' does not exist for category '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ ARE YOU SURE? Type '!%name% delete' again within %seconds%s to permanently delete [%category%].";
            case "counterMsgDeleted": return "🗑️ Counter '%name%' [%category%] has been permanently deleted.";
            case "counterMsgPermissionDenied": return "❌ %user%, you don't have permission to use this command! (Required: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Invalid number provided.";
            case "counterMsgNegativeNotAllowed": return "❌ Counter '%name%' cannot go below zero.";
            case "counterMsgSetSyntax": return "ℹ️ Syntax: !%name% = <value>";
            case "counterMsgUnknownAction": return "❓ Unknown command '%action%'. Use: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ An unexpected error occurred.";
            case "counterMsgUpdateAvailable": return "🔔 Counter System update available! Current: v%currentVersion% → Latest: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System is up to date (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Update check failed (current: v%currentVersion%). Check Streamer.bot logs for details.";
            case "counterMsgUpdateDenied": return "❌ %user%, only the broadcaster can run the update check!";
            case "counterMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% saved (%filePath%) & copied to clipboard! In Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% saved to: %filePath% (copy contents → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Failed to download update v%latestVersion%. Check Streamer.bot logs for details.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, only the broadcaster can download updates!";
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesEs(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Contador '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Contador '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ El contador '%name%' [%category%] ahora está %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Todos los %count% contadores de '%name%' ahora están %state%.";
            case "counterMsgStateVisible": return "visible";
            case "counterMsgStateHidden": return "oculto";
            case "counterMsgCreated": return "✅ ¡Contador '%name%' creado! [Tipo: %type% | Categoría: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ ¡El contador '%name%' [%category%] ya existe!";
            case "counterMsgNotFound": return "❌ El contador '%name%' no existe para la categoría '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ ¿ESTÁS SEGURO? Escribe '!%name% delete' de nuevo en %seconds%s para eliminar [%category%].";
            case "counterMsgDeleted": return "🗑️ El contador '%name%' [%category%] ha sido eliminado permanentemente.";
            case "counterMsgPermissionDenied": return "❌ %user%, no tienes permiso para usar este comando. (Requerido: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Número no válido.";
            case "counterMsgNegativeNotAllowed": return "❌ El contador '%name%' no puede ser negativo.";
            case "counterMsgSetSyntax": return "ℹ️ Sintaxis: !%name% = <valor>";
            case "counterMsgUnknownAction": return "❓ Comando desconocido '%action%'. Usa: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Ocurrió un error inesperado.";
            case "counterMsgUpdateAvailable": return "🔔 ¡Actualización de Counter System disponible! Actual: v%currentVersion% → Nueva: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System está actualizado (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Error al comprobar actualizaciones (actual: v%currentVersion%). Revisa el registro de Streamer.bot.";
            case "counterMsgUpdateDenied": return "❌ %user%, ¡solo el broadcaster puede comprobar actualizaciones!";
            case "counterMsgUpdateDownloadSuccess": return "📦 ¡Actualización v%latestVersion% guardada (%filePath%) y copiada al portapapeles! En Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Actualización v%latestVersion% guardada en: %filePath% (copia el contenido → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Error al descargar la actualización v%latestVersion%. Revisa el registro de Streamer.bot.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, ¡solo el broadcaster puede descargar actualizaciones!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesFr(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Compteur '%name%' [%category%] : %amount%";
            case "counterMsgUpdated": return "📊 Compteur '%name%' [%category%] : %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ Le compteur '%name%' [%category%] est maintenant %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Les %count% compteurs pour '%name%' sont maintenant %state%.";
            case "counterMsgStateVisible": return "visible";
            case "counterMsgStateHidden": return "masqué";
            case "counterMsgCreated": return "✅ Compteur '%name%' créé ! [Type : %type% | Catégorie : %category%]";
            case "counterMsgAlreadyExists": return "⚠️ Le compteur '%name%' [%category%] existe déjà !";
            case "counterMsgNotFound": return "❌ Le compteur '%name%' n'existe pas pour la catégorie '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ ÊTES-VOUS SÛR ? Tapez '!%name% delete' dans les %seconds%s pour supprimer [%category%].";
            case "counterMsgDeleted": return "🗑️ Le compteur '%name%' [%category%] a été définitivement supprimé.";
            case "counterMsgPermissionDenied": return "❌ %user%, vous n'avez pas la permission d'utiliser cette commande ! (Requis : %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Nombre invalide.";
            case "counterMsgNegativeNotAllowed": return "❌ Le compteur '%name%' ne peut pas être négatif.";
            case "counterMsgSetSyntax": return "ℹ️ Syntaxe : !%name% = <valeur>";
            case "counterMsgUnknownAction": return "❓ Commande inconnue '%action%'. Utilisez : status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Une erreur inattendue s'est produite.";
            case "counterMsgUpdateAvailable": return "🔔 Mise à jour Counter System disponible ! Actuelle : v%currentVersion% → Nouvelle : v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System est à jour (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Échec de la vérification de mise à jour (actuelle : v%currentVersion%). Voir les logs Streamer.bot.";
            case "counterMsgUpdateDenied": return "❌ %user%, seul le broadcaster peut vérifier les mises à jour !";
            case "counterMsgUpdateDownloadSuccess": return "📦 Mise à jour v%latestVersion% enregistrée (%filePath%) et copiée dans le presse-papiers ! Streamer.bot : Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Mise à jour v%latestVersion% enregistrée dans : %filePath% (copiez le contenu → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Échec du téléchargement de la mise à jour v%latestVersion%. Voir les logs Streamer.bot.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, seul le broadcaster peut télécharger les mises à jour !";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPtBr(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Contador '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Contador '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ O contador '%name%' [%category%] agora está %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Todos os %count% contadores de '%name%' agora estão %state%.";
            case "counterMsgStateVisible": return "visível";
            case "counterMsgStateHidden": return "oculto";
            case "counterMsgCreated": return "✅ Contador '%name%' criado! [Tipo: %type% | Categoria: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ O contador '%name%' [%category%] já existe!";
            case "counterMsgNotFound": return "❌ O contador '%name%' não existe para a categoria '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ TEM CERTEZA? Digite '!%name% delete' novamente em %seconds%s para excluir [%category%].";
            case "counterMsgDeleted": return "🗑️ O contador '%name%' [%category%] foi excluído permanentemente.";
            case "counterMsgPermissionDenied": return "❌ %user%, você não tem permissão para usar este comando! (Necessário: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Número inválido informado.";
            case "counterMsgNegativeNotAllowed": return "❌ O contador '%name%' não pode ficar negativo.";
            case "counterMsgSetSyntax": return "ℹ️ Sintaxe: !%name% = <valor>";
            case "counterMsgUnknownAction": return "❓ Comando desconhecido '%action%'. Use: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Ocorreu um erro inesperado.";
            case "counterMsgUpdateAvailable": return "🔔 Atualização de Counter System disponível! Atual: v%currentVersion% → Nova: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System está atualizado (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Falha ao verificar atualizações (atual: v%currentVersion%). Veja os logs do Streamer.bot.";
            case "counterMsgUpdateDenied": return "❌ %user%, apenas o broadcaster pode verificar atualizações!";
            case "counterMsgUpdateDownloadSuccess": return "📦 Atualização v%latestVersion% salva (%filePath%) e copiada para a área de transferência! Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Atualização v%latestVersion% salva em: %filePath% (copie o conteúdo → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Falha ao baixar a atualização v%latestVersion%. Veja os logs do Streamer.bot.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, apenas o broadcaster pode baixar atualizações!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesTr(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Sayaç '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Sayaç '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ '%name%' [%category%] sayacı artık %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ '%name%' için tüm %count% sayaç artık %state%.";
            case "counterMsgStateVisible": return "görünür";
            case "counterMsgStateHidden": return "gizli";
            case "counterMsgCreated": return "✅ '%name%' sayacı oluşturuldu! [Tür: %type% | Kategori: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ '%name%' [%category%] sayacı zaten mevcut!";
            case "counterMsgNotFound": return "❌ '%name%' sayacı '%category%' kategorisi için bulunamadı.";
            case "counterMsgDeleteConfirm": return "⚠️ EMİN MİSİN? [%category%] sayacını silmek için %seconds%s içinde tekrar '!%name% delete' yaz.";
            case "counterMsgDeleted": return "🗑️ '%name%' [%category%] sayacı kalıcı olarak silindi.";
            case "counterMsgPermissionDenied": return "❌ %user%, bu komutu kullanma yetkiniz yok! (Gerekli: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Geçersiz sayı girildi.";
            case "counterMsgNegativeNotAllowed": return "❌ '%name%' sayacı negatif olamaz.";
            case "counterMsgSetSyntax": return "ℹ️ Kullanım: !%name% = <değer>";
            case "counterMsgUnknownAction": return "❓ Bilinmeyen komut '%action%'. Kullanım: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Beklenmeyen bir hata oluştu.";
            case "counterMsgUpdateAvailable": return "🔔 Counter System güncellemesi mevcut! Mevcut: v%currentVersion% → Yeni: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System güncel (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Güncelleme kontrolü başarısız (mevcut: v%currentVersion%). Streamer.bot loglarını kontrol edin.";
            case "counterMsgUpdateDenied": return "❌ %user%, güncelleme kontrolünü sadece yayıncı çalıştırabilir!";
            case "counterMsgUpdateDownloadSuccess": return "📦 v%latestVersion% güncellemesi kaydedildi (%filePath%) ve panoya kopyalandı! Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 v%latestVersion% güncellemesi şuraya kaydedildi: %filePath% (içeriği kopyala → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ v%latestVersion% güncellemesi indirilemedi. Streamer.bot loglarını kontrol edin.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, güncellemeleri sadece yayıncı indirebilir!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesNl(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Teller '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Teller '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ Teller '%name%' [%category%] is nu %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Alle %count% tellers voor '%name%' zijn nu %state%.";
            case "counterMsgStateVisible": return "zichtbaar";
            case "counterMsgStateHidden": return "verborgen";
            case "counterMsgCreated": return "✅ Teller '%name%' aangemaakt! [Type: %type% | Categorie: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ Teller '%name%' [%category%] bestaat al!";
            case "counterMsgNotFound": return "❌ Teller '%name%' bestaat niet voor categorie '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ WEET JE HET ZEKER? Typ '!%name% delete' binnen %seconds%s opnieuw om [%category%] te verwijderen.";
            case "counterMsgDeleted": return "🗑️ Teller '%name%' [%category%] is definitief verwijderd.";
            case "counterMsgPermissionDenied": return "❌ %user%, je hebt geen rechten voor dit commando! (Vereist: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Ongeldig getal opgegeven.";
            case "counterMsgNegativeNotAllowed": return "❌ Teller '%name%' mag niet negatief worden.";
            case "counterMsgSetSyntax": return "ℹ️ Syntax: !%name% = <waarde>";
            case "counterMsgUnknownAction": return "❓ Onbekend commando '%action%'. Gebruik: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Er is een onverwachte fout opgetreden.";
            case "counterMsgUpdateAvailable": return "🔔 Counter System-update beschikbaar! Huidig: v%currentVersion% → Nieuw: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System is up-to-date (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Update-controle mislukt (huidig: v%currentVersion%). Controleer de Streamer.bot-logs.";
            case "counterMsgUpdateDenied": return "❌ %user%, alleen de broadcaster mag op updates controleren!";
            case "counterMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% opgeslagen (%filePath%) & naar klembord gekopieerd! Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% opgeslagen in: %filePath% (kopieer inhoud → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Downloaden van update v%latestVersion% mislukt. Controleer de Streamer.bot-logs.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, alleen de broadcaster mag updates downloaden!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPl(string key)
    {
        switch (key)
        {
            case "counterMsgStatus": return "📊 Licznik '%name%' [%category%]: %amount%";
            case "counterMsgUpdated": return "📊 Licznik '%name%' [%category%]: %oldAmount% ➔ %newAmount%";
            case "counterMsgVisibilityChanged": return "👁️ Licznik '%name%' [%category%] jest teraz %state%.";
            case "counterMsgVisibilityChangedAll": return "👁️ Wszystkie %count% liczniki dla '%name%' są teraz %state%.";
            case "counterMsgStateVisible": return "widoczny";
            case "counterMsgStateHidden": return "ukryty";
            case "counterMsgCreated": return "✅ Licznik '%name%' utworzony! [Typ: %type% | Kategoria: %category%]";
            case "counterMsgAlreadyExists": return "⚠️ Licznik '%name%' [%category%] już istnieje!";
            case "counterMsgNotFound": return "❌ Licznik '%name%' nie istnieje dla kategorii '%category%'.";
            case "counterMsgDeleteConfirm": return "⚠️ NA PEWNO? Wpisz '!%name% delete' ponownie w ciągu %seconds%s, aby usunąć [%category%].";
            case "counterMsgDeleted": return "🗑️ Licznik '%name%' [%category%] został trwale usunięty.";
            case "counterMsgPermissionDenied": return "❌ %user%, nie masz uprawnień do użycia tej komendy! (Wymagane: %requiredRight%)";
            case "counterMsgInvalidNumber": return "❌ Podano nieprawidłową liczbę.";
            case "counterMsgNegativeNotAllowed": return "❌ Licznik '%name%' nie może być ujemny.";
            case "counterMsgSetSyntax": return "ℹ️ Składnia: !%name% = <wartość>";
            case "counterMsgUnknownAction": return "❓ Nieznana komenda '%action%'. Użyj: status, +, -, =, create, delete, show, hide";
            case "counterMsgError": return "⚠️ Wystąpił nieoczekiwany błąd.";
            case "counterMsgUpdateAvailable": return "🔔 Dostępna aktualizacja Counter System! Obecna: v%currentVersion% → Nowa: v%latestVersion% | %url%";
            case "counterMsgUpdateUpToDate": return "✅ Counter System jest aktualny (v%currentVersion%).";
            case "counterMsgUpdateCheckFailed": return "⚠️ Sprawdzanie aktualizacji nie powiodło się (obecna: v%currentVersion%). Sprawdź logi Streamer.bot.";
            case "counterMsgUpdateDenied": return "❌ %user%, tylko streamer może sprawdzać aktualizacje!";
            case "counterMsgUpdateDownloadSuccess": return "📦 Aktualizacja v%latestVersion% zapisana (%filePath%) i skopiowana do schowka! Streamer.bot: Import → Ctrl+V → Import.";
            case "counterMsgUpdateDownloadFileOnly": return "📦 Aktualizacja v%latestVersion% zapisana w: %filePath% (skopiuj zawartość → Streamer.bot → Import).";
            case "counterMsgUpdateDownloadFailed": return "❌ Pobieranie aktualizacji v%latestVersion% nie powiodło się. Sprawdź logi Streamer.bot.";
            case "counterMsgUpdateDownloadDenied": return "❌ %user%, tylko streamer może pobierać aktualizacje!";
            default: return GetMessagesEn(key);
        }
    }

    // =========================================================================
    // GITHUB CHANGELOG LOADER (ASYNC)
    // =========================================================================
    private class ChangelogEntry
    {
        public string Badge { get; set; }
        public string RefCode { get; set; }
        public string DateText { get; set; }
        public string Title { get; set; }
        public string Details { get; set; }
        public string Url { get; set; }
    }

    private string FormatIsoLocalShort(string rawIso)
    {
        if (TryParseIsoUtc(rawIso, out DateTime dt))
            return dt.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        return !string.IsNullOrEmpty(rawIso) && rawIso.Length >= 10 ? rawIso.Substring(0, 10) : "";
    }

    private List<ChangelogEntry> FetchRepositoryChangelog(string mode, bool forceRefresh, out string errorMsg)
    {
        errorMsg = "";
        bool isDev = !string.Equals(mode, "stable", StringComparison.OrdinalIgnoreCase);
        string cacheKey = isDev ? "dev" : "stable";

        lock (StateLock)
        {
            if (!forceRefresh && ChangelogCache.TryGetValue(cacheKey, out List<ChangelogEntry> cached) && cached != null)
                return cached;
        }

        var items = new List<ChangelogEntry>();
        string apiUrl = isDev ? GitHubDevCommitsListUrl : GitHubReleasesListUrl;

        try
        {
            string json = FetchChangelogJson(apiUrl, UpdateDownloadTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                errorMsg = "Keine Antwort von GitHub.";
                return items;
            }

            JArray arr = JArray.Parse(json);
            for (int i = 0; i < arr.Count; i++)
            {
                JObject obj = arr[i] as JObject;
                if (obj == null) continue;

                if (isDev)
                {
                    string sha = (obj["sha"] != null ? obj["sha"].ToString() : "").Trim();
                    string shortSha = sha.Length >= 7 ? sha.Substring(0, 7) : sha;
                    string htmlUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
                    if (htmlUrl == GitHubReleasesFallbackUrl)
                        htmlUrl = GitHubDevCommitsWebUrl;

                    JObject commitObj = obj["commit"] as JObject;
                    string rawMsg = commitObj != null && commitObj["message"] != null ? commitObj["message"].ToString() : "";
                    string dateRaw = "";
                    if (commitObj != null)
                    {
                        JObject authorObj = commitObj["author"] as JObject;
                        if (authorObj != null && authorObj["date"] != null)
                            dateRaw = authorObj["date"].ToString();
                    }

                    string[] lines = rawMsg.Replace("\r\n", "\n").Split('\n');
                    string title = lines.Length > 0 ? lines[0].Trim() : "(ohne Nachricht)";
                    StringBuilder detailSb = new StringBuilder();
                    for (int l = 1; l < lines.Length; l++)
                    {
                        string ln = lines[l].Trim();
                        if (ln.Length == 0) continue;
                        if (detailSb.Length > 0) detailSb.Append("\n");
                        detailSb.Append(ln);
                        if (detailSb.Length >= 280) break;
                    }

                    string badge = "CHORE";
                    string lowerTitle = title.ToLowerInvariant();
                    if (lowerTitle.StartsWith("fix") || lowerTitle.Contains("bugfix") || lowerTitle.Contains("hotfix")) badge = "FIX";
                    else if (lowerTitle.StartsWith("feat") || lowerTitle.StartsWith("add ")) badge = "FEAT";
                    else if (lowerTitle.StartsWith("refactor") || lowerTitle.StartsWith("perf") || lowerTitle.StartsWith("improve") || lowerTitle.StartsWith("style")) badge = "IMPROVE";
                    else if (lowerTitle.StartsWith("docs")) badge = "DOCS";
                    else if (lowerTitle.StartsWith("release") || lowerTitle.StartsWith("v")) badge = "RELEASE";

                    items.Add(new ChangelogEntry
                    {
                        Badge = badge,
                        RefCode = shortSha,
                        DateText = FormatIsoLocalShort(dateRaw),
                        Title = title,
                        Details = detailSb.ToString(),
                        Url = htmlUrl
                    });
                }
                else
                {
                    bool isDraft = obj["draft"] != null && obj["draft"].Value<bool>();
                    if (isDraft) continue;

                    string tag = (obj["tag_name"] != null ? obj["tag_name"].ToString() : "").Trim();
                    string name = (obj["name"] != null ? obj["name"].ToString() : "").Trim();
                    if (string.IsNullOrEmpty(name)) name = tag;
                    string published = obj["published_at"] != null ? obj["published_at"].ToString() : "";
                    string body = (obj["body"] != null ? obj["body"].ToString() : "").Replace("\r\n", "\n").Trim();
                    if (body.Length > 420)
                        body = body.Substring(0, 417).TrimEnd() + "...";
                    string htmlUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString() : "");
                    if (htmlUrl == GitHubReleasesFallbackUrl)
                        htmlUrl = GitHubReleasesWebUrl;

                    items.Add(new ChangelogEntry
                    {
                        Badge = "RELEASE",
                        RefCode = tag,
                        DateText = FormatIsoLocalShort(published),
                        Title = name,
                        Details = body,
                        Url = htmlUrl
                    });
                }
            }

            lock (StateLock)
            {
                ChangelogCache[cacheKey] = items;
            }
        }
        catch (Exception ex)
        {
            errorMsg = SanitizeLogText(ex.Message);
        }

        return items;
    }

    // =========================================================================
    // NATIVE WPF + XAML DARK-MODE SETTINGS-GUI (STA THREAD + DWM DARK TITLEBAR)
    // =========================================================================
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static void TryEnableDarkTitleBar(IntPtr handle)
    {
        try
        {
            if (handle == IntPtr.Zero) return;
            int useDark = 1;
            if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
        }
        catch { }
    }

    private ImageSource CreateCounterWindowIcon()
    {
        try
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                // Counter chassis (dark slate with Twitch purple border)
                var bodyBrush = new SolidColorBrush(Color.FromRgb(28, 28, 38));
                var purplePen = new Pen(new SolidColorBrush(Color.FromRgb(145, 70, 255)), 2.2);
                dc.DrawRoundedRectangle(bodyBrush, purplePen, new Rect(2, 2, 28, 28), 5, 5);

                // LED display bar
                var lcdBrush = new SolidColorBrush(Color.FromRgb(18, 18, 28));
                var innerPen = new Pen(new SolidColorBrush(Color.FromRgb(72, 72, 98)), 1.0);
                dc.DrawRoundedRectangle(lcdBrush, innerPen, new Rect(5.5, 6.5, 21, 9), 2, 2);

                // Segment bars inside display
                var accentCyan = new SolidColorBrush(Color.FromRgb(169, 112, 255));
                dc.DrawRoundedRectangle(accentCyan, null, new Rect(8, 9.5, 6, 3), 1, 1);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(240, 240, 248)), null, new Rect(16, 9.5, 8, 3), 1, 1);

                // Plus button badge bottom-right
                var greenBrush = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                var whitePen = new Pen(new SolidColorBrush(Color.FromRgb(255, 255, 255)), 1.8);
                dc.DrawEllipse(greenBrush, null, new Point(21, 22), 5.5, 5.5);
                dc.DrawLine(whitePen, new Point(21, 19), new Point(21, 25));
                dc.DrawLine(whitePen, new Point(18, 22), new Point(24, 22));

                // Left minus/reset dot
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(110, 110, 140)), null, new Rect(6.5, 20.5, 6, 3), 1.2, 1.2);
            }

            var bmp = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void OpenDirectoryInExplorer(string dirPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dirPath)) return;
            Directory.CreateDirectory(dirPath);
            Process.Start(new ProcessStartInfo { FileName = dirPath, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not open directory: {SanitizeLogText(ex.Message)}");
        }
    }

    private void RunSettingsGuiThread()
    {
        try
        {
            Window win = BuildSettingsWindow();
            lock (UiLock)
            {
                ActiveSettingsWindow = win;
            }

            win.Closed += delegate
            {
                lock (UiLock)
                {
                    if (ActiveSettingsWindow == win)
                        ActiveSettingsWindow = null;
                }
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            };

            win.Show();
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} WPF Settings GUI error: {SanitizeLogText(ex.Message)}");
        }
    }

    private class PluginVarDescriptor
    {
        public string Key { get; set; }
        public string Category { get; set; }
        public string Type { get; set; } // "int", "long", "bool", "string"
        public string DefaultValue { get; set; }
        public string Description { get; set; }
        public bool Persisted { get; set; }

        public PluginVarDescriptor(string key, string category, string type, string defaultValue, string description, bool persisted = true)
        {
            Key = key;
            Category = category;
            Type = type;
            DefaultValue = defaultValue;
            Description = description;
            Persisted = persisted;
        }
    }

    private PluginVarDescriptor[] GetKnownPluginVariables()
    {
        var list = new List<PluginVarDescriptor>
        {
            new PluginVarDescriptor(VarKnownCounters, "Aktive Counter", "string", "[]", "Liste aller bekannten Counter-GlobalVars (JSON-Array)"),
            new PluginVarDescriptor(VarLanguage, "Konfiguration", "string", "de", "Gespeicherte Sprache (Legacy / Sync)"),
            new PluginVarDescriptor(VarAllowNegative, "Konfiguration", "bool", "false", "Negative Counter-Werte erlauben"),
            new PluginVarDescriptor(VarDeleteConfirmSeconds, "Konfiguration", "int", "30", "Bestätigungszeitraum zum Löschen eines Counters (Sekunden)"),
            new PluginVarDescriptor(VarCheckForUpdates, "Updater & System", "bool", "true", "Automatische Update-Prüfung aktiv"),
            new PluginVarDescriptor(VarUpdateNotifyChat, "Updater & System", "bool", "true", "Update-Hinweis im Chat senden"),
            new PluginVarDescriptor(VarUpdateChannel, "Updater & System", "string", DefaultUpdateChannel, "Aktiver Update-Kanal (stable / dev)"),
            new PluginVarDescriptor(VarScriptVersion, "Updater & System", "string", ScriptVersion, "Installierte Script-Version"),
            new PluginVarDescriptor(VarLatestVersion, "Updater & System", "string", "", "Zuletzt ermittelte Zielversion"),
            new PluginVarDescriptor(VarUpdateAvailable, "Updater & System", "string", "false", "Update verfügbar (true / false)"),
            new PluginVarDescriptor(VarLastUpdateCheckIso, "Updater & System", "string", "", "Letzte Update-Prüfung (ISO-8601 UTC)"),
            new PluginVarDescriptor(VarLastManualUpdateIso, "Updater & System", "string", "", "Letzte manuelle Update-Prüfung"),
            new PluginVarDescriptor(VarInstalledDevSha, "Updater & System", "string", "", "Installierter Dev-Commit-SHA"),
            new PluginVarDescriptor(VarLatestDevSha, "Updater & System", "string", "", "Aktuellster Dev-Commit-SHA auf GitHub")
        };
        try
        {
            DiscoverAndSyncKnownCounters();
            List<string> known = GetKnownCounterVarNames();
            var seen = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < known.Count; i++)
            {
                string ck = known[i];
                if (!string.IsNullOrWhiteSpace(ck) && !seen.ContainsKey(ck))
                {
                    seen[ck] = true;
                    list.Add(new PluginVarDescriptor(ck, "Aktive Counter", "string", "{}", "Counter-Daten & Werte (JSON)"));
                }
            }
        }
        catch { }
        return list.ToArray();
    }

    private string ReadLivePluginVariable(string key, string type, bool persisted)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<int>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<long>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<bool>(key, persisted) ? "true" : "false";
            object rawObj = CPH.GetGlobalVar<object>(key, persisted);
            return rawObj != null ? rawObj.ToString() : "";
        }
        catch
        {
            return "";
        }
    }

    private bool WriteLivePluginVariable(string key, string type, string rawValue, bool persisted, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(key))
        {
            error = "Variablenname darf nicht leer sein.";
            return false;
        }
        string cleanKey = key.Trim();
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
            {
                int parsedInt;
                if (!int.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedInt))
                {
                    error = "Ungültige Ganzzahl für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedInt, persisted);
                return true;
            }
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
            {
                long parsedLong;
                if (!long.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedLong))
                {
                    error = "Ungültige Ganzzahl (long) für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedLong, persisted);
                return true;
            }
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = (rawValue ?? "").Trim();
                bool parsedBool = string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
                                  trimmed == "1" ||
                                  string.Equals(trimmed, "yes", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(trimmed, "on", StringComparison.OrdinalIgnoreCase);
                CPH.SetGlobalVar(cleanKey, parsedBool, persisted);
                return true;
            }
            CPH.SetGlobalVar(cleanKey, rawValue ?? "", persisted);
            return true;
        }
        catch (Exception ex)
        {
            error = SanitizeLogText(ex.Message);
            return false;
        }
    }

    protected virtual string BuildSettingsXaml()
    {
        return @"<Window
  xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
  xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
  Title=""Counter System Settings""
  Width=""980"" Height=""710"" MinWidth=""860"" MinHeight=""620""
  WindowStartupLocation=""CenterScreen""
  Background=""#1C1C23"" Foreground=""#F0F0F8"" FontFamily=""Segoe UI"" FontSize=""13""
  UseLayoutRounding=""True"" SnapsToDevicePixels=""True"">

  <Window.Resources>
    <SolidColorBrush x:Key=""BgWindow"" Color=""#1C1C23""/>
    <SolidColorBrush x:Key=""BgBar"" Color=""#16161C""/>
    <SolidColorBrush x:Key=""BgNav"" Color=""#191920""/>
    <SolidColorBrush x:Key=""BgCard"" Color=""#23232D""/>
    <SolidColorBrush x:Key=""BgInput"" Color=""#17171E""/>
    <SolidColorBrush x:Key=""BorderSubtle"" Color=""#323242""/>
    <SolidColorBrush x:Key=""BorderInput"" Color=""#3A3A4C""/>
    <SolidColorBrush x:Key=""AccentPurple"" Color=""#9146FF""/>
    <SolidColorBrush x:Key=""AccentPurpleHover"" Color=""#A970FF""/>
    <SolidColorBrush x:Key=""TextPrimary"" Color=""#F0F0F8""/>
    <SolidColorBrush x:Key=""TextMuted"" Color=""#9A9AB0""/>

    <Style x:Key=""CardStyle"" TargetType=""Border"">
      <Setter Property=""Background"" Value=""{StaticResource BgCard}""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderSubtle}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""CornerRadius"" Value=""8""/>
      <Setter Property=""Padding"" Value=""16,14""/>
    </Style>

    <Style x:Key=""CardTitleStyle"" TargetType=""TextBlock"">
      <Setter Property=""Foreground"" Value=""#D7C2FF""/>
      <Setter Property=""FontWeight"" Value=""Bold""/>
      <Setter Property=""FontSize"" Value=""12.5""/>
      <Setter Property=""Margin"" Value=""0,0,0,8""/>
    </Style>

    <Style x:Key=""HintStyle"" TargetType=""TextBlock"">
      <Setter Property=""Foreground"" Value=""{StaticResource TextMuted}""/>
      <Setter Property=""FontSize"" Value=""11""/>
      <Setter Property=""TextWrapping"" Value=""Wrap""/>
    </Style>

    <Style x:Key=""DarkTextBox"" TargetType=""TextBox"">
      <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
      <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
      <Setter Property=""CaretBrush"" Value=""#A970FF""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderInput}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""TextBox"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""5"">
              <ScrollViewer x:Name=""PART_ContentHost"" Margin=""0""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsFocused"" Value=""True"">
                <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/>
              </Trigger>
              <Trigger Property=""IsEnabled"" Value=""False"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""#272733""/>
      <Setter Property=""Foreground"" Value=""#E8E8F4""/>
      <Setter Property=""BorderBrush"" Value=""#3C3C4E""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""14,7""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""FontSize"" Value=""12.5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#333344""/>
              </Trigger>
              <Trigger Property=""IsPressed"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.85""/>
              </Trigger>
              <Trigger Property=""IsEnabled"" Value=""False"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""PrimaryButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#9146FF""/>
      <Setter Property=""BorderBrush"" Value=""#A970FF""/>
      <Setter Property=""Foreground"" Value=""#FFFFFF""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#A970FF""/>
              </Trigger>
              <Trigger Property=""IsPressed"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#772CE8""/>
              </Trigger>
              <Trigger Property=""IsEnabled"" Value=""False"">
                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""AmberButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#2E2414""/>
      <Setter Property=""BorderBrush"" Value=""#F59E0B""/>
      <Setter Property=""Foreground"" Value=""#FCD34D""/>
    </Style>

    <Style x:Key=""DangerButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#331A1D""/>
      <Setter Property=""BorderBrush"" Value=""#EF4444""/>
      <Setter Property=""Foreground"" Value=""#FCA5A5""/>
    </Style>

    <Style x:Key=""NavButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""Transparent""/>
      <Setter Property=""Foreground"" Value=""#9A9AB0""/>
      <Setter Property=""BorderThickness"" Value=""0,0,0,2""/>
      <Setter Property=""BorderBrush"" Value=""Transparent""/>
      <Setter Property=""Padding"" Value=""14,10""/>
      <Setter Property=""FontSize"" Value=""13""/>
      <Setter Property=""FontWeight"" Value=""Medium""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#22222C""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""PurpleSlider"" TargetType=""Slider"">
      <Setter Property=""Minimum"" Value=""5""/>
      <Setter Property=""Maximum"" Value=""300""/>
      <Setter Property=""Height"" Value=""22""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Slider"">
            <Grid VerticalAlignment=""Center"">
              <Border Height=""8"" CornerRadius=""4"" Background=""#15151C"" BorderBrush=""#2E2E3D"" BorderThickness=""1""/>
              <Track x:Name=""PART_Track"">
                <Track.DecreaseRepeatButton>
                  <RepeatButton Command=""Slider.DecreaseLarge"" Focusable=""False"">
                    <RepeatButton.Template>
                      <ControlTemplate TargetType=""RepeatButton"">
                        <Border Height=""8"" CornerRadius=""4,0,0,4"">
                          <Border.Background>
                            <LinearGradientBrush StartPoint=""0,0"" EndPoint=""1,0"">
                              <GradientStop Color=""#772CE8"" Offset=""0""/>
                              <GradientStop Color=""#A970FF"" Offset=""1""/>
                            </LinearGradientBrush>
                          </Border.Background>
                        </Border>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton>
                  <RepeatButton Command=""Slider.IncreaseLarge"" Focusable=""False"">
                    <RepeatButton.Template>
                      <ControlTemplate TargetType=""RepeatButton"">
                        <Border Height=""8"" Background=""Transparent""/>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.IncreaseRepeatButton>
                <Track.Thumb>
                  <Thumb Width=""16"" Height=""16"">
                    <Thumb.Template>
                      <ControlTemplate TargetType=""Thumb"">
                        <Ellipse Fill=""#A970FF"" Stroke=""#FFFFFF"" StrokeThickness=""1.5""/>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkCheckBox"" TargetType=""CheckBox"">
      <Setter Property=""Foreground"" Value=""#E0E0F0""/>
      <Setter Property=""FontSize"" Value=""13""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""CheckBox"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""box"" Width=""17"" Height=""17"" CornerRadius=""4"" Background=""#16161D"" BorderBrush=""#52526B"" BorderThickness=""1.5"" Margin=""0,0,9,0"" VerticalAlignment=""Center"">
                <TextBlock x:Name=""chk"" Text=""✓"" Foreground=""#FFFFFF"" FontSize=""11"" FontWeight=""Bold"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""box"" Property=""Background"" Value=""#9146FF""/>
                <Setter TargetName=""box"" Property=""BorderBrush"" Value=""#A970FF""/>
                <Setter TargetName=""chk"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""box"" Property=""BorderBrush"" Value=""#A970FF""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkRadio"" TargetType=""RadioButton"">
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""FontSize"" Value=""13""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""RadioButton"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""outer"" Width=""16"" Height=""16"" CornerRadius=""8"" Background=""#16161D"" BorderBrush=""#6A6A84"" BorderThickness=""2"" Margin=""0,0,9,0"" VerticalAlignment=""Center"">
                <Ellipse x:Name=""dot"" Width=""7"" Height=""7"" Fill=""#A970FF"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""outer"" Property=""BorderBrush"" Value=""#A970FF""/>
                <Setter TargetName=""dot"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""outer"" Property=""BorderBrush"" Value=""#A970FF""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType=""ComboBoxItem"">
      <Setter Property=""Background"" Value=""#1C1C23""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""Padding"" Value=""10,6""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBoxItem"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsHighlighted"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#3A285C""/>
              </Trigger>
              <Trigger Property=""IsSelected"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#4D3182""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""DarkComboBox"" TargetType=""ComboBox"">
      <Setter Property=""Background"" Value=""#17171E""/>
      <Setter Property=""MinHeight"" Value=""32""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""BorderBrush"" Value=""#3A3A4C""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""10,5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBox"">
            <Grid MinHeight=""32"">
              <ToggleButton x:Name=""ToggleButton"" Focusable=""False"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"" ClickMode=""Press"">
                <ToggleButton.Template>
                  <ControlTemplate TargetType=""ToggleButton"">
                    <Border x:Name=""bd"" Background=""#17171E"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" CornerRadius=""5"">
                      <Grid>
                        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""28""/></Grid.ColumnDefinitions>
                        <TextBlock Grid.Column=""1"" Text=""▾"" Foreground=""#A8A8C0"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" FontSize=""12""/>
                      </Grid>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property=""IsMouseOver"" Value=""True"">
                        <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/>
                      </Trigger>
                      <Trigger Property=""IsChecked"" Value=""True"">
                        <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </ToggleButton.Template>
              </ToggleButton>
              <ContentPresenter IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" Margin=""10,0,28,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
              <Popup IsOpen=""{TemplateBinding IsDropDownOpen}"" Placement=""Bottom"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""240"" Background=""#1C1C23"" BorderBrush=""#52526B"" BorderThickness=""1"" CornerRadius=""6"" Margin=""0,2,0,0"" Padding=""2"">
                  <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                    <ItemsPresenter/>
                  </ScrollViewer>
                </Border>
              </Popup>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType=""ListBoxItem"">
      <Setter Property=""Foreground"" Value=""#D4D4E4""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ListBoxItem"">
            <Border x:Name=""bd"" Background=""Transparent"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"" Margin=""0,1"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#282836""/>
              </Trigger>
              <Trigger Property=""IsSelected"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#3A285C""/>
                <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                <Setter Property=""FontWeight"" Value=""SemiBold""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style TargetType=""ScrollBar"">
      <Setter Property=""Width"" Value=""8""/>
      <Setter Property=""MinWidth"" Value=""8""/>
      <Setter Property=""Background"" Value=""#15151C""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ScrollBar"">
            <Border Background=""#15151C"" CornerRadius=""4"" Margin=""2,0,0,0"">
              <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType=""Thumb"">
                        <Border x:Name=""thumbBd"" Background=""#3A3A4E"" CornerRadius=""4""/>
                        <ControlTemplate.Triggers>
                          <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""thumbBd"" Property=""Background"" Value=""#9146FF""/>
                          </Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Border>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <Style x:Key=""GreenButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#143222""/>
      <Setter Property=""BorderBrush"" Value=""#22C55E""/>
      <Setter Property=""Foreground"" Value=""#86EFAC""/>
    </Style>
  </Window.Resources>

  <DockPanel LastChildFill=""True"">
    <!-- HEADER -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgBar}"" BorderBrush=""{StaticResource BorderSubtle}"" BorderThickness=""0,0,0,1"" Padding=""18,10"">
      <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
        <TextBlock Text=""🔢 Counter System Settings"" Tag=""i18n:hdr_title"" FontSize=""15"" FontWeight=""Bold"" Foreground=""#F5F5FF"" VerticalAlignment=""Center""/>
        <Border Background=""#2E2248"" BorderBrush=""#6B3FA0"" BorderThickness=""1"" CornerRadius=""10"" Padding=""9,2"" Margin=""12,0,0,0"" VerticalAlignment=""Center"">
          <TextBlock x:Name=""TxtVerBadge"" Text=""v2.0.0-dev"" Foreground=""#C49BFF"" FontSize=""11"" FontWeight=""Bold""/>
        </Border>
        <Border x:Name=""BdChanBadge"" Background=""#3A2B12"" BorderBrush=""#B47409"" BorderThickness=""1"" CornerRadius=""10"" Padding=""9,2"" Margin=""8,0,0,0"" VerticalAlignment=""Center"">
          <TextBlock x:Name=""TxtChanBadge"" Text=""CHANNEL: DEV"" Foreground=""#FBBF24"" FontSize=""11"" FontWeight=""Bold""/>
        </Border>
      </StackPanel>
    </Border>

    <!-- NAV TABS -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgNav}"" BorderBrush=""{StaticResource BorderSubtle}"" BorderThickness=""0,0,0,1"" Padding=""12,0"">
      <StackPanel Orientation=""Horizontal"">
        <Button x:Name=""NavBtn0"" Content=""1. Allgemein &amp; Rechte"" Tag=""i18n:nav_0"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn1"" Content=""2. Counter-Verwaltung"" Tag=""i18n:nav_1"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn2"" Content=""3. Sprache &amp; Texte"" Tag=""i18n:nav_2"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn3"" Content=""4. Update &amp; Kanal"" Tag=""i18n:nav_3"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn4"" Content=""5. System &amp; Status"" Tag=""i18n:nav_4"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn5"" Content=""6. Changelog"" Tag=""i18n:nav_5"" Style=""{StaticResource NavButton}""/>
      </StackPanel>
    </Border>

    <!-- FOOTER -->
    <Border DockPanel.Dock=""Bottom"" Background=""{StaticResource BgBar}"" BorderBrush=""{StaticResource BorderSubtle}"" BorderThickness=""0,1,0,0"" Padding=""18,10"">
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""Auto""/>
        </Grid.ColumnDefinitions>
        <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
          <Ellipse x:Name=""EllStatusDot"" Width=""8"" Height=""8"" Fill=""#22C55E"" Margin=""0,0,8,0""/>
          <TextBlock x:Name=""TxtStatus"" Text=""settings.json geladen"" Foreground=""{StaticResource TextMuted}"" FontSize=""12"" VerticalAlignment=""Center""/>
        </StackPanel>
        <StackPanel Grid.Column=""1"" Orientation=""Horizontal"">
          <Button x:Name=""BtnDefaults"" Content=""↺ Standardwerte"" Tag=""i18n:btn_defaults"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" MinWidth=""125""/>
          <Button x:Name=""BtnCancel"" Content=""Schließen"" Tag=""i18n:btn_close"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
          <Button x:Name=""BtnSave"" Content=""💾 Speichern"" Tag=""i18n:btn_save"" Style=""{StaticResource PrimaryButton}"" MinWidth=""125""/>
        </StackPanel>
      </Grid>
    </Border>

    <!-- TAB CONTENT AREA -->
    <Grid Margin=""18,16"">

      <!-- TAB 1: ALLGEMEIN & RECHTE -->
      <Grid x:Name=""TabPanel0"" Visibility=""Visible"">
        <Grid.RowDefinitions>
          <RowDefinition Height=""Auto""/>
          <RowDefinition Height=""12""/>
          <RowDefinition Height=""*""/>
        </Grid.RowDefinitions>

        <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
          <StackPanel Orientation=""Horizontal"">
            <Button x:Name=""Tab1SubBtn0"" Content=""⚙️ Allgemein"" Tag=""i18n:subtab_general"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" Padding=""14,6""/>
            <Button x:Name=""Tab1SubBtn1"" Content=""🔧 Erweitert (Variablen)"" Tag=""i18n:subtab_vars"" Style=""{StaticResource DarkButton}"" Padding=""14,6""/>
          </StackPanel>
        </Border>

        <!-- TAB 1 SUBMENÜ 0: ALLGEMEIN -->
        <Grid x:Name=""Tab1SubPanel0"" Grid.Row=""2"" Visibility=""Visible"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""⚙️ ALLGEMEINES VERHALTEN"" Tag=""i18n:t1_gen_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <TextBlock Text=""Standard-Aktion ohne Parameter (COUNTER_default_action)"" Tag=""i18n:t1_def_act_lbl"" Margin=""0,0,0,4""/>
              <ComboBox x:Name=""CmbDefaultAction"" Style=""{StaticResource DarkComboBox}"" Height=""32"" Margin=""0,0,0,4""/>
              <TextBlock Text=""Wird ausgeführt, wenn nur '!counter' ohne Argument geschrieben wird."" Tag=""i18n:t1_def_act_hint"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,14""/>

              <DockPanel Margin=""0,0,0,4"">
                <TextBlock x:Name=""LblDeleteConfirmSec"" DockPanel.Dock=""Right"" Text=""60 s"" Foreground=""#C49BFF"" FontWeight=""Bold"" VerticalAlignment=""Center""/>
                <TextBlock Text=""Lösch-Bestätigungsfenster (Sekunden, 5–300)"" Tag=""i18n:t1_del_sec_lbl"" VerticalAlignment=""Center""/>
              </DockPanel>
              <Grid Margin=""0,0,0,14"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""12""/>
                  <ColumnDefinition Width=""75""/>
                </Grid.ColumnDefinitions>
                <Slider x:Name=""SldDeleteConfirmSec"" Grid.Column=""0"" Style=""{StaticResource PurpleSlider}"" VerticalAlignment=""Center""/>
                <TextBox x:Name=""TxtDeleteConfirmSec"" Grid.Column=""2"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
              </Grid>

              <CheckBox x:Name=""ChkAllowNegative"" Content=""Negative Counter-Werte erlauben (counterAllowNegative)"" Tag=""i18n:t1_chk_neg"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,10""/>
              <CheckBox x:Name=""ChkBroadcastWs"" Content=""WebSocket-Events senden (counter_update für Overlays)"" Tag=""i18n:t1_chk_ws"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,16""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"">
                <TextBlock Text=""💡 COUNTER_&lt;name&gt; (Overlay-compatible: sbot_overlay_zelda, etc.)"" Style=""{StaticResource HintStyle}"" LineHeight=""18""/>
              </Border>
            </StackPanel>

            <TextBlock DockPanel.Dock=""Bottom"" Text=""COUNTER_default_action / COUNTER_*"" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""🛡️ RECHTE-MATRIX (MINDESTSTUFE)"" Tag=""i18n:t1_rights_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Erhöhen (+)"" Tag=""i18n:t1_r_plus""/></StackPanel>
                <ComboBox x:Name=""CmbRightPlus"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Verringern (-)"" Tag=""i18n:t1_r_minus""/></StackPanel>
                <ComboBox x:Name=""CmbRightMinus"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Wert setzen (=)"" Tag=""i18n:t1_r_set""/></StackPanel>
                <ComboBox x:Name=""CmbRightSet"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Counter erstellen (create)"" Tag=""i18n:t1_r_create""/></StackPanel>
                <ComboBox x:Name=""CmbRightCreate"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Counter löschen (delete)"" Tag=""i18n:t1_r_delete""/></StackPanel>
                <ComboBox x:Name=""CmbRightDelete"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,9""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Einblenden (show)"" Tag=""i18n:t1_r_show""/></StackPanel>
                <ComboBox x:Name=""CmbRightShow"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>
              <Grid Margin=""0,0,0,14""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""160""/></Grid.ColumnDefinitions>
                <StackPanel VerticalAlignment=""Center""><TextBlock Text=""Ausblenden (hide)"" Tag=""i18n:t1_r_hide""/></StackPanel>
                <ComboBox x:Name=""CmbRightHide"" Grid.Column=""1"" Style=""{StaticResource DarkComboBox}"" Height=""30""/>
              </Grid>

              <TextBlock Text=""User &lt; Subscriber &lt; VIP &lt; Moderator &lt; Broadcaster"" Style=""{StaticResource HintStyle}""/>
            </StackPanel>

            <Grid DockPanel.Dock=""Bottom"">
              <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""10""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
              <Button x:Name=""BtnRightsAllMod"" Grid.Column=""0"" Content=""🛡️ Alle auf Moderator"" Tag=""i18n:t1_btn_allmod"" Style=""{StaticResource DarkButton}""/>
              <Button x:Name=""BtnRightsPlusMinusUser"" Grid.Column=""2"" Content=""👥 +/- für alle User"" Tag=""i18n:t1_btn_pmuser"" Style=""{StaticResource DarkButton}""/>
            </Grid>
          </DockPanel>
        </Border>
      </Grid>
        <!-- TAB 1 SUBMENÜ 1: ERWEITERT (LIVE-VARIABLEN-EDITOR) -->
        <Grid x:Name=""Tab1SubPanel1"" Grid.Row=""2"" Visibility=""Collapsed"">
          <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""10""/>
            <RowDefinition Height=""*""/>
          </Grid.RowDefinitions>

          <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""185""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""Auto""/>
              </Grid.ColumnDefinitions>
              <ComboBox x:Name=""CmbVarCat"" Grid.Column=""0"" Style=""{StaticResource DarkComboBox}""/>
              <TextBox x:Name=""TxtVarSearch"" Grid.Column=""2"" Style=""{StaticResource DarkTextBox}"" Tag=""i18n:|tip:var_search_tip"" ToolTip=""Nach Variablenname oder Beschreibung filtern""/>
              <Button x:Name=""BtnVarReload"" Grid.Column=""4"" Content=""🔄 Live laden"" Tag=""i18n:var_btn_reload"" Style=""{StaticResource PrimaryButton}"" Padding=""12,5""/>
            </Grid>
          </Border>

          <Grid Grid.Row=""2"">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width=""*""/>
              <ColumnDefinition Width=""14""/>
              <ColumnDefinition Width=""380""/>
            </Grid.ColumnDefinitions>

            <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""True"">
                <TextBlock DockPanel.Dock=""Top"" Text=""📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)"" Tag=""i18n:var_list_title"" Style=""{StaticResource CardTitleStyle}""/>
                <ListBox x:Name=""ListPluginVars"" Background=""#16161D"" BorderBrush=""#323242"" Foreground=""#ECECF4"" FontFamily=""Consolas"" FontSize=""12""/>
              </DockPanel>
            </Border>

            <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""False"">
                <StackPanel DockPanel.Dock=""Top"">
                  <TextBlock Text=""✏️ WERT KORRIGIEREN / LIVE SETZEN"" Tag=""i18n:var_edit_title"" Style=""{StaticResource CardTitleStyle}""/>
                  <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,10""/>

                  <TextBlock x:Name=""TxtVarSelKey"" Text=""—"" FontFamily=""Consolas"" FontSize=""13.5"" FontWeight=""Bold"" Foreground=""#C49BFF""/>
                  <TextBlock x:Name=""TxtVarSelDesc"" Text=""Wähle links eine Variable aus."" Tag=""i18n:var_select_hint"" Style=""{StaticResource HintStyle}"" Margin=""0,2,0,10""/>

                  <!-- INT / LONG EDITOR -->
                  <StackPanel x:Name=""PnlVarEditInt"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Ganzzahl-Wert:"" Tag=""i18n:var_int_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarIntVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" FontSize=""13""/>
                    <WrapPanel Margin=""0,6,0,0"">
                      <Button x:Name=""BtnVarMinus10"" Content=""-10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarMinus1"" Content=""-1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus1"" Content=""+1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus10"" Content=""+10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarZero"" Content=""= 0"" Style=""{StaticResource DarkButton}"" Padding=""8,3""/>
                    </WrapPanel>
                  </StackPanel>

                  <!-- BOOL EDITOR -->
                  <StackPanel x:Name=""PnlVarEditBool"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Status (Boolean):"" Tag=""i18n:var_bool_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                      <Button x:Name=""BtnVarBoolTrue"" Grid.Column=""0"" Content=""🟢 true"" Style=""{StaticResource GreenButton}"" Padding=""8,6""/>
                      <Button x:Name=""BtnVarBoolFalse"" Grid.Column=""2"" Content=""🔴 false"" Style=""{StaticResource DangerButton}"" Padding=""8,6""/>
                    </Grid>
                  </StackPanel>

                  <!-- STRING EDITOR -->
                  <StackPanel x:Name=""PnlVarEditStr"" Visibility=""Visible"" Margin=""0,0,0,10"">
                    <TextBlock Text=""Text-Wert:"" Tag=""i18n:var_str_lbl"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarStrVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" AcceptsReturn=""True"" TextWrapping=""Wrap"" Height=""66"" VerticalContentAlignment=""Top""/>
                  </StackPanel>

                  <Grid Margin=""0,2,0,0"">
                    <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                    <Button x:Name=""BtnVarApply"" Grid.Column=""0"" Content=""✅ Live setzen"" Tag=""i18n:var_btn_apply"" Style=""{StaticResource GreenButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarReset"" Grid.Column=""2"" Content=""↺ Standard"" Tag=""i18n:var_btn_reset"" Style=""{StaticResource DarkButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarUnset"" Grid.Column=""4"" Content=""🗑️"" Tag=""i18n:|tip:var_unset_tip"" Style=""{StaticResource DangerButton}"" Padding=""10,6"" ToolTip=""Variable in Streamer.bot löschen (Unset)""/>
                  </Grid>
                </StackPanel>

                <!-- FREIE VARIABLE -->
                <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1"" CornerRadius=""6"" Padding=""10,8"">
                  <StackPanel>
                    <TextBlock Text=""➕ Freie Global-Variable setzen"" Tag=""i18n:var_custom_title"" FontWeight=""Bold"" FontSize=""11.5"" Foreground=""#C4C4DC"" Margin=""0,0,0,6""/>
                    <Grid Margin=""0,0,0,6"">
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""82""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarKey"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" ToolTip=""sbot_counter_custom""/>
                      <ComboBox x:Name=""CmbCustomVarType"" Grid.Column=""2"" Style=""{StaticResource DarkComboBox}""/>
                    </Grid>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarVal"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas""/>
                      <Button x:Name=""BtnCustomVarApply"" Grid.Column=""2"" Content=""Setzen"" Tag=""i18n:var_custom_apply"" Style=""{StaticResource PrimaryButton}"" Padding=""10,4""/>
                    </Grid>
                  </StackPanel>
                </Border>
              </DockPanel>
            </Border>
          </Grid>
        </Grid>
      </Grid>

      <!-- TAB 2: COUNTER-VERWALTUNG -->
      <Grid x:Name=""TabPanel1"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""True"">
            <DockPanel DockPanel.Dock=""Top"" Margin=""0,0,0,8"">
              <Button x:Name=""BtnRefreshCounters"" DockPanel.Dock=""Right"" Content=""🔄 Aktualisieren"" Tag=""i18n:t2_btn_refresh"" Style=""{StaticResource DarkButton}"" Padding=""10,4""/>
              <TextBlock Text=""📊 AKTIVE COUNTER"" Tag=""i18n:t2_active_title"" Style=""{StaticResource CardTitleStyle}"" Margin=""0"" VerticalAlignment=""Center""/>
            </DockPanel>

            <StackPanel DockPanel.Dock=""Bottom"" Margin=""0,10,0,0"">
              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""Auto""/>
                </Grid.ColumnDefinitions>
                <TextBox x:Name=""TxtScanName"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" ToolTip=""fail""/>
                <TextBox x:Name=""TxtScanCat"" Grid.Column=""2"" Style=""{StaticResource DarkTextBox}"" ToolTip=""Category (empty = Global)""/>
                <Button x:Name=""BtnScanCounter"" Grid.Column=""4"" Content=""🔎 Suchen"" Tag=""i18n:t2_btn_scan"" Style=""{StaticResource DarkButton}"" Padding=""10,5""/>
              </Grid>
              <TextBlock Text=""COUNTER_*"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,10""/>

              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""90""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""*""/>
                </Grid.ColumnDefinitions>
                <Button x:Name=""BtnCntMinus"" Grid.Column=""0"" Content=""➖ -1"" Style=""{StaticResource DarkButton}"" Padding=""8,6""/>
                <Button x:Name=""BtnCntPlus"" Grid.Column=""2"" Content=""➕ +1"" Style=""{StaticResource PrimaryButton}"" Padding=""8,6""/>
                <TextBox x:Name=""TxtCntSetVal"" Grid.Column=""4"" Style=""{StaticResource DarkTextBox}"" Text=""0"" TextAlignment=""Right""/>
                <Button x:Name=""BtnCntSet"" Grid.Column=""6"" Content=""= Setzen"" Tag=""i18n:t2_btn_set"" Style=""{StaticResource DarkButton}"" Padding=""8,6""/>
              </Grid>

              <Grid>
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""*""/>
                </Grid.ColumnDefinitions>
                <Button x:Name=""BtnCntReset"" Grid.Column=""0"" Content=""↺ Auf 0"" Tag=""i18n:t2_btn_reset"" Style=""{StaticResource AmberButton}"" Padding=""8,6""/>
                <Button x:Name=""BtnCntToggleVis"" Grid.Column=""2"" Content=""👁️ Sichtbar"" Tag=""i18n:t2_btn_vis"" Style=""{StaticResource DarkButton}"" Padding=""8,6""/>
                <Button x:Name=""BtnCntDelete"" Grid.Column=""4"" Content=""🗑️ Löschen"" Tag=""i18n:t2_btn_del"" Style=""{StaticResource DangerButton}"" Padding=""8,6""/>
              </Grid>
            </StackPanel>

            <ListBox x:Name=""ListCounters"" Background=""#17171E"" Foreground=""#E8E8F4"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""4""/>
          </DockPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""➕ NEUEN COUNTER ERSTELLEN"" Tag=""i18n:t2_new_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <TextBlock Text=""Counter-Name (z. B. deaths, wins, fail)"" Tag=""i18n:t2_name_lbl"" Margin=""0,0,0,4""/>
              <TextBox x:Name=""TxtNewCntName"" Style=""{StaticResource DarkTextBox}"" Margin=""0,0,0,12""/>

              <TextBlock Text=""Gültigkeitsbereich"" Tag=""i18n:t2_scope_lbl"" Margin=""0,0,0,6""/>
              <Border x:Name=""BdNewCntGlobal"" Background=""#17171E"" BorderBrush=""#9146FF"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""10,8"" Margin=""0,0,0,8"">
                <StackPanel>
                  <RadioButton x:Name=""RbNewCntGlobal"" GroupName=""NewCntScope"" Content=""🌐 Global (General / alle Kategorien)"" Tag=""i18n:t2_rb_global"" Style=""{StaticResource DarkRadio}""/>
                </StackPanel>
              </Border>
              <Border x:Name=""BdNewCntSpecific"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""10,8"" Margin=""0,0,0,12"">
                <StackPanel>
                  <RadioButton x:Name=""RbNewCntSpecific"" GroupName=""NewCntScope"" Content=""🎮 Kategorie-spezifisch (Specific)"" Tag=""i18n:t2_rb_spec"" Style=""{StaticResource DarkRadio}""/>
                </StackPanel>
              </Border>

              <TextBlock Text=""Kategorie / Spielname"" Tag=""i18n:t2_cat_lbl"" Margin=""0,0,0,4""/>
              <Grid Margin=""0,0,0,12"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""8""/>
                  <ColumnDefinition Width=""Auto""/>
                </Grid.ColumnDefinitions>
                <TextBox x:Name=""TxtNewCntCategory"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}""/>
                <Button x:Name=""BtnLoadTwitchCat"" Grid.Column=""2"" Content=""🎮 Twitch-Kategorie"" Tag=""i18n:t2_btn_twitchcat"" Style=""{StaticResource DarkButton}"" Padding=""10,5""/>
              </Grid>

              <Grid Margin=""0,0,0,12"">
                <Grid.ColumnDefinitions>
                  <ColumnDefinition Width=""*""/>
                  <ColumnDefinition Width=""120""/>
                </Grid.ColumnDefinitions>
                <TextBlock Text=""Startwert"" Tag=""i18n:t2_start_lbl"" VerticalAlignment=""Center""/>
                <TextBox x:Name=""TxtNewCntAmount"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" Text=""0"" TextAlignment=""Right""/>
              </Grid>

              <CheckBox x:Name=""ChkNewCntVisible"" Content=""Im Overlay sichtbar (Visible = true)"" Tag=""i18n:t2_chk_vis"" Style=""{StaticResource DarkCheckBox}"" IsChecked=""True"" Margin=""0,0,0,14""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""10,8"">
                <TextBlock x:Name=""TxtNewCntPreview"" Text=""GlobalVar: COUNTER_..."" Foreground=""#C4C4DC"" FontFamily=""Consolas"" FontSize=""11.5"" TextWrapping=""Wrap""/>
              </Border>
            </StackPanel>

            <Button x:Name=""BtnCreateCounter"" DockPanel.Dock=""Bottom"" Content=""✅ Counter jetzt anlegen"" Tag=""i18n:t2_btn_create"" Style=""{StaticResource PrimaryButton}""/>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 3: SPRACHE & TEXTE -->
      <DockPanel x:Name=""TabPanel2"" Visibility=""Collapsed"">
        <Border DockPanel.Dock=""Top"" Style=""{StaticResource CardStyle}"" Padding=""14,10"" Margin=""0,0,0,14"">
          <DockPanel>
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <TextBlock Text=""Sprache (counterLanguage):"" Tag=""i18n:lang_lbl"" FontWeight=""SemiBold"" VerticalAlignment=""Center"" Margin=""0,0,12,0""/>
              <ComboBox x:Name=""CmbLang"" Style=""{StaticResource DarkComboBox}"" Width=""200"" Height=""32""/>
            </StackPanel>
            <StackPanel Orientation=""Horizontal"" HorizontalAlignment=""Right"">
              <Button x:Name=""BtnLoadTemplate"" Content=""📋 Vorlage übernehmen"" Tag=""i18n:lang_btn_tpl"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
              <Button x:Name=""BtnResetTexts"" Content=""↺ Custom-Texte leeren"" Tag=""i18n:lang_btn_reset"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>
          </DockPanel>
        </Border>

        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width=""290""/>
            <ColumnDefinition Width=""14""/>
            <ColumnDefinition Width=""*""/>
          </Grid.ColumnDefinitions>

          <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
            <DockPanel>
              <TextBlock DockPanel.Dock=""Top"" Text=""📂 NACHRICHTEN-KEYS (24 TEXTE)"" Tag=""i18n:lang_keys_title"" Style=""{StaticResource CardTitleStyle}""/>
              <ListBox x:Name=""ListMsgs"" Background=""#17171E"" Foreground=""#E8E8F4"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""4""/>
            </DockPanel>
          </Border>

          <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
            <DockPanel LastChildFill=""False"">
              <TextBlock x:Name=""LblEditKey"" DockPanel.Dock=""Top"" Text=""✏️ EDITOR"" Tag=""i18n:lang_editor_title"" Style=""{StaticResource CardTitleStyle}""/>
              <TextBox x:Name=""TxtMsgEditor"" DockPanel.Dock=""Top"" Style=""{StaticResource DarkTextBox}"" Height=""110"" TextWrapping=""Wrap"" AcceptsReturn=""True"" VerticalContentAlignment=""Top"" VerticalScrollBarVisibility=""Auto"" Margin=""0,0,0,10""/>
              <TextBlock DockPanel.Dock=""Top"" Text=""Klickbare Platzhalter (fügt an Cursor-Position ein):"" Tag=""i18n:lang_placeholders_hint"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
              <WrapPanel x:Name=""WrapChips"" DockPanel.Dock=""Top"" Margin=""0,0,0,10""/>
              <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"">
                <TextBlock x:Name=""TxtMsgPreview"" Foreground=""#C4C4DC"" FontSize=""12.5"" TextWrapping=""Wrap"" LineHeight=""19""/>
              </Border>
            </DockPanel>
          </Border>
        </Grid>
      </DockPanel>

      <!-- TAB 4: UPDATE & KANAL (VERBINDLICHES 2-SPALTEN-EINHEITSLAYOUT) -->
      <Grid x:Name=""TabPanel3"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Text=""📡 UPDATE-KANAL &amp; AUTOMATIK"" Tag=""i18n:upd_chan_title"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <Border x:Name=""BdChanStable"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,10"">
              <StackPanel>
                <RadioButton x:Name=""RbChanStable"" GroupName=""UpdChan"" Content=""📦 Stable (GitHub-Releases)"" Tag=""i18n:upd_stable_radio"" Style=""{StaticResource DarkRadio}""/>
                <TextBlock Text=""Stabile Releases von main."" Tag=""i18n:upd_stable_hint"" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>

            <Border x:Name=""BdChanDev"" Background=""#17171E"" BorderBrush=""#9146FF"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
              <StackPanel>
                <RadioButton x:Name=""RbChanDev"" GroupName=""UpdChan"" Content=""🧪 Dev / Beta (dev-Branch)"" Tag=""i18n:upd_dev_radio"" Style=""{StaticResource DarkRadio}""/>
                <TextBlock Text=""Neueste Builds direkt vom dev-Branch."" Tag=""i18n:upd_dev_hint"" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>

            <CheckBox x:Name=""ChkAutoUpd"" Content=""Automatisch auf Updates prüfen (alle 24h)"" Tag=""i18n:upd_auto_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,10""/>
            <CheckBox x:Name=""ChkNotifyChat"" Content=""Bei neuem Update im Twitch-Chat benachrichtigen"" Tag=""i18n:upd_notify_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,14""/>

            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>
            <TextBlock Text=""🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)"" Tag=""i18n:upd_tok_title"" Style=""{StaticResource CardTitleStyle}""/>
            <TextBlock x:Name=""TxtTokenStatus"" Text=""Status: ..."" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
            <PasswordBox x:Name=""PwdGitHubToken"" Background=""#17171E"" Foreground=""#F0F0F8"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""8,5"" CaretBrush=""#F0F0F8"" Margin=""0,0,0,8""/>
            <Grid>
              <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
              <Button x:Name=""BtnSaveToken"" Grid.Column=""0"" Content=""🔒 Token verschlüsselt speichern"" Tag=""i18n:upd_tok_save"" Style=""{StaticResource DarkButton}""/>
              <Button x:Name=""BtnClearToken"" Grid.Column=""2"" Content=""🗑️ Entfernen"" Tag=""i18n:upd_tok_clear"" Style=""{StaticResource DangerButton}""/>
            </Grid>
          </StackPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""🚀 UPDATE-STEUERUNG"" Tag=""i18n:upd_ctrl_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Border x:Name=""BdUpdBanner"" Background=""#2E2414"" BorderBrush=""#F59E0B"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,12"">
                <StackPanel>
                  <TextBlock Text=""Installierte Version:"" Tag=""i18n:upd_installed_lbl"" Style=""{StaticResource HintStyle}""/>
                  <TextBlock x:Name=""TxtUpdBannerVer"" Text=""v2.0.0-dev (DEV)"" FontSize=""15"" FontWeight=""Bold"" Foreground=""#FCD34D"" Margin=""0,2,0,4""/>
                  <TextBlock x:Name=""TxtUpdBannerRemote"" Text=""Remote-Version: ..."" Foreground=""#FCD34D"" FontSize=""12"" Margin=""0,0,0,2""/>
                  <TextBlock x:Name=""TxtUpdBannerStatus"" Text=""..."" Foreground=""#FDE68A"" FontSize=""12"" TextWrapping=""Wrap""/>
                </StackPanel>
              </Border>

              <Button x:Name=""BtnCheckNow"" Content=""🔍 Jetzt auf Updates prüfen"" Tag=""i18n:upd_btn_check"" Style=""{StaticResource DarkButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnDlUpdate"" Content=""⬇️ Update herunterladen (update.sb)"" Tag=""i18n:upd_btn_dl"" Style=""{StaticResource PrimaryButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnRollback"" Content=""⏪ Rollback auf letztes Stable-Release"" Tag=""i18n:upd_btn_rb"" Style=""{StaticResource AmberButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnOpenUpdDir"" Content=""📂 Update-Ordner öffnen"" Tag=""i18n:upd_btn_open"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>

            <TextBlock DockPanel.Dock=""Bottom"" Text=""plugins\sbot_counter\updates\&lt;ver|dev-sha&gt;\update.sb"" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 5: SYSTEM & STATUS -->
      <Grid x:Name=""TabPanel4"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <DockPanel Margin=""0,0,0,8"">
                <TextBlock Text=""📡 LIVE-STATUS &amp; WARTUNG (1s AUTO-REFRESH)"" Tag=""i18n:sys_live_title"" Foreground=""#D7C2FF"" FontWeight=""Bold"" FontSize=""12.5"" VerticalAlignment=""Center""/>
                <StackPanel DockPanel.Dock=""Right"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"">
                  <Ellipse x:Name=""EllLiveDot"" Width=""8"" Height=""8"" Fill=""#22C55E"" Margin=""0,0,6,0""/>
                  <TextBlock x:Name=""TxtLiveBadge"" Text=""BEREIT"" Foreground=""#4ADE80"" FontSize=""11.5"" FontWeight=""Bold""/>
                </StackPanel>
              </DockPanel>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <TextBlock x:Name=""TxtLiveBox"" Foreground=""#E8E8F4"" FontSize=""12.5"" TextWrapping=""Wrap"" LineHeight=""20""/>
              </Border>

              <Button x:Name=""BtnClearPendingDeletes"" Content=""🧹 Offene Lösch-Bestätigungen leeren"" Tag=""i18n:sys_btn_clear_del"" Style=""{StaticResource AmberButton}"" Margin=""0,0,0,9""/>
              <Button x:Name=""BtnReloadSettings"" Content=""🔄 settings.json von Disk neu laden"" Tag=""i18n:sys_btn_reload"" Style=""{StaticResource DarkButton}"" Margin=""0,0,0,9""/>
              <Button x:Name=""BtnOpenGitHub"" Content=""🌐 GitHub-Repository öffnen"" Tag=""i18n:sys_btn_github"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>

            <TextBlock DockPanel.Dock=""Bottom"" Text=""Hinweis: Änderungen werden nach Klick auf „Speichern“ sofort von allen laufenden Actions übernommen."" Tag=""i18n:sys_save_hint"" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Text=""🛠️ DIAGNOSE, DEBUG &amp; ABLAGE"" Tag=""i18n:sys_diag_title"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <CheckBox x:Name=""ChkDebug"" Content=""Erweitertes Debug-Logging im Streamer.bot-Log aktivieren"" Tag=""i18n:sys_debug_chk"" Style=""{StaticResource DarkCheckBox}"" Margin=""0,0,0,14""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <TextBlock Text=""💾 plugins\sbot_counter\&#10;• data\settings.json&#10;• data\backups\ (last 10)&#10;• data\github_token.txt&#10;• updates\&lt;ver|dev-sha&gt;\"" Style=""{StaticResource HintStyle}"" LineHeight=""18""/>
              </Border>
            </StackPanel>

            <StackPanel DockPanel.Dock=""Bottom"">
              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""10""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenPluginDir"" Grid.Column=""0"" Content=""📂 Plugin-Ordner"" Tag=""i18n:sys_btn_plugin_dir"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnOpenDataDir"" Grid.Column=""2"" Content=""📁 Data-Ordner"" Tag=""i18n:sys_btn_data_dir"" Style=""{StaticResource DarkButton}""/>
              </Grid>
              <Grid>
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""10""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenBackupsDir"" Grid.Column=""0"" Content=""🗂️ Backups-Ordner"" Tag=""i18n:sys_btn_backups_dir"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnMigrate"" Grid.Column=""2"" Content=""📋 Legacy-Migration"" Tag=""i18n:sys_btn_migrate"" Style=""{StaticResource AmberButton}""/>
              </Grid>
            </StackPanel>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 6: CHANGELOG -->
      <Grid x:Name=""TabPanel5"" Visibility=""Collapsed"">
        <Border Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""True"">
            <DockPanel DockPanel.Dock=""Top"" Margin=""0,0,0,8"">
              <TextBlock Text=""📜 LETZTE FIXES &amp; ÄNDERUNGEN (GITHUB)"" Tag=""i18n:chg_title"" Foreground=""#D7C2FF"" FontWeight=""Bold"" FontSize=""12.5"" VerticalAlignment=""Center""/>
              <StackPanel DockPanel.Dock=""Right"" Orientation=""Horizontal"" HorizontalAlignment=""Right"">
                <Button x:Name=""BtnLogDev"" Content=""🧪 Dev-Commits"" Tag=""i18n:chg_btn_dev"" Style=""{StaticResource DarkButton}"" Padding=""10,5"" Margin=""0,0,6,0""/>
                <Button x:Name=""BtnLogStable"" Content=""📦 Releases"" Tag=""i18n:chg_btn_stable"" Style=""{StaticResource DarkButton}"" Padding=""10,5"" Margin=""0,0,10,0""/>
                <Button x:Name=""BtnLogRefresh"" Content=""🔄 Aktualisieren"" Tag=""i18n:chg_btn_refresh"" Style=""{StaticResource DarkButton}"" Padding=""10,5"" Margin=""0,0,6,0""/>
                <Button x:Name=""BtnLogOpenGitHub"" Content=""🌐 Auf GitHub öffnen"" Tag=""i18n:chg_btn_github"" Style=""{StaticResource DarkButton}"" Padding=""10,5""/>
              </StackPanel>
            </DockPanel>
            <Border DockPanel.Dock=""Top"" Height=""1"" Background=""#30303E"" Margin=""0,0,0,10""/>
            <TextBlock x:Name=""TxtChangelogMeta"" DockPanel.Dock=""Top"" Text=""..."" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,10""/>
            <ScrollViewer VerticalScrollBarVisibility=""Auto"" HorizontalScrollBarVisibility=""Disabled"">
              <StackPanel x:Name=""PnlChangelogList"" Margin=""0,0,4,0""/>
            </ScrollViewer>
          </DockPanel>
        </Border>
      </Grid>
    </Grid>
  </DockPanel>
</Window>";
    }

    private Window BuildSettingsWindow()
    {
        Window win = (Window)XamlReader.Parse(BuildSettingsXaml());
        CounterSettings working = LoadSettings().Clone();
        string currentUiLang = ResolveGuiLanguage(working.Language);
        Action<string> applyGuiLanguage = null;

        win.Title = $"Counter System Settings — v{ScriptVersion} ({working.UpdateChannel.ToUpperInvariant()})";
        ImageSource iconImg = CreateCounterWindowIcon();
        if (iconImg != null)
            win.Icon = iconImg;
        win.SourceInitialized += delegate
        {
            TryEnableDarkTitleBar(new WindowInteropHelper(win).Handle);
        };

        Func<byte, byte, byte, SolidColorBrush> brush = delegate (byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        };

        // Header & Footer controls
        var txtVerBadge = (TextBlock)win.FindName("TxtVerBadge");
        var bdChanBadge = (Border)win.FindName("BdChanBadge");
        var txtChanBadge = (TextBlock)win.FindName("TxtChanBadge");
        var ellStatusDot = (System.Windows.Shapes.Ellipse)win.FindName("EllStatusDot");
        var txtStatus = (TextBlock)win.FindName("TxtStatus");
        var btnDefaults = (Button)win.FindName("BtnDefaults");
        var btnCancel = (Button)win.FindName("BtnCancel");
        var btnSave = (Button)win.FindName("BtnSave");

        // Navigation
        var navBtns = new Button[]
        {
            (Button)win.FindName("NavBtn0"),
            (Button)win.FindName("NavBtn1"),
            (Button)win.FindName("NavBtn2"),
            (Button)win.FindName("NavBtn3"),
            (Button)win.FindName("NavBtn4"),
            (Button)win.FindName("NavBtn5")
        };
        var tabPanels = new UIElement[]
        {
            (UIElement)win.FindName("TabPanel0"),
            (UIElement)win.FindName("TabPanel1"),
            (UIElement)win.FindName("TabPanel2"),
            (UIElement)win.FindName("TabPanel3"),
            (UIElement)win.FindName("TabPanel4"),
            (UIElement)win.FindName("TabPanel5")
        };

        bool isWindowClosed = false;
        Action onChangelogTabSelected = null;

        Action<string, SolidColorBrush> setStatus = delegate (string msg, SolidColorBrush dotColor)
        {
            txtStatus.Text = msg;
            if (ellStatusDot != null && dotColor != null)
                ellStatusDot.Fill = dotColor;
        };

        Action<int> selectTab = delegate (int idx)
        {
            for (int i = 0; i < tabPanels.Length; i++)
            {
                bool active = (i == idx);
                tabPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                navBtns[i].Foreground = active ? brush(255, 255, 255) : brush(154, 154, 176);
                navBtns[i].Background = active ? brush(34, 29, 49) : Brushes.Transparent;
                navBtns[i].BorderBrush = active ? brush(145, 70, 255) : Brushes.Transparent;
                navBtns[i].FontWeight = active ? FontWeights.Bold : FontWeights.Medium;
            }
            if (idx == 5 && onChangelogTabSelected != null)
                onChangelogTabSelected();
        };
        for (int i = 0; i < navBtns.Length; i++)
        {
            int target = i;
            navBtns[i].Click += delegate { selectTab(target); };
        }
        selectTab(0);

        // Tab 1 Sub-Navigation (Allgemein / Erweitert - Live-Variablen-Editor)
        var tab1SubBtns = new Button[]
        {
            (Button)win.FindName("Tab1SubBtn0"),
            (Button)win.FindName("Tab1SubBtn1")
        };
        var tab1SubPanels = new UIElement[]
        {
            (UIElement)win.FindName("Tab1SubPanel0"),
            (UIElement)win.FindName("Tab1SubPanel1")
        };
        ConvertContainerToMasonry(tab1SubPanels[0] as FrameworkElement, 340.0, 3, 14.0);

        var cmbVarCat = (ComboBox)win.FindName("CmbVarCat");
        var txtVarSearch = (TextBox)win.FindName("TxtVarSearch");
        var btnVarReload = (Button)win.FindName("BtnVarReload");
        var listPluginVars = (ListBox)win.FindName("ListPluginVars");
        var txtVarSelKey = (TextBlock)win.FindName("TxtVarSelKey");
        var txtVarSelDesc = (TextBlock)win.FindName("TxtVarSelDesc");
        var pnlVarEditInt = (StackPanel)win.FindName("PnlVarEditInt");
        var txtVarIntVal = (TextBox)win.FindName("TxtVarIntVal");
        var btnVarMinus10 = (Button)win.FindName("BtnVarMinus10");
        var btnVarMinus1 = (Button)win.FindName("BtnVarMinus1");
        var btnVarPlus1 = (Button)win.FindName("BtnVarPlus1");
        var btnVarPlus10 = (Button)win.FindName("BtnVarPlus10");
        var btnVarZero = (Button)win.FindName("BtnVarZero");
        var pnlVarEditBool = (StackPanel)win.FindName("PnlVarEditBool");
        var btnVarBoolTrue = (Button)win.FindName("BtnVarBoolTrue");
        var btnVarBoolFalse = (Button)win.FindName("BtnVarBoolFalse");
        var pnlVarEditStr = (StackPanel)win.FindName("PnlVarEditStr");
        var txtVarStrVal = (TextBox)win.FindName("TxtVarStrVal");
        var btnVarApply = (Button)win.FindName("BtnVarApply");
        var btnVarReset = (Button)win.FindName("BtnVarReset");
        var btnVarUnset = (Button)win.FindName("BtnVarUnset");
        var txtCustomVarKey = (TextBox)win.FindName("TxtCustomVarKey");
        var cmbCustomVarType = (ComboBox)win.FindName("CmbCustomVarType");
        var txtCustomVarVal = (TextBox)win.FindName("TxtCustomVarVal");
        var btnCustomVarApply = (Button)win.FindName("BtnCustomVarApply");

        cmbCustomVarType.Items.Add("string");
        cmbCustomVarType.Items.Add("int");
        cmbCustomVarType.Items.Add("long");
        cmbCustomVarType.Items.Add("bool");
        cmbCustomVarType.SelectedIndex = 0;

        PluginVarDescriptor[] allPluginVars = GetKnownPluginVariables();
        List<PluginVarDescriptor> filteredPluginVars = new List<PluginVarDescriptor>();
        bool pluginVarBoolDraft = false;
        bool suppressPluginVarCatChange = false;

        Func<byte, byte, byte, SolidColorBrush> tab1Brush = delegate (byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        };

        Action rebuildPluginVarCategories = delegate
        {
            suppressPluginVarCatChange = true;
            string prevCat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : "Alle Kategorien";
            cmbVarCat.Items.Clear();
            cmbVarCat.Items.Add("Alle Kategorien");
            var seenCats = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                string c = allPluginVars[i].Category;
                if (!string.IsNullOrEmpty(c) && !seenCats.ContainsKey(c)) { seenCats[c] = true; cmbVarCat.Items.Add(c); }
            }
            int catIdx = 0;
            for (int i = 0; i < cmbVarCat.Items.Count; i++)
            {
                if (string.Equals(cmbVarCat.Items[i].ToString(), prevCat, StringComparison.OrdinalIgnoreCase))
                {
                    catIdx = i;
                    break;
                }
            }
            cmbVarCat.SelectedIndex = catIdx;
            suppressPluginVarCatChange = false;
        };
        rebuildPluginVarCategories();

        Action<bool> updatePluginVarBoolDraftUi = delegate (bool val)
        {
            pluginVarBoolDraft = val;
            btnVarBoolTrue.Opacity = val ? 1.0 : 0.45;
            btnVarBoolFalse.Opacity = val ? 0.45 : 1.0;
        };

        Action loadSelectedPluginVarIntoEditor = delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string curVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
            string persistTag = d.Persisted ? "" : "  [TEMP]";
            txtVarSelKey.Text = d.Key + "  [" + d.Type.ToUpperInvariant() + "]" + persistTag;
            txtVarSelDesc.Text = d.Description;
            bool isNum = d.Type == "int" || d.Type == "long";
            pnlVarEditInt.Visibility = isNum ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditBool.Visibility = d.Type == "bool" ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditStr.Visibility = (!isNum && d.Type != "bool") ? Visibility.Visible : Visibility.Collapsed;
            if (isNum) txtVarIntVal.Text = string.IsNullOrEmpty(curVal) ? "0" : curVal;
            else if (d.Type == "bool") updatePluginVarBoolDraftUi(string.Equals(curVal, "true", StringComparison.OrdinalIgnoreCase));
            else txtVarStrVal.Text = curVal;
        };

        Action<bool> refreshPluginVarsList = delegate (bool reloadDescriptors)
        {
            if (reloadDescriptors)
            {
                allPluginVars = GetKnownPluginVariables();
                rebuildPluginVarCategories();
            }
            string prevKey = (listPluginVars.SelectedIndex >= 0 && listPluginVars.SelectedIndex < filteredPluginVars.Count)
                ? filteredPluginVars[listPluginVars.SelectedIndex].Key : null;
            string cat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : "Alle Kategorien";
            string q = (txtVarSearch.Text ?? "").Trim().ToLowerInvariant();
            filteredPluginVars.Clear();
            listPluginVars.Items.Clear();
            int selIdx = -1;
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                PluginVarDescriptor d = allPluginVars[i];
                if (cat != "Alle Kategorien" && !string.Equals(d.Category, cat, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(q) &&
                    d.Key.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                    d.Description.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
                filteredPluginVars.Add(d);
                string liveVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
                string shortVal = liveVal.Length > 28 ? (liveVal.Substring(0, 25) + "...") : liveVal;
                string tag = d.Type == "int" ? "[INT] " : (d.Type == "long" ? "[LONG]" : (d.Type == "bool" ? "[BOOL]" : "[STR] "));
                string tempTag = d.Persisted ? "" : "[TEMP] ";
                listPluginVars.Items.Add(tag + " " + tempTag + d.Key + "  =  " + (string.IsNullOrEmpty(shortVal) ? "\"\"" : shortVal));
                if (prevKey != null && string.Equals(prevKey, d.Key, StringComparison.OrdinalIgnoreCase))
                    selIdx = filteredPluginVars.Count - 1;
            }
            if (selIdx >= 0) listPluginVars.SelectedIndex = selIdx;
            else if (listPluginVars.Items.Count > 0) listPluginVars.SelectedIndex = 0;
            loadSelectedPluginVarIntoEditor();
        };

        Action<int> selectTab1Sub = delegate (int idx)
        {
            for (int i = 0; i < tab1SubPanels.Length; i++)
            {
                bool active = (i == idx);
                tab1SubPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                tab1SubBtns[i].Background = active ? tab1Brush(46, 34, 72) : tab1Brush(42, 42, 56);
                tab1SubBtns[i].BorderBrush = active ? tab1Brush(145, 70, 255) : tab1Brush(66, 66, 86);
                tab1SubBtns[i].Foreground = active ? tab1Brush(215, 194, 255) : tab1Brush(220, 220, 235);
            }
            if (idx == 1) refreshPluginVarsList(true);
        };
        tab1SubBtns[0].Click += delegate { selectTab1Sub(0); };
        tab1SubBtns[1].Click += delegate { selectTab1Sub(1); };
        selectTab1Sub(0);

        cmbVarCat.SelectionChanged += delegate { if (!suppressPluginVarCatChange) refreshPluginVarsList(false); };
        txtVarSearch.TextChanged += delegate { refreshPluginVarsList(false); };
        btnVarReload.Click += delegate { refreshPluginVarsList(true); setStatus("🔄 Alle Live-Variablen frisch aus Streamer.bot geladen.", brush(34, 197, 94)); };
        listPluginVars.SelectionChanged += delegate { loadSelectedPluginVarIntoEditor(); };

        Action<long> stepPluginVarNum = delegate (long delta)
        {
            long cur;
            long.TryParse((txtVarIntVal.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out cur);
            txtVarIntVal.Text = (cur + delta).ToString(CultureInfo.InvariantCulture);
        };
        btnVarMinus10.Click += delegate { stepPluginVarNum(-10); };
        btnVarMinus1.Click += delegate { stepPluginVarNum(-1); };
        btnVarPlus1.Click += delegate { stepPluginVarNum(1); };
        btnVarPlus10.Click += delegate { stepPluginVarNum(10); };
        btnVarZero.Click += delegate { txtVarIntVal.Text = "0"; };
        btnVarBoolTrue.Click += delegate { updatePluginVarBoolDraftUi(true); };
        btnVarBoolFalse.Click += delegate { updatePluginVarBoolDraftUi(false); };

        btnVarApply.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            bool isNum = d.Type == "int" || d.Type == "long";
            string raw = isNum ? txtVarIntVal.Text : (d.Type == "bool" ? (pluginVarBoolDraft ? "true" : "false") : txtVarStrVal.Text);
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, raw, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                setStatus("✅ Live gesetzt: " + d.Key + " = " + raw, brush(34, 197, 94));
            }
            else
            {
                setStatus("⚠️ Fehler: " + err, brush(245, 158, 11));
            }
        };
        btnVarReset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, d.DefaultValue, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                setStatus("↺ Auf Standard zurückgesetzt: " + d.Key + " = " + d.DefaultValue, brush(34, 197, 94));
            }
        };
        btnVarUnset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            try
            {
                CPH.UnsetGlobalVar(d.Key, d.Persisted);
                refreshPluginVarsList(false);
                setStatus("🗑️ Variable gelöscht (Unset): " + d.Key, brush(245, 158, 11));
            }
            catch (Exception ex) { setStatus("⚠️ Unset fehlgeschlagen: " + SanitizeLogText(ex.Message), brush(239, 68, 68)); }
        };
        btnCustomVarApply.Click += delegate
        {
            string k = (txtCustomVarKey.Text ?? "").Trim();
            string t = cmbCustomVarType.SelectedItem != null ? cmbCustomVarType.SelectedItem.ToString() : "string";
            string v = txtCustomVarVal.Text ?? "";
            string err;
            if (WriteLivePluginVariable(k, t, v, true, out err))
            {
                refreshPluginVarsList(true);
                setStatus("✅ Freie Variable live gesetzt: " + k + " (" + t + ") = " + v, brush(34, 197, 94));
            }
            else
            {
                setStatus("⚠️ " + err, brush(245, 158, 11));
            }
        };

        Action<string> applyChanBadge = delegate (string ch)
        {
            bool isDev = string.Equals(ch, "dev", StringComparison.OrdinalIgnoreCase);
            txtVerBadge.Text = "v" + ScriptVersion;
            txtChanBadge.Text = "CHANNEL: " + (isDev ? "DEV" : "STABLE");
            txtChanBadge.Foreground = isDev ? brush(251, 191, 36) : brush(74, 222, 128);
            bdChanBadge.Background = isDev ? brush(58, 43, 18) : brush(20, 50, 34);
            bdChanBadge.BorderBrush = isDev ? brush(180, 116, 9) : brush(34, 197, 94);
        };
        applyChanBadge(working.UpdateChannel);
        setStatus("Bereit  •  " + FormatChatSafePath(GetSettingsFilePath(), false), brush(34, 197, 94));

        // Tab 1 controls
        var cmbDefaultAction = (ComboBox)win.FindName("CmbDefaultAction");
        var lblDeleteConfirmSec = (TextBlock)win.FindName("LblDeleteConfirmSec");
        var sldDeleteConfirmSec = (Slider)win.FindName("SldDeleteConfirmSec");
        var txtDeleteConfirmSec = (TextBox)win.FindName("TxtDeleteConfirmSec");
        var chkAllowNegative = (CheckBox)win.FindName("ChkAllowNegative");
        var chkBroadcastWs = (CheckBox)win.FindName("ChkBroadcastWs");
        var cmbRightPlus = (ComboBox)win.FindName("CmbRightPlus");
        var cmbRightMinus = (ComboBox)win.FindName("CmbRightMinus");
        var cmbRightSet = (ComboBox)win.FindName("CmbRightSet");
        var cmbRightCreate = (ComboBox)win.FindName("CmbRightCreate");
        var cmbRightDelete = (ComboBox)win.FindName("CmbRightDelete");
        var cmbRightShow = (ComboBox)win.FindName("CmbRightShow");
        var cmbRightHide = (ComboBox)win.FindName("CmbRightHide");
        var btnRightsAllMod = (Button)win.FindName("BtnRightsAllMod");
        var btnRightsPlusMinusUser = (Button)win.FindName("BtnRightsPlusMinusUser");

        string[] defaultActions = new string[] { "status", "+", "-", "show", "hide" };
        foreach (string da in defaultActions) cmbDefaultAction.Items.Add(da);

        string[] rightLevels = new string[] { "User", "Subscriber", "VIP", "Moderator", "Broadcaster" };
        ComboBox[] rightCombos = new ComboBox[]
        {
            cmbRightPlus, cmbRightMinus, cmbRightSet,
            cmbRightCreate, cmbRightDelete, cmbRightShow, cmbRightHide
        };
        for (int i = 0; i < rightCombos.Length; i++)
        {
            foreach (string r in rightLevels) rightCombos[i].Items.Add(r);
        }

        // Tab 2 controls
        var listCounters = (ListBox)win.FindName("ListCounters");
        var btnRefreshCounters = (Button)win.FindName("BtnRefreshCounters");
        var txtScanName = (TextBox)win.FindName("TxtScanName");
        var txtScanCat = (TextBox)win.FindName("TxtScanCat");
        var btnScanCounter = (Button)win.FindName("BtnScanCounter");
        var btnCntMinus = (Button)win.FindName("BtnCntMinus");
        var btnCntPlus = (Button)win.FindName("BtnCntPlus");
        var txtCntSetVal = (TextBox)win.FindName("TxtCntSetVal");
        var btnCntSet = (Button)win.FindName("BtnCntSet");
        var btnCntReset = (Button)win.FindName("BtnCntReset");
        var btnCntToggleVis = (Button)win.FindName("BtnCntToggleVis");
        var btnCntDelete = (Button)win.FindName("BtnCntDelete");
        var txtNewCntName = (TextBox)win.FindName("TxtNewCntName");
        var bdNewCntGlobal = (Border)win.FindName("BdNewCntGlobal");
        var rbNewCntGlobal = (RadioButton)win.FindName("RbNewCntGlobal");
        var bdNewCntSpecific = (Border)win.FindName("BdNewCntSpecific");
        var rbNewCntSpecific = (RadioButton)win.FindName("RbNewCntSpecific");
        var txtNewCntCategory = (TextBox)win.FindName("TxtNewCntCategory");
        var btnLoadTwitchCat = (Button)win.FindName("BtnLoadTwitchCat");
        var txtNewCntAmount = (TextBox)win.FindName("TxtNewCntAmount");
        var chkNewCntVisible = (CheckBox)win.FindName("ChkNewCntVisible");
        var txtNewCntPreview = (TextBlock)win.FindName("TxtNewCntPreview");
        var btnCreateCounter = (Button)win.FindName("BtnCreateCounter");

        // Tab 3 controls
        var cmbLang = (ComboBox)win.FindName("CmbLang");
        var btnLoadTemplate = (Button)win.FindName("BtnLoadTemplate");
        var btnResetTexts = (Button)win.FindName("BtnResetTexts");
        var listMsgs = (ListBox)win.FindName("ListMsgs");
        var lblEditKey = (TextBlock)win.FindName("LblEditKey");
        var txtMsgEditor = (TextBox)win.FindName("TxtMsgEditor");
        var wrapChips = (WrapPanel)win.FindName("WrapChips");
        var txtMsgPreview = (TextBlock)win.FindName("TxtMsgPreview");

        // Tab 4 controls
        var bdChanStable = (Border)win.FindName("BdChanStable");
        var rbChanStable = (RadioButton)win.FindName("RbChanStable");
        var bdChanDev = (Border)win.FindName("BdChanDev");
        var rbChanDev = (RadioButton)win.FindName("RbChanDev");
        var chkAutoUpd = (CheckBox)win.FindName("ChkAutoUpd");
        var chkNotifyChat = (CheckBox)win.FindName("ChkNotifyChat");
        var txtTokenStatus = (TextBlock)win.FindName("TxtTokenStatus");
        var pwdGitHubToken = (PasswordBox)win.FindName("PwdGitHubToken");
        var btnSaveToken = (Button)win.FindName("BtnSaveToken");
        var btnClearToken = (Button)win.FindName("BtnClearToken");
        var bdUpdBanner = (Border)win.FindName("BdUpdBanner");
        var txtUpdBannerVer = (TextBlock)win.FindName("TxtUpdBannerVer");
        var txtUpdBannerRemote = (TextBlock)win.FindName("TxtUpdBannerRemote");
        var txtUpdBannerStatus = (TextBlock)win.FindName("TxtUpdBannerStatus");
        bool suppressChanCheck = false;
        var btnCheckNow = (Button)win.FindName("BtnCheckNow");
        var btnDlUpdate = (Button)win.FindName("BtnDlUpdate");
        var btnRollback = (Button)win.FindName("BtnRollback");
        var btnOpenUpdDir = (Button)win.FindName("BtnOpenUpdDir");

        // Tab 5 controls
        var chkDebug = (CheckBox)win.FindName("ChkDebug");
        var btnOpenPluginDir = (Button)win.FindName("BtnOpenPluginDir");
        var btnOpenDataDir = (Button)win.FindName("BtnOpenDataDir");
        var btnOpenBackupsDir = (Button)win.FindName("BtnOpenBackupsDir");
        var btnMigrate = (Button)win.FindName("BtnMigrate");
        var ellLiveDot = (System.Windows.Shapes.Ellipse)win.FindName("EllLiveDot");
        var txtLiveBadge = (TextBlock)win.FindName("TxtLiveBadge");
        var txtLiveBox = (TextBlock)win.FindName("TxtLiveBox");
        var btnClearPendingDeletes = (Button)win.FindName("BtnClearPendingDeletes");
        var btnReloadSettings = (Button)win.FindName("BtnReloadSettings");
        var btnOpenGitHub = (Button)win.FindName("BtnOpenGitHub");

        // Tab 6 controls
        var btnLogDev = (Button)win.FindName("BtnLogDev");
        var btnLogStable = (Button)win.FindName("BtnLogStable");
        var btnLogRefresh = (Button)win.FindName("BtnLogRefresh");
        var btnLogOpenGitHub = (Button)win.FindName("BtnLogOpenGitHub");
        var txtChangelogMeta = (TextBlock)win.FindName("TxtChangelogMeta");
        var pnlChangelogList = (StackPanel)win.FindName("PnlChangelogList");

        Action<Border, bool> styleRadioCard = delegate (Border bd, bool selected)
        {
            if (bd == null) return;
            bd.BorderBrush = selected ? brush(145, 70, 255) : brush(56, 56, 74);
            bd.Background = selected ? brush(36, 30, 52) : brush(27, 27, 35);
        };

        Action updateChannelCards = delegate
        {
            bool isDev = rbChanDev.IsChecked == true;
            styleRadioCard(bdChanStable, !isDev);
            styleRadioCard(bdChanDev, isDev);
        };

        Action<string> styleUpdateBanner = delegate (string state)
        {
            if (state == "ok")
            {
                bdUpdBanner.Background = brush(20, 43, 32);
                bdUpdBanner.BorderBrush = brush(34, 197, 94);
                txtUpdBannerVer.Foreground = brush(74, 222, 128);
                txtUpdBannerRemote.Foreground = brush(134, 239, 172);
                txtUpdBannerStatus.Foreground = brush(208, 245, 224);
            }
            else if (state == "outdated")
            {
                bdUpdBanner.Background = brush(46, 22, 27);
                bdUpdBanner.BorderBrush = brush(239, 68, 68);
                txtUpdBannerVer.Foreground = brush(248, 113, 113);
                txtUpdBannerRemote.Foreground = brush(252, 165, 165);
                txtUpdBannerStatus.Foreground = brush(254, 202, 202);
            }
            else
            {
                bdUpdBanner.Background = brush(46, 36, 20);
                bdUpdBanner.BorderBrush = brush(245, 158, 11);
                txtUpdBannerVer.Foreground = brush(252, 211, 77);
                txtUpdBannerRemote.Foreground = brush(252, 211, 77);
                txtUpdBannerStatus.Foreground = brush(253, 230, 138);
            }
        };

        // Tab 2 counter list state
        var displayedCounterVarNames = new List<string>();
        Action<string> refreshCounterList = delegate (string selectVarName)
        {
            lock (StateLock)
            {
                listCounters.Items.Clear();
                displayedCounterVarNames.Clear();

                DiscoverAndSyncKnownCounters();
                List<string> known = GetKnownCounterVarNames();
                for (int i = 0; i < known.Count; i++)
                {
                    string varName = known[i];
                    Dictionary<string, object> data = GetCounter(varName);
                    if (data == null) continue;

                    string name = GetCounterField(data, "Name", varName);
                    string type = GetCounterField(data, "Type", "Global");
                    string cat = GetCounterField(data, "Category", "General");
                    int amount = GetCounterAmount(data);
                    bool vis = GetCounterBool(data, "Visible", true);
                    string visIcon = vis ? "👁️" : "🚫";

                    displayedCounterVarNames.Add(varName);
                    listCounters.Items.Add($"{name}  [{type} / {cat}]  =  {amount}  ({visIcon})");
                }

                if (!string.IsNullOrEmpty(selectVarName))
                {
                    int idx = displayedCounterVarNames.IndexOf(selectVarName);
                    if (idx >= 0) listCounters.SelectedIndex = idx;
                }
                else if (listCounters.Items.Count > 0 && listCounters.SelectedIndex < 0)
                {
                    listCounters.SelectedIndex = 0;
                }
            }
        };

        Func<string> getSelectedCounterVarName = delegate
        {
            int idx = listCounters.SelectedIndex;
            if (idx >= 0 && idx < displayedCounterVarNames.Count)
                return displayedCounterVarNames[idx];
            return null;
        };

        Action updateNewCounterScopeUi = delegate
        {
            bool isSpec = rbNewCntSpecific.IsChecked == true;
            txtNewCntCategory.IsEnabled = isSpec;
            btnLoadTwitchCat.IsEnabled = isSpec;
            styleRadioCard(bdNewCntGlobal, !isSpec);
            styleRadioCard(bdNewCntSpecific, isSpec);

            string cleanName = SanitizeCounterName(txtNewCntName.Text);
            string previewName = string.IsNullOrEmpty(cleanName) ? "<name>" : cleanName;
            string previewCat = isSpec ? (string.IsNullOrWhiteSpace(txtNewCntCategory.Text) ? "General" : txtNewCntCategory.Text.Trim()) : "General";
            string previewVar = BuildVarName(previewName, isSpec ? "Specific" : "Global", previewCat);
            txtNewCntPreview.Text = $"GlobalVar: {previewVar}\nChat-Befehl: !{previewName} (+ / - / = / status / show / hide / delete)";
        };

        // Tab 5 live status refresh
        Action refreshLiveStatus = delegate
        {
            List<string> known = GetKnownCounterVarNames();
            int activeCount = 0;
            int visibleCount = 0;
            int pendingDeletes = 0;
            long totalAmount = 0;

            for (int i = 0; i < known.Count; i++)
            {
                string varName = known[i];
                Dictionary<string, object> data = GetCounter(varName);
                if (data == null) continue;
                activeCount++;
                if (GetCounterBool(data, "Visible", true)) visibleCount++;
                totalAmount += GetCounterAmount(data);
                if (!string.IsNullOrEmpty(GetGlobalStringRawNonPersisted(VarPendingDeletePrefix + varName)))
                    pendingDeletes++;
            }

            string lastCheckIso = GetGlobalStringRaw(VarLastUpdateCheckIso);
            string lastCheckDisp = string.IsNullOrEmpty(lastCheckIso) ? "Noch nicht geprüft" : FormatIsoLocalShort(lastCheckIso);
            string latestVer = GetGlobalStringRaw(VarLatestVersion);
            string updAvail = GetGlobalStringRaw(VarUpdateAvailable);
            string updState = string.Equals(updAvail, "true", StringComparison.OrdinalIgnoreCase)
                ? ("Update verfügbar (" + latestVer + ")")
                : (!string.IsNullOrEmpty(latestVer) ? ("Aktuell (" + latestVer + ")") : "Unbekannt");

            txtLiveBox.Text =
                $"Registrierte Counter: {activeCount} (davon sichtbar: {visibleCount})\n" +
                $"Gesamtsumme aller Werte: {totalAmount.ToString(CultureInfo.InvariantCulture)}\n" +
                $"Offene Lösch-Bestätigungen: {pendingDeletes}\n" +
                $"Aktive Sprache: {NormalizeLanguage(working.Language)}  •  Debug-Log: {(working.DebugMode ? "AN" : "AUS")}\n" +
                $"Update-Kanal: {working.UpdateChannel.ToUpperInvariant()}  •  Status: {updState}\n" +
                $"Letzter Update-Check: {lastCheckDisp}\n" +
                $"settings.json: {(HasSettingsFile() ? "Vorhanden" : "Noch nicht gespeichert (Defaults aktiv)")}";

            if (pendingDeletes > 0)
            {
                txtLiveBadge.Text = "LÖSCHUNG OFFEN";
                ellLiveDot.Fill = brush(245, 158, 11);
                txtLiveBadge.Foreground = brush(251, 191, 36);
            }
            else if (working.DebugMode)
            {
                txtLiveBadge.Text = "DEBUG AKTIV";
                ellLiveDot.Fill = brush(56, 189, 248);
                txtLiveBadge.Foreground = brush(125, 211, 252);
            }
            else
            {
                txtLiveBadge.Text = "BEREIT";
                ellLiveDot.Fill = brush(34, 197, 94);
                txtLiveBadge.Foreground = brush(74, 222, 128);
            }
        };

        // Populate Language & Message Keys
        string[] langCodes = new string[] { "de", "en", "es", "fr", "pt-br", "tr", "nl", "pl", "custom" };
        foreach (string lc in langCodes) cmbLang.Items.Add(lc);
        foreach (string k in CustomMessageKeys) listMsgs.Items.Add(k);

        bool suppressSliderSync = false;
        bool suppressMsgEdit = false;

        Action<CounterSettings> bindToUi = delegate (CounterSettings s)
        {
            string normDef = NormalizeDefaultAction(s.DefaultAction);
            if (!cmbDefaultAction.Items.Contains(normDef))
                cmbDefaultAction.Items.Add(normDef);
            cmbDefaultAction.SelectedItem = normDef;

            suppressSliderSync = true;
            int delSec = ClampInt(s.DeleteConfirmSeconds, 5, 300);
            sldDeleteConfirmSec.Value = delSec;
            txtDeleteConfirmSec.Text = delSec.ToString(CultureInfo.InvariantCulture);
            lblDeleteConfirmSec.Text = delSec.ToString(CultureInfo.InvariantCulture) + " s";
            suppressSliderSync = false;

            chkAllowNegative.IsChecked = s.AllowNegative;
            chkBroadcastWs.IsChecked = s.BroadcastWebSocketEvents;

            cmbRightPlus.SelectedItem = NormalizeRight(s.PlusMinRights);
            cmbRightMinus.SelectedItem = NormalizeRight(s.MinusMinRights);
            cmbRightSet.SelectedItem = NormalizeRight(s.SetMinRights);
            cmbRightCreate.SelectedItem = NormalizeRight(s.CreateMinRights);
            cmbRightDelete.SelectedItem = NormalizeRight(s.DeleteMinRights);
            cmbRightShow.SelectedItem = NormalizeRight(s.ShowMinRights);
            cmbRightHide.SelectedItem = NormalizeRight(s.HideMinRights);

            cmbLang.SelectedItem = NormalizeLanguage(s.Language);

            bool isDevChan = string.Equals(s.UpdateChannel, "dev", StringComparison.OrdinalIgnoreCase);
            suppressChanCheck = true;
            rbChanDev.IsChecked = isDevChan;
            rbChanStable.IsChecked = !isDevChan;
            updateChannelCards();
            suppressChanCheck = false;
            chkAutoUpd.IsChecked = s.CheckForUpdates;
            chkNotifyChat.IsChecked = s.UpdateNotifyChat;
            txtUpdBannerVer.Text = $"v{ScriptVersion} ({s.UpdateChannel.ToUpperInvariant()})";

            chkDebug.IsChecked = s.DebugMode;
            refreshCounterList(null);
            refreshLiveStatus();
        };

        // Init defaults for Tab 2 New Counter card
        rbNewCntGlobal.IsChecked = true;
        updateNewCounterScopeUi();

        bindToUi(working);
        styleUpdateBanner("unknown");

        // --- Tab 1 Events ---
        sldDeleteConfirmSec.ValueChanged += delegate
        {
            if (suppressSliderSync) return;
            suppressSliderSync = true;
            int val = ClampInt((int)Math.Round(sldDeleteConfirmSec.Value), 5, 300);
            txtDeleteConfirmSec.Text = val.ToString(CultureInfo.InvariantCulture);
            lblDeleteConfirmSec.Text = val.ToString(CultureInfo.InvariantCulture) + " s";
            suppressSliderSync = false;
        };
        txtDeleteConfirmSec.TextChanged += delegate
        {
            if (suppressSliderSync) return;
            if (int.TryParse(txtDeleteConfirmSec.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                suppressSliderSync = true;
                int clamped = ClampInt(parsed, 5, 300);
                sldDeleteConfirmSec.Value = clamped;
                lblDeleteConfirmSec.Text = clamped.ToString(CultureInfo.InvariantCulture) + " s";
                suppressSliderSync = false;
            }
        };
        btnRightsAllMod.Click += delegate
        {
            for (int i = 0; i < rightCombos.Length; i++) rightCombos[i].SelectedItem = "Moderator";
            setStatus("Alle Rechte auf 'Moderator' gesetzt (noch nicht gespeichert).", brush(145, 70, 255));
        };
        btnRightsPlusMinusUser.Click += delegate
        {
            cmbRightPlus.SelectedItem = "User";
            cmbRightMinus.SelectedItem = "User";
            cmbRightSet.SelectedItem = "Moderator";
            cmbRightCreate.SelectedItem = "Moderator";
            cmbRightDelete.SelectedItem = "Moderator";
            cmbRightShow.SelectedItem = "Moderator";
            cmbRightHide.SelectedItem = "Moderator";
            setStatus("+/- für alle User freigegeben (noch nicht gespeichert).", brush(145, 70, 255));
        };

        // --- Tab 2 Events (Counter Management) ---
        rbNewCntGlobal.Checked += delegate { updateNewCounterScopeUi(); };
        rbNewCntSpecific.Checked += delegate { updateNewCounterScopeUi(); };
        txtNewCntName.TextChanged += delegate { updateNewCounterScopeUi(); };
        txtNewCntCategory.TextChanged += delegate { updateNewCounterScopeUi(); };

        btnRefreshCounters.Click += delegate
        {
            refreshCounterList(getSelectedCounterVarName());
            setStatus("Counter-Liste aktualisiert.", brush(34, 197, 94));
        };

        btnScanCounter.Click += delegate
        {
            string scanName = SanitizeCounterName(txtScanName.Text);
            if (string.IsNullOrEmpty(scanName))
            {
                setStatus("Bitte einen gültigen Counter-Namen zum Suchen eingeben.", brush(245, 158, 11));
                return;
            }
            string rawCat = (txtScanCat.Text ?? "").Trim();
            bool isSpec = !string.IsNullOrEmpty(rawCat) &&
                          !string.Equals(rawCat, "General", StringComparison.OrdinalIgnoreCase) &&
                          !string.Equals(rawCat, "Global", StringComparison.OrdinalIgnoreCase);
            string varName = BuildVarName(scanName, isSpec ? "Specific" : "Global", isSpec ? rawCat : "General");
            Dictionary<string, object> found = GetCounter(varName);
            if (found == null)
            {
                setStatus($"Kein Counter unter '{varName}' gefunden.", brush(239, 68, 68));
                MessageBox.Show(win, $"Unter '{varName}' wurde kein bestehender Counter in Streamer.bot gefunden.", "Counter-Suche", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            RegisterKnownCounter(varName);
            refreshCounterList(varName);
            setStatus($"Counter '{varName}' gefunden und registriert.", brush(34, 197, 94));
        };

        Action<int, bool> adjustSelectedCounter = delegate (int delta, bool setExact)
        {
            string varName = getSelectedCounterVarName();
            if (string.IsNullOrEmpty(varName))
            {
                setStatus("Bitte zuerst einen Counter in der Liste auswählen.", brush(245, 158, 11));
                return;
            }
            lock (StateLock)
            {
                Dictionary<string, object> data = GetCounter(varName);
                if (data == null)
                {
                    refreshCounterList(null);
                    setStatus("Ausgewählter Counter existiert nicht mehr.", brush(239, 68, 68));
                    return;
                }
                int current = GetCounterAmount(data);
                long next = setExact ? (long)delta : ((long)current + (long)delta);
                if (next > int.MaxValue) next = int.MaxValue;
                if (next < int.MinValue) next = int.MinValue;
                if (chkAllowNegative.IsChecked != true && next < 0)
                {
                    setStatus("Negative Werte sind in den Einstellungen deaktiviert.", brush(245, 158, 11));
                    return;
                }
                data["Amount"] = (int)next;
                SaveCounter(varName, data);
                BroadcastCounterEvent("update", data);
                refreshCounterList(varName);
                setStatus($"Counter '{GetCounterField(data, "Name", varName)}' auf {(int)next} aktualisiert.", brush(34, 197, 94));
            }
        };

        btnCntMinus.Click += delegate { adjustSelectedCounter(-1, false); };
        btnCntPlus.Click += delegate { adjustSelectedCounter(1, false); };
        btnCntReset.Click += delegate { adjustSelectedCounter(0, true); };
        btnCntSet.Click += delegate
        {
            if (!int.TryParse(txtCntSetVal.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetVal))
            {
                setStatus("Ungültiger Zahlenwert im Set-Feld.", brush(239, 68, 68));
                return;
            }
            adjustSelectedCounter(targetVal, true);
        };
        btnCntToggleVis.Click += delegate
        {
            string varName = getSelectedCounterVarName();
            if (string.IsNullOrEmpty(varName)) return;
            lock (StateLock)
            {
                Dictionary<string, object> data = GetCounter(varName);
                if (data == null) return;
                bool nextVis = !GetCounterBool(data, "Visible", true);
                data["Visible"] = nextVis;
                SaveCounter(varName, data);
                BroadcastCounterEvent("visibility", data);
                refreshCounterList(varName);
                setStatus($"Sichtbarkeit für '{GetCounterField(data, "Name", varName)}': {(nextVis ? "eingeblendet" : "ausgeblendet")}.", brush(34, 197, 94));
            }
        };
        btnCntDelete.Click += delegate
        {
            string varName = getSelectedCounterVarName();
            if (string.IsNullOrEmpty(varName)) return;
            if (MessageBox.Show(win, $"Möchtest du den Counter '{varName}' wirklich endgültig löschen?", "Counter löschen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            lock (StateLock)
            {
                Dictionary<string, object> data = GetCounter(varName);
                CPH.UnsetGlobalVar(varName, true);
                CPH.UnsetGlobalVar(VarPendingDeletePrefix + varName, false);
                UnregisterKnownCounter(varName);
                if (data != null) BroadcastCounterEvent("delete", data);
                refreshCounterList(null);
                setStatus($"Counter '{varName}' gelöscht.", brush(245, 158, 11));
            }
        };

        btnLoadTwitchCat.Click += delegate
        {
            btnLoadTwitchCat.IsEnabled = false;
            setStatus("Lade aktuelle Twitch-Kategorie...", brush(56, 189, 248));
            ThreadPool.QueueUserWorkItem(delegate
            {
                string game = QueryTwitchBroadcasterGame();
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        btnLoadTwitchCat.IsEnabled = (rbNewCntSpecific.IsChecked == true);
                        if (!string.IsNullOrWhiteSpace(game))
                        {
                            txtNewCntCategory.Text = game.Trim();
                            setStatus($"Twitch-Kategorie geladen: {game.Trim()}", brush(34, 197, 94));
                        }
                        else
                        {
                            setStatus("Konnte keine aktuelle Twitch-Kategorie ermitteln.", brush(245, 158, 11));
                        }
                    }));
                }
                catch { }
            });
        };

        btnCreateCounter.Click += delegate
        {
            string cleanName = SanitizeCounterName(txtNewCntName.Text);
            if (string.IsNullOrEmpty(cleanName))
            {
                MessageBox.Show(win, "Bitte einen gültigen Counter-Namen (Buchstaben/Zahlen) eingeben.", "Counter erstellen", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool isSpec = rbNewCntSpecific.IsChecked == true;
            string rawCat = (txtNewCntCategory.Text ?? "").Trim();
            if (isSpec && (string.IsNullOrEmpty(rawCat) || string.Equals(rawCat, "General", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(win, "Für einen kategorie-spezifischen Counter bitte einen Kategorienamen angeben.", "Counter erstellen", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(txtNewCntAmount.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int startAmount))
                startAmount = 0;
            if (chkAllowNegative.IsChecked != true && startAmount < 0)
                startAmount = 0;

            string type = isSpec ? "Specific" : "Global";
            string category = isSpec ? TruncateString(rawCat, MaxCategoryLength) : "General";
            string varName = BuildVarName(cleanName, type, category);

            lock (StateLock)
            {
                if (!string.IsNullOrEmpty(CPH.GetGlobalVar<string>(varName, true)))
                {
                    RegisterKnownCounter(varName);
                    refreshCounterList(varName);
                    MessageBox.Show(win, $"Der Counter '{cleanName}' ({category}) existiert bereits!", "Counter erstellen", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var newCounter = new Dictionary<string, object>
                {
                    { "Visible", chkNewCntVisible.IsChecked == true },
                    { "Name", cleanName },
                    { "Type", type },
                    { "Category", category },
                    { "Amount", startAmount }
                };
                SaveCounter(varName, newCounter);
                BroadcastCounterEvent("create", newCounter);
                refreshCounterList(varName);
                setStatus($"Counter '{cleanName}' [{category}] erstellt (Startwert: {startAmount}).", brush(34, 197, 94));
            }
        };

        // --- Tab 3 Events (Language & Messages) ---
        string[] placeholders = new string[]
        {
            "%name%", "%category%", "%type%", "%amount%", "%oldAmount%", "%newAmount%",
            "%count%", "%state%", "%seconds%", "%action%", "%user%", "%requiredRight%",
            "%currentVersion%", "%latestVersion%", "%filePath%", "%url%"
        };
        foreach (string ph in placeholders)
        {
            string token = ph;
            var chip = new Button
            {
                Content = token,
                Background = brush(46, 34, 72),
                Foreground = brush(212, 181, 255),
                BorderBrush = brush(107, 63, 160),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 5),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            chip.Click += delegate
            {
                int pos = txtMsgEditor.CaretIndex;
                txtMsgEditor.Text = (txtMsgEditor.Text ?? "").Insert(pos, token);
                txtMsgEditor.CaretIndex = pos + token.Length;
                txtMsgEditor.Focus();
            };
            wrapChips.Children.Add(chip);
        }

        Action refreshMsgPreview = delegate
        {
            string txt = txtMsgEditor.Text ?? "";
            string preview = txt
                .Replace("%name%", "fail")
                .Replace("%category%", "Valorant")
                .Replace("%type%", "Specific")
                .Replace("%amount%", "42")
                .Replace("%oldAmount%", "41")
                .Replace("%newAmount%", "42")
                .Replace("%count%", "3")
                .Replace("%state%", "eingeblendet")
                .Replace("%seconds%", txtDeleteConfirmSec.Text)
                .Replace("%action%", "xyz")
                .Replace("%user%", "NEoShadow02")
                .Replace("%requiredRight%", "Moderator")
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%latestVersion%", "2.1.0")
                .Replace("%filePath%", @".\Streamer.bot\plugins\sbot_counter\updates\2.1.0\update.sb")
                .Replace("%url%", GitHubReleasesFallbackUrl);
            txtMsgPreview.Text = UiText("lang_preview_hdr", currentUiLang) + preview;
        };

        Action loadSelectedMsgKey = delegate
        {
            if (listMsgs.SelectedItem == null) return;
            string key = listMsgs.SelectedItem.ToString();
            lblEditKey.Text = UiText("lang_editor_title", currentUiLang) + ": " + key;
            suppressMsgEdit = true;
            string selectedLang = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : "en";
            if (selectedLang == "custom" && working.CustomMessages.TryGetValue(key, out string customVal) && !string.IsNullOrEmpty(customVal))
                txtMsgEditor.Text = customVal;
            else
                txtMsgEditor.Text = GetBuiltInMessage(key, selectedLang == "custom" ? "en" : selectedLang);
            suppressMsgEdit = false;
            refreshMsgPreview();
        };

        listMsgs.SelectionChanged += delegate { loadSelectedMsgKey(); };
        cmbLang.SelectionChanged += delegate
        {
            if (cmbLang.SelectedItem != null)
            {
                working.Language = NormalizeLanguage(cmbLang.SelectedItem.ToString());
                applyGuiLanguage?.Invoke(working.Language);
            }
            loadSelectedMsgKey();
        };

        txtMsgEditor.TextChanged += delegate
        {
            if (suppressMsgEdit || listMsgs.SelectedItem == null) return;
            string key = listMsgs.SelectedItem.ToString();
            working.CustomMessages[key] = txtMsgEditor.Text;
            if (cmbLang.SelectedItem == null || !string.Equals(cmbLang.SelectedItem.ToString(), "custom", StringComparison.OrdinalIgnoreCase))
            {
                working.Language = "custom";
                cmbLang.SelectedItem = "custom";
                applyGuiLanguage?.Invoke("custom");
            }
            refreshMsgPreview();
        };

        btnLoadTemplate.Click += delegate
        {
            string srcLang = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : "en";
            if (srcLang == "custom") srcLang = "en";
            foreach (string k in CustomMessageKeys)
                working.CustomMessages[k] = GetBuiltInMessage(k, srcLang);
            working.Language = "custom";
            cmbLang.SelectedItem = "custom";
            applyGuiLanguage?.Invoke("custom");
            loadSelectedMsgKey();
            setStatus(UiTextFmt("lang_tpl_loaded", currentUiLang, srcLang), brush(34, 197, 94));
        };

        btnResetTexts.Click += delegate
        {
            working.CustomMessages.Clear();
            loadSelectedMsgKey();
            setStatus(UiText("lang_custom_cleared", currentUiLang), brush(154, 154, 176));
        };
        if (listMsgs.Items.Count > 0) listMsgs.SelectedIndex = 0;

        // --- Tab 4 Events (Update & Channel - Async HTTP via ThreadPool) ---
        int updateCheckSeq = 0;
        Action<string, bool> runAsyncUpdateCheck = delegate (string selChan, bool showFooterStatus)
        {
            string ch = string.Equals(selChan, "dev", StringComparison.OrdinalIgnoreCase) ? "dev" : "stable";
            int mySeq = ++updateCheckSeq;
            styleUpdateBanner("unknown");
            txtUpdBannerVer.Text = "v" + ScriptVersion + " (" + ch.ToUpperInvariant() + ")";
            txtUpdBannerRemote.Text = "Remote-Version: wird geprüft...";
            txtUpdBannerStatus.Text = "Automatischer Abgleich mit GitHub läuft...";
            if (showFooterStatus) setStatus("🔍 Prüfe GitHub (" + ch + ")...", brush(245, 158, 11));
            btnCheckNow.IsEnabled = false;

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult res = null;
                string errMsg = null;
                try { res = QueryUpdateInfo(ch); }
                catch (Exception ex) { errMsg = SanitizeLogText(ex.Message); }
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        if (isWindowClosed || mySeq != updateCheckSeq) return;
                        btnCheckNow.IsEnabled = true;
                        if (res == null || !res.Success)
                        {
                            string errTxt = !string.IsNullOrWhiteSpace(errMsg)
                                ? errMsg
                                : (res != null && !string.IsNullOrWhiteSpace(res.ErrorMessage) ? SanitizeLogText(res.ErrorMessage) : "keine Antwort von GitHub");
                            styleUpdateBanner("unknown");
                            txtUpdBannerRemote.Text = "Remote-Version: unbekannt";
                            txtUpdBannerStatus.Text = "Status unbekannt (" + errTxt + ")";
                            if (showFooterStatus) setStatus("⚠️ Update-Prüfung fehlgeschlagen.", brush(245, 158, 11));
                            return;
                        }

                        string rawRemote = (res.DisplayVersion ?? "").Trim();
                        string remoteText = string.IsNullOrEmpty(rawRemote)
                            ? "unbekannt"
                            : (rawRemote.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? rawRemote : ("v" + rawRemote));
                        string _uRemClean = (remoteText ?? "").Trim();
                        if (_uRemClean.StartsWith("vdev-", StringComparison.OrdinalIgnoreCase)) _uRemClean = _uRemClean.Substring(1);
                        bool _uIsDev = (rbChanDev != null && rbChanDev.IsChecked == true) || _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase);
                        if (_uIsDev)
                        {
                            string _uRemSha = _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase) ? _uRemClean.Substring(4).Trim() : ((_uRemClean.LastIndexOf('(') >= 0 && _uRemClean.LastIndexOf(')') > _uRemClean.LastIndexOf('(') + 1) ? _uRemClean.Substring(_uRemClean.LastIndexOf('(') + 1, _uRemClean.LastIndexOf(')') - _uRemClean.LastIndexOf('(') - 1).Trim() : _uRemClean); if (_uRemSha.Length > 7) _uRemSha = _uRemSha.Substring(0, 7);
                            string _uLocSha = "";
                            try { _uLocSha = (CPH.GetGlobalVar<string>(VarInstalledDevSha, true) ?? "").Trim(); } catch { }
                            _uLocSha = ResolveInstalledDevShaWithFolderFallback(_uLocSha); string _uLocShort = _uLocSha.Length >= 7 ? _uLocSha.Substring(0, 7).ToLowerInvariant() : (_uLocSha.Length > 0 ? _uLocSha.ToLowerInvariant() : "unbekannt");
                            txtUpdBannerVer.Text = "v" + ScriptVersion + " • Commit " + _uLocShort + " (DEV)";
                            txtUpdBannerRemote.Text = "Remote-Version: v" + ScriptVersion + " • Commit " + _uRemSha + " (DEV)";
                        }
                        else
                        {
                            txtUpdBannerVer.Text = "v" + ScriptVersion + " (STABLE)";
                            txtUpdBannerRemote.Text = "Remote-Version: " + (_uRemClean == "unbekannt" || _uRemClean.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? _uRemClean : ("v" + _uRemClean));
                        }
                        if (res.UpdateAvailable)
                        {
                            styleUpdateBanner("outdated");
                            txtUpdBannerStatus.Text = "Update erforderlich! Neue Version auf GitHub verfügbar.";
                            if (showFooterStatus) setStatus("🔔 Update verfügbar: " + remoteText, brush(239, 68, 68));
                        }
                        else
                        {
                            styleUpdateBanner("ok");
                            txtUpdBannerStatus.Text = "Aktuell — du nutzt die neueste Version.";
                            if (showFooterStatus) setStatus("✅ Aktuell (" + remoteText + ")", brush(34, 197, 94));
                        }
                    }));
                }
                catch { }
            });
        };

        rbChanStable.Checked += delegate
        {
            updateChannelCards();
            if (!suppressChanCheck) runAsyncUpdateCheck("stable", false);
        };
        rbChanDev.Checked += delegate
        {
            updateChannelCards();
            if (!suppressChanCheck) runAsyncUpdateCheck("dev", false);
        };
        runAsyncUpdateCheck(working.UpdateChannel, false);

        Action refreshTokenStatus = delegate
        {
            try
            {
                string tokenPath = Path.Combine(GetDataDirectory(), GitHubTokenFileName);
                if (File.Exists(tokenPath))
                {
                    string raw = File.ReadAllText(tokenPath, Encoding.UTF8).Trim();
                    if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                    {
                        txtTokenStatus.Text = "🔒 Gespeichert in data\\github_token.txt (Windows DPAPI verschlüsselt)";
                        txtTokenStatus.Foreground = brush(74, 222, 128);
                        return;
                    }
                    if (!string.IsNullOrEmpty(raw))
                    {
                        txtTokenStatus.Text = "⚠️ Klartext in data\\github_token.txt gefunden (wird beim Prüfen migriert)";
                        txtTokenStatus.Foreground = brush(252, 211, 77);
                        return;
                    }
                }
                string envTok = Environment.GetEnvironmentVariable(GitHubTokenEnvVar);
                if (!string.IsNullOrWhiteSpace(envTok))
                {
                    txtTokenStatus.Text = "🌐 Aktiv über Umgebungsvariable " + GitHubTokenEnvVar;
                    txtTokenStatus.Foreground = brush(134, 239, 172);
                    return;
                }
                txtTokenStatus.Text = "Kein Token hinterlegt (nur für private Repos oder höhere API-Limits nötig)";
                txtTokenStatus.Foreground = brush(154, 154, 176);
            }
            catch { }
        };
        try { GetOptionalGitHubToken(); } catch { }
        refreshTokenStatus();

        btnSaveToken.Click += delegate
        {
            string entered = StripControlChars(pwdGitHubToken.Password ?? "").Trim();
            if (string.IsNullOrEmpty(entered))
            {
                MessageBox.Show(win, "Bitte einen gültigen GitHub-Token eingeben (oder 'Entfernen' klicken).", "GitHub-Token", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (SaveSecretFile(GitHubTokenFileName, entered))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                setStatus("🔒 GitHub-Token DPAPI-verschlüsselt gespeichert.", brush(74, 222, 128));
            }
            else
            {
                MessageBox.Show(win, "Token konnte nicht gespeichert werden. Details siehe Streamer.bot-Log.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        btnClearToken.Click += delegate
        {
            if (SaveSecretFile(GitHubTokenFileName, ""))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                setStatus("🗑️ GitHub-Token entfernt.", brush(154, 154, 176));
            }
        };

        btnCheckNow.Click += delegate
        {
            runAsyncUpdateCheck(rbChanDev.IsChecked == true ? "dev" : "stable", true);
        };

        Action saveGuiSettingsSilent = null;

        btnDlUpdate.Click += delegate
        {
            string selChan = rbChanDev.IsChecked == true ? "dev" : "stable";
            btnDlUpdate.IsEnabled = false;
            setStatus($"Lade Update ({selChan}) von GitHub...", brush(56, 189, 248));

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateDownloadResult dl = ExecuteUpdateDownload(forceDownload: true, fullImport: false, channelOverride: selChan, allowDowngrade: false);
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        btnDlUpdate.IsEnabled = true;
                        if (dl.Success)
                        {
                            if (!dl.CopiedToClipboard && !string.IsNullOrEmpty(dl.FilePath) && File.Exists(dl.FilePath))
                            {
                                try { Clipboard.SetText(File.ReadAllText(dl.FilePath, Encoding.UTF8)); } catch { }
                            }
                            if (saveGuiSettingsSilent != null) saveGuiSettingsSilent();
                            styleUpdateBanner("ok");
                            string version = "v" + dl.DisplayVersion;
                            string msg = "Update " + version + " gespeichert (" + FormatChatSafePath(dl.FilePath, false) + ") & in Zwischenablage kopiert!\n\nIn Streamer.bot: Import → Strg+V → Overwrite Existing → Import.\n\nAlle Einstellungen wurden gespeichert und dieses Fenster wird jetzt automatisch geschlossen, damit der Import in Streamer.bot nicht hängt.";
                            txtUpdBannerStatus.Text = $"Heruntergeladen: {version}";
                            setStatus($"Update {version} bereit.", brush(34, 197, 94));
                            MessageBox.Show(win, msg, "Update heruntergeladen", MessageBoxButton.OK, MessageBoxImage.Information);
                            win.Close();
                        }
                        else
                        {
                            styleUpdateBanner("outdated");
                            txtUpdBannerStatus.Text = "Download fehlgeschlagen: " + dl.ErrorMessage;
                            setStatus("Download fehlgeschlagen: " + dl.ErrorMessage, brush(239, 68, 68));
                            MessageBox.Show(win, "Update-Download fehlgeschlagen:\n" + dl.ErrorMessage, "Update fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }));
                }
                catch { }
            });
        };

        btnRollback.Click += delegate
        {
            MessageBoxResult confirm = MessageBox.Show(
                win,
                "Möchtest du den Update-Kanal auf 'Stable' umstellen und das neueste Stable-Release (update.sb) für den Rollback herunterladen?\n\nNach dem Download in Streamer.bot: Import → Strg+V → Overwrite Existing.",
                "Rollback auf Stable",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            suppressChanCheck = true;
            rbChanStable.IsChecked = true;
            updateChannelCards();
            suppressChanCheck = false;
            working.UpdateChannel = "stable";
            SaveSettings(working);
            applyChanBadge("stable");
            btnRollback.IsEnabled = false;
            setStatus("Lade letztes Stable-Release (Rollback)...", brush(245, 158, 11));

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateDownloadResult dl = ExecuteUpdateDownload(forceDownload: true, fullImport: false, channelOverride: "stable", allowDowngrade: true);
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        btnRollback.IsEnabled = true;
                        txtUpdBannerVer.Text = $"v{ScriptVersion} (STABLE)";
                        if (dl.Success)
                        {
                            if (!dl.CopiedToClipboard && !string.IsNullOrEmpty(dl.FilePath) && File.Exists(dl.FilePath))
                            {
                                try { Clipboard.SetText(File.ReadAllText(dl.FilePath, Encoding.UTF8)); } catch { }
                            }
                            if (saveGuiSettingsSilent != null) saveGuiSettingsSilent();
                            styleUpdateBanner("ok");
                            string version = "v" + dl.DisplayVersion;
                            string msg = "Rollback auf " + version + " gespeichert (" + FormatChatSafePath(dl.FilePath, false) + ") & in Zwischenablage kopiert!\n\nIn Streamer.bot: Import → Strg+V → Overwrite Existing → Import.\n\nAlle Einstellungen wurden gespeichert und dieses Fenster wird jetzt automatisch geschlossen, damit der Import in Streamer.bot nicht hängt.";
                            txtUpdBannerStatus.Text = $"Stable-Rollback {version} bereit.";
                            setStatus($"Stable-Rollback {version} gespeichert.", brush(34, 197, 94));
                            MessageBox.Show(win, msg, "Stable Rollback bereit", MessageBoxButton.OK, MessageBoxImage.Information);
                            win.Close();
                        }
                        else
                        {
                            styleUpdateBanner("outdated");
                            txtUpdBannerStatus.Text = "Rollback fehlgeschlagen: " + dl.ErrorMessage;
                            setStatus("Rollback fehlgeschlagen: " + dl.ErrorMessage, brush(239, 68, 68));
                            MessageBox.Show(win, "Rollback fehlgeschlagen:\n" + dl.ErrorMessage, "Rollback fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }));
                }
                catch { }
            });
        };

        btnOpenUpdDir.Click += delegate { OpenDirectoryInExplorer(GetUpdateOutputDirectory()); };

        // --- Tab 5 Events (System & Status) ---
        btnOpenPluginDir.Click += delegate { OpenDirectoryInExplorer(GetPluginRootDirectory()); };
        btnOpenDataDir.Click += delegate { OpenDirectoryInExplorer(GetDataDirectory()); };
        btnOpenBackupsDir.Click += delegate { OpenDirectoryInExplorer(GetSettingsBackupsDirectory()); };
        btnOpenGitHub.Click += delegate
        {
            try { Process.Start(new ProcessStartInfo(GitHubRepoUrl) { UseShellExecute = true }); }
            catch { }
        };

        btnMigrate.Click += delegate
        {
            bool hasLegacyCfg = HasLegacySettings();
            int discoveredCounters = DiscoverAndSyncKnownCounters();
            int totalCounters = GetKnownCounterVarNames().Count;

            if (!hasLegacyCfg && discoveredCounters == 0)
            {
                refreshCounterList(getSelectedCounterVarName());
                refreshPluginVarsList(true);
                refreshLiveStatus();
                string infoMsg = totalCounters > 0
                    ? $"Es wurden keine alten v1.0.2-Einstellungen oder neuen Counter gefunden.\nAlle {totalCounters} vorhandenen Counter sind bereits registriert; deine settings.json wurde nicht verändert."
                    : "Es wurden keine alten v1.0.2-Einstellungen oder bestehenden Counter in Streamer.bot GlobalVars gefunden.\nDeine aktuelle settings.json wurde nicht verändert.";
                setStatus("Keine neuen Legacy-Daten vorhanden.", brush(245, 158, 11));
                MessageBox.Show(win, infoMsg, "Migration aus v1.0.2", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (hasLegacyCfg)
            {
                CounterSettings mig = working.Clone();
                ApplyLegacySettingsTo(mig);
                SaveSettings(mig);
                working = mig.Clone();
            }

            bindToUi(working);
            refreshPluginVarsList(true);

            string summary;
            if (hasLegacyCfg && discoveredCounters > 0)
                summary = $"Vorhandene v1.0.2-Einstellungen wurden in settings.json übernommen und {discoveredCounters} bestehende Counter aus GlobalVars erkannt (gesamt: {totalCounters}).";
            else if (hasLegacyCfg)
                summary = $"Vorhandene v1.0.2-Einstellungen wurden erfolgreich in settings.json übernommen (registrierte Counter: {totalCounters}).";
            else
                summary = $"{discoveredCounters} bestehende Counter wurden aus Streamer.bot GlobalVars erkannt und geladen (gesamt: {totalCounters}).\nDeine settings.json wurde nicht verändert.";

            setStatus($"Legacy-Migration abgeschlossen ({discoveredCounters} neue Counter).", brush(34, 197, 94));
            MessageBox.Show(win, summary, "Migration abgeschlossen", MessageBoxButton.OK, MessageBoxImage.Information);
        };

        btnClearPendingDeletes.Click += delegate
        {
            List<string> known = GetKnownCounterVarNames();
            int cleared = 0;
            for (int i = 0; i < known.Count; i++)
            {
                string pk = VarPendingDeletePrefix + known[i];
                if (!string.IsNullOrEmpty(GetGlobalStringRawNonPersisted(pk)))
                {
                    CPH.UnsetGlobalVar(pk, false);
                    cleared++;
                }
            }
            refreshLiveStatus();
            setStatus($"{cleared} offene Lösch-Bestätigung(en) zurückgesetzt.", brush(34, 197, 94));
        };

        btnReloadSettings.Click += delegate
        {
            working = LoadSettings(forceReload: true).Clone();
            bindToUi(working);
            applyChanBadge(working.UpdateChannel);
            setStatus("settings.json von Disk neu geladen.", brush(34, 197, 94));
        };

        var liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        liveTimer.Tick += delegate
        {
            try
            {
                if (tabPanels[4].Visibility == Visibility.Visible)
                    refreshLiveStatus();
            }
            catch { }
        };
        win.Closed += delegate
        {
            isWindowClosed = true;
            liveTimer.Stop();
        };
        liveTimer.Start();

        // --- Tab 6 Events (Changelog) ---
        string currentLogMode = string.Equals(working.UpdateChannel, "stable", StringComparison.OrdinalIgnoreCase) ? "stable" : "dev";
        bool changelogLoading = false;

        Action<string> styleLogModeButtons = delegate (string mode)
        {
            bool isDevMode = string.Equals(mode, "dev", StringComparison.OrdinalIgnoreCase);
            btnLogDev.Background = isDevMode ? brush(46, 34, 72) : brush(42, 42, 56);
            btnLogDev.BorderBrush = isDevMode ? brush(145, 70, 255) : brush(66, 66, 86);
            btnLogDev.Foreground = isDevMode ? brush(215, 194, 255) : brush(236, 236, 245);

            btnLogStable.Background = !isDevMode ? brush(20, 50, 34) : brush(42, 42, 56);
            btnLogStable.BorderBrush = !isDevMode ? brush(34, 197, 94) : brush(66, 66, 86);
            btnLogStable.Foreground = !isDevMode ? brush(74, 222, 128) : brush(236, 236, 245);
        };

        Action<string, List<ChangelogEntry>, string> renderChangelogEntries = delegate (string mode, List<ChangelogEntry> entries, string err)
        {
            pnlChangelogList.Children.Clear();
            bool isDevMode = string.Equals(mode, "dev", StringComparison.OrdinalIgnoreCase);
            string sourceLabel = isDevMode
                ? (GitHubRepoOwner + "/" + GitHubRepoName + " (Branch: dev)")
                : (GitHubRepoOwner + "/" + GitHubRepoName + " (Releases)");

            if (!string.IsNullOrEmpty(err))
            {
                txtChangelogMeta.Text = "Quelle: " + sourceLabel + "  •  Fehler beim Laden";
                pnlChangelogList.Children.Add(new Border
                {
                    Background = brush(54, 25, 31),
                    BorderBrush = brush(142, 42, 54),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 10, 12, 10),
                    Child = new TextBlock
                    {
                        Text = "Changelog konnte nicht von GitHub geladen werden: " + err + "\nNutze „Auf GitHub öffnen“, um den Verlauf direkt im Browser anzusehen.",
                        Foreground = brush(255, 180, 180),
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12.5
                    }
                });
                return;
            }

            if (entries == null || entries.Count == 0)
            {
                txtChangelogMeta.Text = "Quelle: " + sourceLabel + "  •  Keine Einträge gefunden";
                pnlChangelogList.Children.Add(new TextBlock
                {
                    Text = "Keine Einträge in diesem Kanal gefunden.",
                    Foreground = brush(154, 154, 176),
                    Margin = new Thickness(4, 8, 4, 8)
                });
                return;
            }

            txtChangelogMeta.Text = "Quelle: " + sourceLabel + "  •  " + entries.Count + " Einträge  •  Stand: " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

            for (int i = 0; i < entries.Count; i++)
            {
                ChangelogEntry entry = entries[i];
                string entryUrl = entry.Url;

                SolidColorBrush bBg = brush(42, 42, 56);
                SolidColorBrush bBd = brush(78, 78, 102);
                SolidColorBrush bFg = brush(200, 200, 218);

                if (entry.Badge == "FIX")
                {
                    bBg = brush(20, 50, 34);
                    bBd = brush(34, 197, 94);
                    bFg = brush(74, 222, 128);
                }
                else if (entry.Badge == "FEAT")
                {
                    bBg = brush(46, 34, 72);
                    bBd = brush(145, 70, 255);
                    bFg = brush(196, 155, 255);
                }
                else if (entry.Badge == "RELEASE")
                {
                    bBg = brush(58, 43, 18);
                    bBd = brush(180, 116, 9);
                    bFg = brush(251, 191, 36);
                }
                else if (entry.Badge == "IMPROVE")
                {
                    bBg = brush(18, 46, 56);
                    bBd = brush(56, 189, 248);
                    bFg = brush(125, 211, 252);
                }

                var headerDock = new DockPanel { LastChildFill = true };
                var openBtn = new Button
                {
                    Content = "↗ GitHub",
                    Background = brush(34, 34, 46),
                    Foreground = brush(185, 185, 210),
                    BorderBrush = brush(62, 62, 84),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 2, 8, 2),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                DockPanel.SetDock(openBtn, Dock.Right);
                openBtn.Click += delegate
                {
                    try { Process.Start(new ProcessStartInfo(entryUrl) { UseShellExecute = true }); }
                    catch { }
                };
                headerDock.Children.Add(openBtn);

                var leftMeta = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                leftMeta.Children.Add(new Border
                {
                    Background = bBg,
                    BorderBrush = bBd,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = new TextBlock
                    {
                        Text = entry.Badge,
                        Foreground = bFg,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold
                    }
                });

                if (!string.IsNullOrEmpty(entry.RefCode))
                {
                    leftMeta.Children.Add(new TextBlock
                    {
                        Text = entry.RefCode,
                        Foreground = brush(169, 112, 255),
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 11.5,
                        FontWeight = FontWeights.Bold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 10, 0)
                    });
                }

                if (!string.IsNullOrEmpty(entry.DateText))
                {
                    leftMeta.Children.Add(new TextBlock
                    {
                        Text = entry.DateText,
                        Foreground = brush(140, 140, 165),
                        FontSize = 11,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                headerDock.Children.Add(leftMeta);

                var cardStack = new StackPanel();
                cardStack.Children.Add(headerDock);
                cardStack.Children.Add(new TextBlock
                {
                    Text = entry.Title,
                    Foreground = brush(240, 240, 248),
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 0)
                });

                if (!string.IsNullOrEmpty(entry.Details))
                {
                    cardStack.Children.Add(new TextBlock
                    {
                        Text = entry.Details,
                        Foreground = brush(165, 165, 188),
                        FontSize = 11.8,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }

                pnlChangelogList.Children.Add(new Border
                {
                    Background = brush(23, 23, 30),
                    BorderBrush = brush(52, 52, 68),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 0, 0, 8),
                    Child = cardStack
                });
            }
        };

        Action<string, bool> loadChangelog = delegate (string mode, bool forceReload)
        {
            currentLogMode = string.Equals(mode, "stable", StringComparison.OrdinalIgnoreCase) ? "stable" : "dev";
            styleLogModeButtons(currentLogMode);

            if (!forceReload)
            {
                lock (StateLock)
                {
                    if (ChangelogCache.TryGetValue(currentLogMode, out List<ChangelogEntry> cached) && cached != null)
                    {
                        renderChangelogEntries(currentLogMode, cached, "");
                        return;
                    }
                }
            }

            if (changelogLoading) return;

            changelogLoading = true;
            btnLogRefresh.IsEnabled = false;
            txtChangelogMeta.Text = "Lade Änderungen von GitHub (" + currentLogMode + ")...";
            pnlChangelogList.Children.Clear();
            pnlChangelogList.Children.Add(new TextBlock
            {
                Text = "⏳ Lade aktuelle Fixes & Commits aus " + GitHubRepoOwner + "/" + GitHubRepoName + "...",
                Foreground = brush(154, 154, 176),
                Margin = new Thickness(4, 10, 4, 10)
            });

            string reqMode = currentLogMode;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string fetchErr;
                List<ChangelogEntry> fetched = FetchRepositoryChangelog(reqMode, forceReload, out fetchErr);
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        changelogLoading = false;
                        btnLogRefresh.IsEnabled = true;
                        if (string.Equals(currentLogMode, reqMode, StringComparison.OrdinalIgnoreCase))
                            renderChangelogEntries(reqMode, fetched, fetchErr);
                    }));
                }
                catch { }
            });
        };

        styleLogModeButtons(currentLogMode);
        onChangelogTabSelected = delegate { loadChangelog(currentLogMode, false); };
        btnLogDev.Click += delegate { loadChangelog("dev", false); };
        btnLogStable.Click += delegate { loadChangelog("stable", false); };
        btnLogRefresh.Click += delegate { loadChangelog(currentLogMode, true); };
        btnLogOpenGitHub.Click += delegate
        {
            string url = string.Equals(currentLogMode, "dev", StringComparison.OrdinalIgnoreCase) ? GitHubDevCommitsWebUrl : GitHubReleasesWebUrl;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        };

        applyGuiLanguage = delegate (string lang)
        {
            currentUiLang = ResolveGuiLanguage(lang);
            ApplyGuiLanguageToTree(win, currentUiLang);
            bool isDevNow = string.Equals(working.UpdateChannel, "dev", StringComparison.OrdinalIgnoreCase);
            txtChanBadge.Text = UiText(isDevNow ? "hdr_chan_dev" : "hdr_chan_stable", currentUiLang);
            win.Title = UiText("hdr_title", currentUiLang) + " — v" + ScriptVersion + " (" + working.UpdateChannel.ToUpperInvariant() + ")";
            refreshLiveStatus();
            loadSelectedMsgKey();
        };

        // --- Footer Events ---
        btnCancel.Click += delegate { win.Close(); };

        btnDefaults.Click += delegate
        {
            if (MessageBox.Show(win, UiText("msg_defaults_confirm", currentUiLang), UiText("msg_defaults_title", currentUiLang), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            working = NormalizeSettings(CounterSettings.CreateDefaults());
            bindToUi(working);
            applyGuiLanguage(working.Language);
            setStatus(UiText("status_defaults_loaded", currentUiLang), brush(245, 158, 11));
        };

        saveGuiSettingsSilent = delegate
        {
            if (cmbDefaultAction.SelectedItem != null)
                working.DefaultAction = NormalizeDefaultAction(cmbDefaultAction.SelectedItem.ToString());

            if (int.TryParse(txtDeleteConfirmSec.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int delSec))
                working.DeleteConfirmSeconds = ClampInt(delSec, 5, 300);

            working.AllowNegative = chkAllowNegative.IsChecked == true;
            working.BroadcastWebSocketEvents = chkBroadcastWs.IsChecked == true;

            working.PlusMinRights = NormalizeRight(cmbRightPlus.SelectedItem != null ? cmbRightPlus.SelectedItem.ToString() : "Moderator");
            working.MinusMinRights = NormalizeRight(cmbRightMinus.SelectedItem != null ? cmbRightMinus.SelectedItem.ToString() : "Moderator");
            working.SetMinRights = NormalizeRight(cmbRightSet.SelectedItem != null ? cmbRightSet.SelectedItem.ToString() : "Moderator");
            working.CreateMinRights = NormalizeRight(cmbRightCreate.SelectedItem != null ? cmbRightCreate.SelectedItem.ToString() : "Moderator");
            working.DeleteMinRights = NormalizeRight(cmbRightDelete.SelectedItem != null ? cmbRightDelete.SelectedItem.ToString() : "Moderator");
            working.ShowMinRights = NormalizeRight(cmbRightShow.SelectedItem != null ? cmbRightShow.SelectedItem.ToString() : "Moderator");
            working.HideMinRights = NormalizeRight(cmbRightHide.SelectedItem != null ? cmbRightHide.SelectedItem.ToString() : "Moderator");

            working.Language = cmbLang.SelectedItem != null ? NormalizeLanguage(cmbLang.SelectedItem.ToString()) : DetectSystemLanguage();
            working.UpdateChannel = rbChanDev.IsChecked == true ? "dev" : "stable";
            working.CheckForUpdates = chkAutoUpd.IsChecked == true;
            working.UpdateNotifyChat = chkNotifyChat.IsChecked == true;
            working.DebugMode = chkDebug.IsChecked == true;

            SaveSettings(working);
        };

        btnSave.Click += delegate
        {
            if (cmbDefaultAction.SelectedItem != null)
                working.DefaultAction = NormalizeDefaultAction(cmbDefaultAction.SelectedItem.ToString());

            if (int.TryParse(txtDeleteConfirmSec.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int delSec))
                working.DeleteConfirmSeconds = ClampInt(delSec, 5, 300);

            working.AllowNegative = chkAllowNegative.IsChecked == true;
            working.BroadcastWebSocketEvents = chkBroadcastWs.IsChecked == true;

            working.PlusMinRights = NormalizeRight(cmbRightPlus.SelectedItem != null ? cmbRightPlus.SelectedItem.ToString() : "Moderator");
            working.MinusMinRights = NormalizeRight(cmbRightMinus.SelectedItem != null ? cmbRightMinus.SelectedItem.ToString() : "Moderator");
            working.SetMinRights = NormalizeRight(cmbRightSet.SelectedItem != null ? cmbRightSet.SelectedItem.ToString() : "Moderator");
            working.CreateMinRights = NormalizeRight(cmbRightCreate.SelectedItem != null ? cmbRightCreate.SelectedItem.ToString() : "Moderator");
            working.DeleteMinRights = NormalizeRight(cmbRightDelete.SelectedItem != null ? cmbRightDelete.SelectedItem.ToString() : "Moderator");
            working.ShowMinRights = NormalizeRight(cmbRightShow.SelectedItem != null ? cmbRightShow.SelectedItem.ToString() : "Moderator");
            working.HideMinRights = NormalizeRight(cmbRightHide.SelectedItem != null ? cmbRightHide.SelectedItem.ToString() : "Moderator");

            working.Language = cmbLang.SelectedItem != null ? NormalizeLanguage(cmbLang.SelectedItem.ToString()) : DetectSystemLanguage();
            working.UpdateChannel = rbChanDev.IsChecked == true ? "dev" : "stable";
            working.CheckForUpdates = chkAutoUpd.IsChecked == true;
            working.UpdateNotifyChat = chkNotifyChat.IsChecked == true;
            working.DebugMode = chkDebug.IsChecked == true;

            if (SaveSettings(working))
            {
                applyChanBadge(working.UpdateChannel);
                applyGuiLanguage(working.Language);
                txtUpdBannerVer.Text = $"v{ScriptVersion} ({working.UpdateChannel.ToUpperInvariant()})";
                setStatus(UiTextFmt("status_saved", currentUiLang, DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), brush(34, 197, 94));
            }
            else
            {
                MessageBox.Show(win, UiText("msg_save_err", currentUiLang), UiText("msg_save_err_title", currentUiLang), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        applyGuiLanguage(working.Language);
        return win;
    }

    private string ResolveInstalledDevShaWithFolderFallback(string rawSha)
    {
        string s = (rawSha ?? "").Trim().ToLowerInvariant();
        if (s.StartsWith("dev-", StringComparison.Ordinal)) s = s.Substring(4).Trim();
        if (string.IsNullOrEmpty(s))
        {
            try
            {
                string updDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugins", GitHubRepoName, "updates");
                if (Directory.Exists(updDir))
                {
                    string latestDir = null;
                    DateTime latestWt = DateTime.MinValue;
                    string[] dirs = Directory.GetDirectories(updDir, "dev-*");
                    for (int di = 0; di < dirs.Length; di++)
                    {
                        DateTime wt = Directory.GetLastWriteTimeUtc(dirs[di]);
                        if (wt > latestWt) { latestWt = wt; latestDir = Path.GetFileName(dirs[di]); }
                    }
                    if (!string.IsNullOrEmpty(latestDir) && latestDir.Length > 4)
                        s = latestDir.Substring(4).Trim().ToLowerInvariant();
                }
            }
            catch { }
        }
        return s.Length > 7 ? s.Substring(0, 7) : s;
    }

    // -------------------------------------------------------------------------
    // Responsives Masonry-Kachel-Panel (3 -> 2 -> 1 Spalte, 100% Height)
    // -------------------------------------------------------------------------
    private sealed class MasonryPanel : Panel
    {
        public double MinColumnWidth { get; set; }
        public int MaxColumns { get; set; }
        public double Spacing { get; set; }

        public MasonryPanel()
        {
            MinColumnWidth = 340.0;
            MaxColumns = 3;
            Spacing = 14.0;
        }

        private int GetColumnCount(double availableWidth, int visibleCount)
        {
            int maxAllowed = MaxColumns < 1 ? 1 : MaxColumns;
            if (visibleCount > 0 && visibleCount < maxAllowed)
                maxAllowed = visibleCount;
            if (double.IsInfinity(availableWidth) || double.IsNaN(availableWidth) || availableWidth <= 0)
                return maxAllowed;
            double step = (MinColumnWidth > 1.0 ? MinColumnWidth : 340.0) + Spacing;
            int cols = (int)Math.Floor((availableWidth + Spacing) / step);
            if (cols < 1) cols = 1;
            if (cols > maxAllowed) cols = maxAllowed;
            return cols;
        }

        private static int FindShortestColumn(double[] heights)
        {
            int best = 0;
            double bestVal = heights[0];
            for (int i = 1; i < heights.Length; i++)
            {
                if (heights[i] < bestVal) { bestVal = heights[i]; best = i; }
            }
            return best;
        }

        private static double FindMaxHeight(double[] heights)
        {
            double maxVal = 0.0;
            for (int i = 0; i < heights.Length; i++)
                if (heights[i] > maxVal) maxVal = heights[i];
            return maxVal;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(availableSize.Width, visibleCount);
            bool infW = double.IsInfinity(availableSize.Width) || double.IsNaN(availableSize.Width);
            double colWidth = infW ? MinColumnWidth : Math.Floor((availableSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                child.Measure(new Size(colWidth, double.PositiveInfinity));
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
            }

            double totalW = infW ? cols * colWidth + Spacing * (cols - 1) : availableSize.Width;
            return new Size(totalW, FindMaxHeight(colHeights));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(finalSize.Width, visibleCount);
            double colWidth = Math.Floor((finalSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            var colItems = new List<UIElement>[cols];
            for (int c = 0; c < cols; c++) colItems[c] = new List<UIElement>();

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
                colItems[shortest].Add(child);
            }

            double maxColHeight = FindMaxHeight(colHeights);
            double targetHeight = maxColHeight;
            if (!double.IsInfinity(finalSize.Height) && !double.IsNaN(finalSize.Height) && finalSize.Height > targetHeight)
                targetHeight = finalSize.Height;

            for (int c = 0; c < cols; c++)
            {
                List<UIElement> list = colItems[c];
                if (list.Count == 0) continue;
                double x = c * (colWidth + Spacing);
                double y = 0.0;
                double extra = targetHeight - colHeights[c];
                if (extra < 0.0) extra = 0.0;

                for (int k = 0; k < list.Count; k++)
                {
                    UIElement child = list[k];
                    double h = child.DesiredSize.Height;
                    if (k == list.Count - 1) h += extra;
                    child.Arrange(new Rect(x, y, colWidth, h));
                    y += h + Spacing;
                }
            }

            return new Size(finalSize.Width, targetHeight);
        }
    }

    private static MasonryPanel ConvertContainerToMasonry(FrameworkElement container, double minColumnWidth = 340.0, int maxColumns = 3, double spacing = 14.0)
    {
        if (container == null) return null;
        Panel sourcePanel = container as Panel;
        ScrollViewer targetSv = container as ScrollViewer;
        if (targetSv != null)
            sourcePanel = targetSv.Content as Panel;
        if (sourcePanel == null) return null;

        var rawItems = new List<UIElement>();
        for (int i = 0; i < sourcePanel.Children.Count; i++)
            rawItems.Add(sourcePanel.Children[i]);
        sourcePanel.Children.Clear();

        var cards = new List<UIElement>();
        for (int i = 0; i < rawItems.Count; i++)
        {
            StackPanel sp = rawItems[i] as StackPanel;
            if (sp != null && sp.Children.Count > 0)
            {
                bool allBorders = true;
                for (int j = 0; j < sp.Children.Count; j++)
                    if (!(sp.Children[j] is Border)) { allBorders = false; break; }
                if (allBorders)
                {
                    var sub = new List<UIElement>();
                    for (int j = 0; j < sp.Children.Count; j++) sub.Add(sp.Children[j]);
                    sp.Children.Clear();
                    cards.AddRange(sub);
                    continue;
                }
            }
            cards.Add(rawItems[i]);
        }

        var masonry = new MasonryPanel
        {
            MinColumnWidth = minColumnWidth,
            MaxColumns = maxColumns,
            Spacing = spacing,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 0, 4, 8)
        };

        for (int i = 0; i < cards.Count; i++)
        {
            FrameworkElement fe = cards[i] as FrameworkElement;
            if (fe != null)
            {
                fe.Width = double.NaN;
                fe.VerticalAlignment = VerticalAlignment.Stretch;
                fe.Margin = new Thickness(0);
            }
            masonry.Children.Add(cards[i]);
        }

        if (targetSv != null)
        {
            targetSv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            targetSv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            targetSv.Content = masonry;
            return masonry;
        }

        Grid hostGrid = container as Grid;
        if (hostGrid != null)
        {
            hostGrid.ColumnDefinitions.Clear();
            hostGrid.RowDefinitions.Clear();
            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = masonry
            };
            hostGrid.Children.Add(sv);
        }
        return masonry;
    }
}
