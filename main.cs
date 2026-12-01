// =============================================================================
// Streamer.bot Counter System (sbot_counter) - Core Engine
// Version: 1.0.2
// Author: NEoShadow02
// Repository: https://github.com/neoshadow02/sbot_counter
// Compatible with: C# 7.3 / .NET Framework 4.8 (Streamer.bot v0.2.4+ / v1.0+)
// Required References:
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll
//   - C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll
//   - .\Newtonsoft.Json.dll
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    private const string ScriptVersion = "1.0.2";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_counter";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";

    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginUpdatesVersionFolderName = "version";
    private const string PluginDataFolderName = "data";
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_COUNTER_GITHUB_TOKEN";

    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 3000;
    private const int UpdateDownloadTimeoutMs = 10000;
    private const int DefaultDeleteConfirmSeconds = 60;
    private const int MaxChatMessageLength = 490;
    private const int MaxCounterNameLength = 48;
    private const int MaxCategoryLength = 64;
    private const int MaxReleaseJsonBytes = 512 * 1024;             // 512 KB
    private const int MaxImportDownloadBytes = 2 * 1024 * 1024;     // 2 MB
    private const int MaxImportDecompressedBytes = 4 * 1024 * 1024; // 4 MB (zip-bomb protection)

    // Reserved exclusively for Counter JSON persisted globals (read by overlays such as sbot_overlay_zelda)
    private const string CounterDataPrefix = "COUNTER_";

    // Reserved for internal settings, i18n, and updater globals (never collides with COUNTER_* overlay JSONs)
    private const string GlobalPrefix = "SBOT_COUNTER_";
    private const string VarLanguage = GlobalPrefix + "counterLanguage";
    private const string VarCheckForUpdates = GlobalPrefix + "counterCheckForUpdates";
    private const string VarUpdateNotifyChat = GlobalPrefix + "counterUpdateNotifyChat";
    private const string VarAllowNegative = GlobalPrefix + "counterAllowNegative";
    private const string VarDeleteConfirmSeconds = GlobalPrefix + "counterDeleteConfirmSeconds";
    private const string VarScriptVersion = GlobalPrefix + "script_version";
    private const string VarLatestVersion = GlobalPrefix + "latest_version";
    private const string VarUpdateAvailable = GlobalPrefix + "update_available";
    private const string VarLastUpdateCheckIso = GlobalPrefix + "last_update_check_iso";
    private const string VarLastManualUpdateIso = GlobalPrefix + "last_manual_update_iso";

    private static readonly object StateLock = new object();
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

    private static readonly string[] CustomMessageKeys = new string[]
    {
        "counterMsgStatus",
        "counterMsgUpdated",
        "counterMsgVisibilityChanged",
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
    // MAIN ENTRY POINT: Counter Command Execution
    // Returns true on 'status' and '+/-/=' so downstream sub-actions (sound/OBS) run.
    // Returns false on 'create', 'delete', 'show', 'hide', denied, or error.
    // =========================================================================
    public bool Execute()
    {
        try
        {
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
                CPH.LogWarn("[Counter] Execute aborted: empty counter name (command/COUNTER_name missing).");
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

            lock (StateLock)
            {
                // 1. CREATE
                if (string.Equals(firstArg, "create", StringComparison.OrdinalIgnoreCase))
                {
                    return HandleCreate(counterName, parts, twitchCategory, lang);
                }

                // Resolve existing counter (Specific for current category first, then Global)
                string targetVarName = ResolveVarName(counterName, twitchCategory, out Dictionary<string, object> counter);
                if (counter == null || string.IsNullOrEmpty(targetVarName))
                {
                    SafeSendMessage(Msg("counterMsgNotFound", lang)
                        .Replace("%name%", counterName)
                        .Replace("%category%", twitchCategory));
                    return false;
                }

                // 2. STATUS
                if (string.Equals(firstArg, "status", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(firstArg))
                {
                    SetOutputArguments(counter);
                    int currentVal = GetCounterAmount(counter);
                    SafeSendMessage(Msg("counterMsgStatus", lang)
                        .Replace("%name%", GetCounterField(counter, "Name", counterName))
                        .Replace("%category%", GetCounterField(counter, "Category", "General"))
                        .Replace("%type%", GetCounterField(counter, "Type", "Global"))
                        .Replace("%amount%", currentVal.ToString(CultureInfo.InvariantCulture)));
                    return true;
                }

                // 3. DELETE (Two-step confirmation with expiry)
                if (string.Equals(firstArg, "delete", StringComparison.OrdinalIgnoreCase))
                {
                    return HandleDelete(targetVarName, counterName, counter, lang);
                }

                // 4. SHOW / HIDE
                if (string.Equals(firstArg, "show", StringComparison.OrdinalIgnoreCase))
                {
                    if (!CheckPermission("COUNTER_show_min_rights", "Moderator", lang)) return false;
                    SetVisibility(targetVarName, counterName, counter, true, lang);
                    SetOutputArguments(counter);
                    return false;
                }
                if (string.Equals(firstArg, "hide", StringComparison.OrdinalIgnoreCase))
                {
                    if (!CheckPermission("COUNTER_hide_min_rights", "Moderator", lang)) return false;
                    SetVisibility(targetVarName, counterName, counter, false, lang);
                    SetOutputArguments(counter);
                    return false;
                }

                // 5. MATH OPERATORS (+, -, =)
                if (firstArg == "+" || firstArg == "-" || firstArg == "=")
                {
                    return HandleMathOperator(targetVarName, counterName, counter, firstArg, parts, compactOperand, lang);
                }

                SafeSendMessage(Msg("counterMsgUnknownAction", lang)
                    .Replace("%name%", counterName)
                    .Replace("%action%", StripControlChars(firstArg)));
                return false;
            }
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Counter] Error in Execute: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(Msg("counterMsgError", GetStoredLanguageFast()));
            return false;
        }
    }

    private bool HandleCreate(string counterName, string[] parts, string twitchCategory, string lang)
    {
        if (!CheckPermission("COUNTER_create_min_rights", "Moderator", lang))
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

    private bool HandleDelete(string targetVarName, string counterName, Dictionary<string, object> counter, string lang)
    {
        if (!CheckPermission("COUNTER_delete_min_rights", "Moderator", lang))
            return false;

        int confirmWindowSec = GetConfigInt("counterDeleteConfirmSeconds", VarDeleteConfirmSeconds, DefaultDeleteConfirmSeconds, 5, 300);
        string pendingKey = "PENDING_DELETE_" + targetVarName;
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
        string lang)
    {
        string requiredRight = "Moderator";
        if (op == "+") requiredRight = GetArgOrDefault("COUNTER_plus_min_rights", "Moderator");
        else if (op == "-") requiredRight = GetArgOrDefault("COUNTER_minus_min_rights", "Moderator");
        else if (op == "=") requiredRight = GetArgOrDefault("COUNTER_set_min_rights", "Moderator");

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

        bool allowNegative = IsConfigBoolTrue("counterAllowNegative", VarAllowNegative, true);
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
            if (!string.IsNullOrEmpty(source) && source != "twitch")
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
            CPH.LogWarn($"[Counter] TwitchGetBroadcaster fallback failed: {SanitizeLogText(ex.Message)}");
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
    // UPDATE CHECKER & 1-CLICK DOWNLOADER (Broadcaster-Only)
    // =========================================================================

    // ENTRY POINT: Streamer.bot Started trigger (optional)
    public bool CheckForUpdate()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            if (!IsConfigBoolTrue("counterCheckForUpdates", VarCheckForUpdates, true))
                return true;

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Counter] Error in CheckForUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // ENTRY POINT: Manual Check (!counterUpdate - Broadcaster only)
    public bool CheckUpdateManual()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string rawInput = GetArgString("rawInput").ToLowerInvariant();
            string[] tokens = rawInput.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0 && (tokens[0] == "get" || tokens[0] == "getupdate" || tokens[0] == "download"))
            {
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport);
                HandleGetUpdateCommand(lang, forceDownload, fullImport);
                return true;
            }

            if (!HasBroadcasterPermission(out string userName))
            {
                SafeSendMessage(Msg("counterMsgUpdateDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (IsManualUpdateRateLimited())
            {
                CPH.LogInfo("[Counter] Manual update check throttled (cooldown active).");
                return true;
            }

            SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
            RunUpdateCheck(lang, isManualCommand: true);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Counter] Error in CheckUpdateManual: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // ENTRY POINT: 1-Click Download (!counterGetUpdate [force] [full] - Broadcaster only)
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport);
            HandleGetUpdateCommand(lang, forceDownload, fullImport);
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Counter] Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport)
    {
        forceDownload = false;
        fullImport = false;
        if (string.IsNullOrWhiteSpace(rawInput)) return;

        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
        }
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false)
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("counterMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        string cleanLatest = ScriptVersion;
        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn("[Counter] Update download aborted: could not query GitHub latest release.");
                SafeSendMessage(Msg("counterMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");

            cleanLatest = NormalizeVersionString(tagName);
            if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"[Counter] Update download aborted: invalid tag_name '{SanitizeLogText(tagName)}'.");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", ScriptVersion)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarScriptVersion, ScriptVersion);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
            SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

            if (!updateAvailable && !forceDownload)
            {
                SafeSendMessage(Msg("counterMsgUpdateUpToDate", lang)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%url%", releaseUrl));
                return;
            }

            // Default: download Safe Core-Update (update.sb) that preserves user Settings/Triggers.
            // Automatic fallback to full import.sb if release has no update.sb, or when 'full' is requested.
            string targetFileKind = fullImport ? "import" : "update";
            string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), targetFileKind + ".sb");
            string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);

            if (string.IsNullOrEmpty(importContent) && !fullImport)
            {
                CPH.LogInfo($"[Counter] No update.sb found for {SanitizeLogText(tagName)}, falling back to full import.sb.");
                targetFileKind = "import";
                rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), "import.sb");
                importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
            }

            if (string.IsNullOrEmpty(importContent))
            {
                CPH.LogError($"[Counter] Failed to download {targetFileKind}.sb from {SanitizeLogText(rawUrl)}");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            importContent = importContent.Trim();
            if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
            {
                CPH.LogError($"[Counter] Downloaded {targetFileKind}.sb failed integrity check: {SanitizeLogText(validationError)}");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            EnsurePluginDirectoryAndReadmeLink();

            string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
            string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(cleanLatest));
            string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? updatesBaseDir
                : updatesBaseDir + Path.DirectorySeparatorChar;
            if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError("[Counter] Update download aborted: resolved version directory escaped updates directory.");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            Directory.CreateDirectory(versionDir);
            string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

            string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? versionDir
                : versionDir + Path.DirectorySeparatorChar;
            if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError("[Counter] Update download aborted: resolved path escaped version directory.");
                SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            File.WriteAllText(filePath, importContent, Encoding.ASCII);

            bool copiedToClipboard = TryCopyToClipboard(importContent);
            CPH.LogInfo($"[Counter] Downloaded v{cleanLatest} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {copiedToClipboard}).");

            string templateKey = copiedToClipboard ? "counterMsgUpdateDownloadSuccess" : "counterMsgUpdateDownloadFileOnly";
            SafeSendMessage(Msg(templateKey, lang)
                .Replace("%latestVersion%", cleanLatest)
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%filePath%", FormatChatSafePath(filePath, false))
                .Replace("%url%", releaseUrl));
        }
        catch (Exception ex)
        {
            CPH.LogError($"[Counter] Update download error: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(Msg("counterMsgUpdateDownloadFailed", lang)
                .Replace("%latestVersion%", cleanLatest)
                .Replace("%currentVersion%", ScriptVersion));
        }
    }

    private void TryRunScheduledUpdateCheck(string lang)
    {
        try
        {
            if (!IsConfigBoolTrue("counterCheckForUpdates", VarCheckForUpdates, true))
                return;

            string rawLastCheck = GetGlobalStringRaw(VarLastUpdateCheckIso);
            if (TryParseIsoUtc(rawLastCheck, out DateTime lastCheckUtc))
            {
                if ((GetUtcNow() - lastCheckUtc).TotalHours < UpdateCheckIntervalHours)
                    return;
            }

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Counter] Scheduled update check skipped: {SanitizeLogText(ex.Message)}");
        }
    }

    private void RunUpdateCheck(string lang, bool isManualCommand)
    {
        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn($"[Counter] Update check failed (no response). Current: v{ScriptVersion}");
                if (isManualCommand)
                    SafeSendMessage(Msg("counterMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
            string cleanLatest = NormalizeVersionString(tagName);

            if (!IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"[Counter] Invalid tag_name '{SanitizeLogText(tagName)}'.");
                if (isManualCommand)
                    SafeSendMessage(Msg("counterMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

            if (updateAvailable)
            {
                CPH.LogWarn($"[Counter] Update available! Current: v{ScriptVersion} -> Latest: v{cleanLatest} | {releaseUrl}");
                if (isManualCommand || IsConfigBoolTrue("counterUpdateNotifyChat", VarUpdateNotifyChat, true))
                {
                    SafeSendMessage(Msg("counterMsgUpdateAvailable", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
            else
            {
                CPH.LogInfo($"[Counter] Up to date (v{ScriptVersion}, latest: v{cleanLatest}).");
                if (isManualCommand)
                {
                    SafeSendMessage(Msg("counterMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"[Counter] Update check failed: {SanitizeLogText(ex.Message)}");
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

    protected virtual string DownloadImportString(string rawUrl, int timeoutMs)
    {
        return HttpGetBounded(rawUrl, "raw.githubusercontent.com", "text/plain", timeoutMs, MaxImportDownloadBytes);
    }

    protected virtual string GetPluginRootDirectory()
    {
        return Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PluginsRootFolderName), GitHubRepoName);
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginUpdatesFolderName);
    }

    protected virtual string GetUpdateVersionDirectory(string cleanVersion)
    {
        return Path.Combine(Path.Combine(GetUpdateOutputDirectory(), PluginUpdatesVersionFolderName), cleanVersion);
    }

    protected virtual string GetDataDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginDataFolderName);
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
            CPH.LogWarn($"[Counter] Could not create plugin readme link: {SanitizeLogText(ex.Message)}");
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

    protected virtual string GetOptionalGitHubToken()
    {
        try
        {
            string dataDir = GetDataDirectory();
            if (!string.IsNullOrEmpty(dataDir))
            {
                string tokenPath = Path.Combine(dataDir, GitHubTokenFileName);
                if (File.Exists(tokenPath))
                {
                    string cleaned = StripControlChars(File.ReadAllText(tokenPath, Encoding.UTF8)).Trim();
                    if (!string.IsNullOrEmpty(cleaned)) return cleaned;
                }
            }
        }
        catch { }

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
            CPH.LogWarn($"[Counter] Clipboard copy failed: {SanitizeLogText(ex.Message)}");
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
            CPH.LogWarn($"[Counter] Could not query Twitch broadcaster game: {SanitizeLogText(ex.Message)}");
        }
        return "";
    }

    // =========================================================================
    // COUNTER STORAGE, CATEGORY & WEBSOCKET HELPERS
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
        if (counterData != null) return specificVarName;

        string globalVarName = CounterDataPrefix + counterName;
        counterData = GetCounter(globalVarName);
        if (counterData != null) return globalVarName;

        return null;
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
            CPH.LogWarn($"[Counter] Corrupted counter JSON for '{SanitizeLogText(varName)}': {SanitizeLogText(ex.Message)}");
            return null;
        }
    }

    private void SaveCounter(string varName, Dictionary<string, object> counter)
    {
        string json = JsonConvert.SerializeObject(counter);
        CPH.SetGlobalVar(varName, json, true);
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
            CPH.LogWarn($"[Counter] WebSocket broadcast skipped: {SanitizeLogText(ex.Message)}");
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
                CPH.LogError($"[Counter] Blocked unexpected URL/host: '{SanitizeLogText(url)}'");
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
                    CPH.LogError("[Counter] Blocked unexpected HTTP redirect target.");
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
            CPH.LogWarn($"[Counter] HTTP GET failed for '{expectedHost}': {SanitizeLogText(ex.Message)}");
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
                CPH.LogWarn($"[Counter] HINT: HTTP {code} from GitHub. If the repository '{GitHubRepoOwner}/{GitHubRepoName}' is PRIVATE, a GitHub token is required. " +
                    $"Create the file '{SanitizeLogText(tokenPath)}' (1 line: Fine-Grained PAT with 'Contents: Read-only' for this repo) " +
                    $"or set the environment variable '{GitHubTokenEnvVar}' and restart Streamer.bot.");
            }
            else
            {
                CPH.LogWarn($"[Counter] HINT: HTTP {code} from GitHub although a token was found. Check that the token is valid, not expired, and has 'Contents: Read-only' access to '{GitHubRepoOwner}/{GitHubRepoName}'.");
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
        return Version.TryParse(NormalizeVersionString(currentRaw), out Version cur) &&
               Version.TryParse(NormalizeVersionString(latestRaw), out Version lat) &&
               lat > cur;
    }

    private string FormatChatSafePath(string fullPath, bool isDirectory)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return isDirectory ? ".\\" : "";
        try
        {
            string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd('\\', '/');
            string baseDirRaw = AppDomain.CurrentDomain.BaseDirectory;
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

    private void SafeSendMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        string sanitized = StripControlChars(message).Trim();
        if (string.IsNullOrEmpty(sanitized)) return;
        if (sanitized.StartsWith("/", StringComparison.Ordinal) || sanitized.StartsWith(".", StringComparison.Ordinal))
            sanitized = "[Counter] " + sanitized;
        if (sanitized.Length > MaxChatMessageLength)
            sanitized = sanitized.Substring(0, MaxChatMessageLength);
        try { CPH.SendMessage(sanitized, true); }
        catch (Exception ex) { CPH.LogWarn($"[Counter] SendMessage failed: {SanitizeLogText(ex.Message)}"); }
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
        string globalVal = GetGlobalStringRaw(globalVarName);
        if (!string.IsNullOrEmpty(globalVal) && int.TryParse(globalVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedGlobal))
            return ClampInt(parsedGlobal, minValue, maxValue);

        return defaultValue;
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
        string globalLang = GetGlobalStringRaw(VarLanguage);
        return !string.IsNullOrEmpty(globalLang) ? NormalizeLanguage(globalLang) : "de";
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "de";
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
            default: return "de";
        }
    }

    private void SyncSettingsFromArgs(string lang)
    {
        string normalized = NormalizeLanguage(lang);
        SetVar(VarLanguage, normalized);

        // Persist config flags if provided via Settings - Config
        string chkUpd = GetArgString("counterCheckForUpdates");
        if (!string.IsNullOrEmpty(chkUpd))
            SetVar(VarCheckForUpdates, ParseBoolLoose(chkUpd, true) ? "true" : "false");

        string notifyChat = GetArgString("counterUpdateNotifyChat");
        if (!string.IsNullOrEmpty(notifyChat))
            SetVar(VarUpdateNotifyChat, ParseBoolLoose(notifyChat, true) ? "true" : "false");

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
            string savedVal = GetGlobalStringPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(savedVal))
                return savedVal;

            return GetBuiltInMessage(key, "de");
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
}
