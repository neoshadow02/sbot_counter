using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Xml;

public class MockTwitchUserInfo
{
    public string UserId { get; set; }
    public string UserLogin { get; set; }
    public string UserName { get; set; }
}

public class MockTwitchUserInfoEx : MockTwitchUserInfo
{
    public string Game { get; set; }
}

public class MockGlobalVariableValue
{
    public string VariableName { get; set; }
    public object Value { get; set; }
    public DateTime LastWrite { get; set; }
}

public class MockCPH
{
    public Dictionary<string, object> Args = new Dictionary<string, object>(StringComparer.Ordinal);
    public Dictionary<string, object> GlobalPersisted = new Dictionary<string, object>(StringComparer.Ordinal);
    public Dictionary<string, object> GlobalTemp = new Dictionary<string, object>(StringComparer.Ordinal);
    public List<string> SentMessages = new List<string>();
    public List<string> BroadcastJsons = new List<string>();
    public List<string> Logs = new List<string>();
    public MockTwitchUserInfo Broadcaster = new MockTwitchUserInfo
    {
        UserId = "999001",
        UserLogin = "neoshadow02",
        UserName = "NEoShadow02"
    };
    public MockTwitchUserInfoEx BroadcasterExtended = new MockTwitchUserInfoEx
    {
        UserId = "999001",
        UserLogin = "neoshadow02",
        UserName = "NEoShadow02",
        Game = "Valorant"
    };

    public bool TryGetArg(string key, out object value)
    {
        return Args.TryGetValue(key, out value);
    }

    public void SetArgument(string name, object value)
    {
        Args[name] = value;
    }

    public T GetGlobalVar<T>(string varName, bool persisted = true)
    {
        var store = persisted ? GlobalPersisted : GlobalTemp;
        if (store.TryGetValue(varName, out object val) && val != null)
        {
            if (val is T typed) return typed;
            return (T)Convert.ChangeType(val, typeof(T));
        }
        return default(T);
    }

    public List<MockGlobalVariableValue> GetGlobalVarValues(bool persisted = true)
    {
        var store = persisted ? GlobalPersisted : GlobalTemp;
        var list = new List<MockGlobalVariableValue>();
        foreach (var kv in store)
        {
            list.Add(new MockGlobalVariableValue
            {
                VariableName = kv.Key,
                Value = kv.Value,
                LastWrite = DateTime.UtcNow
            });
        }
        return list;
    }

    public void SetGlobalVar(string varName, object value, bool persisted = true)
    {
        var store = persisted ? GlobalPersisted : GlobalTemp;
        store[varName] = value;
    }

    public void UnsetGlobalVar(string varName, bool persisted = true)
    {
        var store = persisted ? GlobalPersisted : GlobalTemp;
        store.Remove(varName);
    }

    public void SendMessage(string message, bool bot = true)
    {
        SentMessages.Add(message);
    }

    public void WebsocketBroadcastJson(string json)
    {
        BroadcastJsons.Add(json);
    }

    public void LogInfo(string msg) { Logs.Add("INFO: " + msg); }
    public void LogWarn(string msg) { Logs.Add("WARN: " + msg); }
    public void LogError(string msg) { Logs.Add("ERROR: " + msg); }

    public MockTwitchUserInfo TwitchGetBroadcaster()
    {
        return Broadcaster;
    }

    public MockTwitchUserInfoEx TwitchGetExtendedUserInfoById(string userId)
    {
        if (BroadcasterExtended != null && string.Equals(BroadcasterExtended.UserId, userId, StringComparison.OrdinalIgnoreCase))
            return BroadcasterExtended;
        return null;
    }
}

public class MockCPHBase
{
    public MockCPH CPH = new MockCPH();
}

public class TestableCounter : CPHInline
{
    public DateTime FakeNow = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
    public Func<string, int, string> FakeFetchRelease;
    public Func<string, int, string> FakeFetchChangelog;
    public Func<string, int, string> FakeDownloadImport;
    public Func<string, string, bool> OnCreateReadmeShortcut;
    public string FakePluginRootDir;
    public bool FakeClipboardSuccess = true;
    public string LastClipboardText;

    protected override DateTime GetUtcNow() { return FakeNow; }

    protected override string FetchLatestReleaseJson(string apiUrl, int timeoutMs)
    {
        return FakeFetchRelease != null ? FakeFetchRelease(apiUrl, timeoutMs) : null;
    }

    protected override string FetchChangelogJson(string apiUrl, int timeoutMs)
    {
        return FakeFetchChangelog != null ? FakeFetchChangelog(apiUrl, timeoutMs) : null;
    }

    private string _lastMockPayload;

    protected override string DownloadImportString(string rawUrl, int timeoutMs)
    {
        if (rawUrl != null && rawUrl.EndsWith("/SHA256SUMS", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(_lastMockPayload))
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    string h = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(_lastMockPayload))).Replace("-", "").ToLowerInvariant();
                    return h + "  import.sb\n" + h + "  update.sb\n";
                }
            }
            return null;
        }
        string res = FakeDownloadImport != null ? FakeDownloadImport(rawUrl, timeoutMs) : null;
        if (!string.IsNullOrEmpty(res)) _lastMockPayload = res;
        return res;
    }

    protected override string GetPluginRootDirectory()
    {
        return FakePluginRootDir ?? base.GetPluginRootDirectory();
    }

    protected override bool TryCreatePluginReadmeShortcut(string pluginRoot, string repoUrl)
    {
        return OnCreateReadmeShortcut != null ? OnCreateReadmeShortcut(pluginRoot, repoUrl) : false;
    }

    protected override bool TryCopyToClipboard(string text)
    {
        LastClipboardText = text;
        return FakeClipboardSuccess;
    }

    public string MockOsCulture = "de-DE";
    protected override string GetOsCultureName() { return MockOsCulture; }
    public string TestDetectSystemLanguage() { return DetectSystemLanguage(); }
    public string TestResolveGuiLanguage(string lang) { return ResolveGuiLanguage(lang); }
    public string TestUiText(string key, string lang) { return UiText(key, lang); }

    public string CallGetDataDirectory() { return GetDataDirectory(); }
    public string CallGetOptionalGitHubToken() { return GetOptionalGitHubToken(); }
    public string CallGetSettingsFilePath() { return GetSettingsFilePath(); }
    public string CallGetSettingsBackupsDirectory() { return GetSettingsBackupsDirectory(); }
    public string CallGetUpdateVersionDirectory(string folderName) { return GetUpdateVersionDirectory(folderName); }
    public CounterSettings CallLoadSettings(bool forceReload = false) { return LoadSettings(forceReload); }
    public bool CallSaveSettings(CounterSettings s) { return SaveSettings(s); }
    public bool CallHasLegacySettings() { return HasLegacySettings(); }
    public string CallBuildSettingsXaml() { return BuildSettingsXaml(); }
    public int CallDiscoverAndSyncKnownCounters() { return DiscoverAndSyncKnownCounters(); }
    public List<string> CallGetKnownCounterVarNames() { return GetKnownCounterVarNames(); }
}

public static class Program
{
    private static int _passed = 0;
    private static int _failed = 0;
    private static int _botSeq = 0;
    private static string _suiteTempDir;

    private static void Assert(bool condition, string message)
    {
        if (condition)
        {
            _passed++;
        }
        else
        {
            _failed++;
            Console.WriteLine("FAIL: " + message);
        }
    }

    private static TestableCounter NewBot()
    {
        _botSeq++;
        var bot = new TestableCounter
        {
            FakePluginRootDir = Path.Combine(Path.Combine(_suiteTempDir, "bot_" + _botSeq), "sbot_counter")
        };
        // Pre-seed last_update_check_iso so scheduled 24h update check doesn't fire unexpectedly during counter tests
        bot.CPH.SetGlobalVar("sbot_counter_last_update_check_iso", bot.FakeNow.ToString("o"), true);
        return bot;
    }

    private static string LocateRepoRoot()
    {
        string[] starts = new string[]
        {
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        };
        for (int s = 0; s < starts.Length; s++)
        {
            string dir = starts[s];
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "import.sb")) &&
                    File.Exists(Path.Combine(dir, "update.sb")) &&
                    File.Exists(Path.Combine(dir, "main.cs")))
                {
                    return dir;
                }
                dir = Path.GetDirectoryName(dir);
            }
        }
        throw new FileNotFoundException("Could not locate sbot_counter repository root containing import.sb and update.sb.");
    }

    private static void SetTwitchBroadcasterWithoutFlag(MockCPH cph)
    {
        // Real Streamer.bot Twitch 'Command Triggered' event: NO isBroadcaster arg!
        cph.Args["userId"] = "999001";
        cph.Args["userName"] = "neoshadow02";
        cph.Args["user"] = "NEoShadow02";
        cph.Args["role"] = "4";
        cph.Args["broadcastUserId"] = "999001";
        cph.Args["broadcastUserName"] = "neoshadow02";
        cph.Args["commandSource"] = "twitch";
    }

    private static void SetMod(MockCPH cph)
    {
        cph.Args["userId"] = "222001";
        cph.Args["userName"] = "moduser";
        cph.Args["user"] = "ModUser";
        cph.Args["role"] = "3";
        cph.Args["isMod"] = true;
        cph.Args["broadcastUserId"] = "999001";
        cph.Args["commandSource"] = "twitch";
    }

    private static void SetViewer(MockCPH cph)
    {
        cph.Args["userId"] = "111001";
        cph.Args["userName"] = "viewer1";
        cph.Args["user"] = "Viewer1";
        cph.Args["role"] = "1";
        cph.Args["broadcastUserId"] = "999001";
        cph.Args["commandSource"] = "twitch";
    }

    public static int Main()
    {
        _suiteTempDir = Path.Combine(Path.GetTempPath(), "sbot_counter_suite_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_suiteTempDir);

        try
        {
            string repoRoot = LocateRepoRoot();
            string importSb = File.ReadAllText(Path.Combine(repoRoot, "import.sb"), Encoding.ASCII).Trim();
            string updateSb = File.ReadAllText(Path.Combine(repoRoot, "update.sb"), Encoding.ASCII).Trim();
            string mainCsText = File.ReadAllText(Path.Combine(repoRoot, "main.cs"), Encoding.UTF8);

            TestCounterLifecycle();
            TestGlobalVsSpecificAndMultiWordCategory();
            TestCompactMathNegativeGuardAndOverflow();
            TestDeleteConfirmationAndExpiry();
            TestPermissionsAndBroadcasterDetection();
            TestAllEightLanguagesAndCustom();
            TestUpdateCheckerBroadcasterOnlyAndCooldown();
            TestUpdateDownloaderDualPackageAndSecurity(importSb, updateSb);
            TestPrivateRepoTokenFile();
            TestCounterPrefixIsolationForOverlays();
            TestSettingsJsonAtomicPersistenceAndBackupRotation();
            TestLegacyMigrationAndHasLegacySettings();
            TestDualChannelUpdaterDevUpgradeAndRollback(importSb, updateSb);
            TestCounterRegistryAndXamlValidation(mainCsText);
            TestAutoDiscoverCountersFromGlobals();
            TestVisibilityTargetingCategoryGlobalAndAll();
            TestOsLanguageDetectionAndGuiI18n();

            Console.WriteLine($"Tests completed: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }
        finally
        {
            try
            {
                if (Directory.Exists(_suiteTempDir))
                    Directory.Delete(_suiteTempDir, true);
            }
            catch { }
        }
    }

    private static void TestCounterLifecycle()
    {
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!fail";
        bot.CPH.Args["rawInput"] = "create";

        bool rCreate = bot.Execute();
        Assert(!rCreate, "create should return false to stop downstream sub-actions");
        Assert(bot.CPH.SentMessages[0].Contains("erstellt") && bot.CPH.SentMessages[0].Contains("Valorant"), "create message should mention Valorant");
        Assert(bot.CPH.BroadcastJsons.Count == 1 && bot.CPH.BroadcastJsons[0].Contains("\"action\":\"create\""), "create should broadcast WebSocket event");

        // Duplicate create
        bot.CPH.SentMessages.Clear();
        bool rDup = bot.Execute();
        Assert(!rDup && bot.CPH.SentMessages[0].Contains("existiert bereits"), "duplicate create rejected");

        // Increment +
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "+";
        bool rPlus = bot.Execute();
        Assert(rPlus, "+ should return true for downstream sub-actions");
        Assert((int)bot.CPH.Args["COUNTER_Amount"] == 1, "COUNTER_Amount should be 1");
        Assert(bot.CPH.SentMessages[0].Contains("0 ➔ 1"), "increment message should show 0 -> 1");

        // Increment + 5
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "+ 5";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 6, "+ 5 should reach 6");

        // Decrement - 2
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "- 2";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 4, "- 2 should reach 4");

        // Set = 42
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "= 42";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 42, "= 42 should set 42");

        // Status
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "";
        bool rStatus = bot.Execute();
        Assert(rStatus, "status should return true");
        Assert(bot.CPH.SentMessages[0].Contains("42"), "status should show 42");

        // Hide / Show
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "hide";
        Assert(!bot.Execute(), "hide returns false");
        Assert((bool)bot.CPH.Args["COUNTER_Visible"] == false, "COUNTER_Visible should be false");
        Assert(bot.CPH.SentMessages[0].Contains("ausgeblendet"), "hide message in DE");

        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "show";
        Assert(!bot.Execute(), "show returns false");
        Assert((bool)bot.CPH.Args["COUNTER_Visible"] == true, "COUNTER_Visible should be true");
    }

    private static void TestGlobalVsSpecificAndMultiWordCategory()
    {
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!aces";
        bot.CPH.Args["rawInput"] = "create League of Legends";

        bot.Execute();
        Assert((string)bot.CPH.Args["COUNTER_Type"] == "Specific", "multi-word category should be Specific");
        Assert((string)bot.CPH.Args["COUNTER_Category"] == "League of Legends", "multi-word category preserved");

        // Explicit global counter even while streaming Valorant
        bot.CPH.Args["command"] = "!prost";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();
        Assert((string)bot.CPH.Args["COUNTER_Type"] == "Global", "create global should create Global type");
        Assert((string)bot.CPH.Args["COUNTER_Category"] == "General", "global category should be General");
    }

    private static void TestCompactMathNegativeGuardAndOverflow()
    {
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!deaths";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();

        // Compact +5
        bot.CPH.Args["rawInput"] = "+5";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 5, "compact +5 works");

        // Compact -2
        bot.CPH.Args["rawInput"] = "-2";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 3, "compact -2 works");

        // Compact =10
        bot.CPH.Args["rawInput"] = "=10";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == 10, "compact =10 works");

        // Negative guard enabled
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["counterAllowNegative"] = "false";
        bot.CPH.Args["rawInput"] = "- 20";
        Assert(!bot.Execute(), "negative blocked when counterAllowNegative=false");
        Assert(bot.CPH.SentMessages[0].Contains("negativ"), "negative error message shown");

        // Overflow clamp
        bot.CPH.Args["rawInput"] = "= 2147483640";
        Assert(bot.Execute(), "set near int.MaxValue works");
        bot.CPH.Args["rawInput"] = "+ 100";
        Assert(bot.Execute() && (int)bot.CPH.Args["COUNTER_Amount"] == int.MaxValue, "overflow clamped safely to int.MaxValue");
    }

    private static void TestDeleteConfirmationAndExpiry()
    {
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!tmp";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();

        // First delete asks confirmation
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "delete";
        bot.Execute();
        Assert(bot.CPH.SentMessages[0].Contains("BIST DU SICHER"), "first delete asks confirmation");

        // Advance time beyond 60s -> expired, asks again!
        bot.FakeNow = bot.FakeNow.AddSeconds(120);
        bot.CPH.SentMessages.Clear();
        bot.Execute();
        Assert(bot.CPH.SentMessages[0].Contains("BIST DU SICHER"), "expired confirmation asks again");

        // Within 10s -> actually deletes!
        bot.FakeNow = bot.FakeNow.AddSeconds(10);
        bot.CPH.SentMessages.Clear();
        bot.Execute();
        Assert(bot.CPH.SentMessages[0].Contains("gelöscht"), "second delete within window deletes counter");

        // Verify counter is gone
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "status";
        Assert(!bot.Execute() && bot.CPH.SentMessages[0].Contains("existiert"), "deleted counter no longer exists");
    }

    private static void TestPermissionsAndBroadcasterDetection()
    {
        // Viewer denied on create
        var bot = NewBot();
        SetViewer(bot.CPH);
        bot.CPH.Args["command"] = "!fail";
        bot.CPH.Args["rawInput"] = "create global";
        Assert(!bot.Execute() && bot.CPH.SentMessages[0].Contains("keine Berechtigung"), "viewer denied create");

        // Real Twitch Broadcaster WITHOUT isBroadcaster flag (via broadcastUserId)
        var botBc = NewBot();
        botBc.CPH.Args["userId"] = "999001";
        botBc.CPH.Args["userName"] = "neoshadow02";
        botBc.CPH.Args["user"] = "NEoShadow02";
        botBc.CPH.Args["broadcastUserId"] = "999001";
        botBc.CPH.Args["command"] = "!fail";
        botBc.CPH.Args["COUNTER_create_min_rights"] = "Broadcaster";
        botBc.CPH.Args["rawInput"] = "create global";
        botBc.Execute();
        Assert(botBc.CPH.SentMessages[0].Contains("erstellt"), "real Twitch broadcaster recognized via broadcastUserId without isBroadcaster");

        // TwitchGetBroadcaster() fallback (no role, no broadcastUserId)
        var botFallback = NewBot();
        botFallback.CPH.Args["userId"] = "999001";
        botFallback.CPH.Args["user"] = "NEoShadow02";
        botFallback.CPH.Args["commandSource"] = "twitch";
        botFallback.CPH.Args["command"] = "!fail";
        botFallback.CPH.Args["COUNTER_create_min_rights"] = "Broadcaster";
        botFallback.CPH.Args["rawInput"] = "create global";
        botFallback.Execute();
        Assert(botFallback.CPH.SentMessages[0].Contains("erstellt"), "broadcaster recognized via TwitchGetBroadcaster() fallback");

        // Shared Chat Guest Broadcaster MUST be rejected!
        var botGuest = NewBot();
        SetTwitchBroadcasterWithoutFlag(botGuest.CPH);
        botGuest.CPH.Args["isFromSharedChatGuest"] = true;
        botGuest.CPH.Args["command"] = "!fail";
        botGuest.CPH.Args["COUNTER_create_min_rights"] = "Broadcaster";
        botGuest.CPH.Args["rawInput"] = "create global";
        botGuest.Execute();
        Assert(botGuest.CPH.SentMessages[0].Contains("keine Berechtigung"), "shared chat guest broadcaster MUST be rejected");
    }

    private static void TestAllEightLanguagesAndCustom()
    {
        string[] langs = new string[] { "de", "en", "es", "fr", "pt-br", "tr", "nl", "pl" };
        for (int i = 0; i < langs.Length; i++)
        {
            var bot = NewBot();
            SetViewer(bot.CPH);
            bot.CPH.Args["counterLanguage"] = langs[i];
            bot.CPH.Args["command"] = "!fail";
            bot.CPH.Args["rawInput"] = "create global";
            bot.Execute();
            Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("Viewer1"),
                "Language " + langs[i] + " produced localized denied message");
        }

        // Custom mode
        var customBot = NewBot();
        SetMod(customBot.CPH);
        customBot.CPH.Args["counterLanguage"] = "custom";
        customBot.CPH.Args["counterMsgCreated"] = "CUSTOM_OK:%name%:%category%";
        customBot.CPH.Args["command"] = "!wow";
        customBot.CPH.Args["rawInput"] = "create global";
        customBot.Execute();
        Assert(customBot.CPH.SentMessages[0] == "CUSTOM_OK:wow:General", "custom language template works");
    }

    private static void TestUpdateCheckerBroadcasterOnlyAndCooldown()
    {
        string releaseJson = "{\"tag_name\":\"v2.1.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v2.1.0\"}";

        // 1. Viewer rejected on !counterUpdate
        var botV = NewBot();
        SetViewer(botV.CPH);
        botV.CPH.Args["rawInput"] = "stable";
        botV.FakeFetchRelease = (u, t) => releaseJson;
        botV.CheckUpdateManual();
        Assert(botV.CPH.SentMessages[0].Contains("nur der Broadcaster"), "viewer denied !counterUpdate");

        // 2. Moderator ALSO rejected on !counterUpdate (strictly Broadcaster-only!)
        var botM = NewBot();
        SetMod(botM.CPH);
        botM.CPH.Args["rawInput"] = "stable";
        botM.FakeFetchRelease = (u, t) => releaseJson;
        botM.CheckUpdateManual();
        Assert(botM.CPH.SentMessages[0].Contains("nur der Broadcaster"), "moderator denied !counterUpdate");

        // 3. Shared chat guest broadcaster rejected
        var botG = NewBot();
        SetTwitchBroadcasterWithoutFlag(botG.CPH);
        botG.CPH.Args["isFromSharedChatGuest"] = true;
        botG.CPH.Args["rawInput"] = "stable";
        botG.FakeFetchRelease = (u, t) => releaseJson;
        botG.CheckUpdateManual();
        Assert(botG.CPH.SentMessages[0].Contains("nur der Broadcaster"), "shared chat guest denied !counterUpdate");

        // 4. Real Twitch Broadcaster (without isBroadcaster) allowed + cooldown works
        var botB = NewBot();
        SetTwitchBroadcasterWithoutFlag(botB.CPH);
        botB.CPH.Args["rawInput"] = "stable";
        int fetchCalls = 0;
        botB.FakeFetchRelease = (u, t) => { fetchCalls++; return releaseJson; };
        botB.CheckUpdateManual();
        Assert(fetchCalls == 1 && botB.CPH.SentMessages[0].Contains("v2.1.0"), "broadcaster gets update available message (v2.1.0)");

        // Immediate second call throttled by 15s cooldown
        botB.CheckUpdateManual();
        Assert(fetchCalls == 1, "manual update cooldown throttles rapid repeat");

        // Phishing URL rejected and replaced by GitHubReleasesFallbackUrl
        var botPhish = NewBot();
        SetTwitchBroadcasterWithoutFlag(botPhish.CPH);
        botPhish.CPH.Args["rawInput"] = "stable";
        botPhish.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v2.1.0\",\"html_url\":\"https://evil.example.com/phish\"}";
        botPhish.CheckUpdateManual();
        Assert(botPhish.CPH.SentMessages[0].Contains("https://github.com/neoshadow02/sbot_counter/releases/latest"),
            "phishing html_url replaced with safe fallback URL");
    }

    private static void TestUpdateDownloaderDualPackageAndSecurity(string importSb, string updateSb)
    {
        string tempDir = Path.Combine(_suiteTempDir, "dl_test_" + Guid.NewGuid().ToString("N"));
        string pluginRoot = Path.Combine(Path.Combine(tempDir, "plugins"), "sbot_counter");
        try
        {
            string releaseJson = "{\"tag_name\":\"v2.1.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v2.1.0\"}";

            // Moderator denied on !counterGetUpdate
            var botMod = NewBot();
            SetMod(botMod.CPH);
            botMod.FakePluginRootDir = pluginRoot;
            botMod.DownloadUpdate();
            Assert(botMod.CPH.SentMessages[0].Contains("nur der Broadcaster"), "moderator denied !counterGetUpdate");

            // Default stable download -> flat plugins\sbot_counter\updates\2.1.0\update.sb + readme.url fallback
            var botUpd = NewBot();
            SetTwitchBroadcasterWithoutFlag(botUpd.CPH);
            botUpd.CPH.Args["rawInput"] = "stable";
            botUpd.FakePluginRootDir = pluginRoot;
            botUpd.FakeFetchRelease = (u, t) => releaseJson;
            string requestedUrl = "";
            botUpd.FakeDownloadImport = (u, t) => { requestedUrl = u; return updateSb; };
            botUpd.DownloadUpdate();
            string versionDir = Path.Combine(Path.Combine(pluginRoot, "updates"), "2.1.0");
            Assert(botUpd.CallGetUpdateVersionDirectory("2.1.0") == versionDir, "flat update directory plugins\\sbot_counter\\updates\\2.1.0");
            Assert(requestedUrl.EndsWith("/v2.1.0/update.sb"), "default !counterGetUpdate stable requests update.sb");
            Assert(File.Exists(Path.Combine(versionDir, "update.sb")), "updates/2.1.0/update.sb written");
            Assert(!Directory.Exists(Path.Combine(Path.Combine(pluginRoot, "updates"), "version")), "no legacy updates/version/ subfolder created");
            Assert(botUpd.LastClipboardText == updateSb, "update.sb copied to clipboard");
            string readmeUrlPath = Path.Combine(pluginRoot, "readme.url");
            Assert(File.Exists(readmeUrlPath), "readme.url fallback created");
            Assert(File.ReadAllText(readmeUrlPath) == "[InternetShortcut]\r\nURL=https://github.com/neoshadow02/sbot_counter\r\n", "readme.url exact content");
            Assert(!botUpd.CPH.SentMessages[0].Contains("/tmp") && !botUpd.CPH.SentMessages[0].Contains("C:\\Users"),
                "chat message uses relative chat-safe path (no absolute path leak)");

            // readme.lnk succeeds -> no readme.url created
            string pluginRootLnk = Path.Combine(Path.Combine(tempDir, "lnk_case"), "sbot_counter");
            var botLnk = NewBot();
            botLnk.FakePluginRootDir = pluginRootLnk;
            botLnk.CPH.Args["counterCheckForUpdates"] = "false";
            string capturedRepoUrl = null;
            botLnk.OnCreateReadmeShortcut = (root, url) =>
            {
                capturedRepoUrl = url;
                File.WriteAllText(Path.Combine(root, "readme.lnk"), "FAKE_LNK");
                return true;
            };
            botLnk.CheckForUpdate();
            Assert(capturedRepoUrl == "https://github.com/neoshadow02/sbot_counter", "readme.lnk repo URL matches");
            Assert(File.Exists(Path.Combine(pluginRootLnk, "readme.lnk")), "readme.lnk created when shortcut succeeds");
            Assert(!File.Exists(Path.Combine(pluginRootLnk, "readme.url")), "readme.url not created when readme.lnk succeeds");

            // Fallback to import.sb when update.sb is missing (returns null)
            var botFallback = NewBot();
            SetTwitchBroadcasterWithoutFlag(botFallback.CPH);
            botFallback.CPH.Args["rawInput"] = "stable";
            botFallback.FakePluginRootDir = pluginRoot;
            botFallback.FakeFetchRelease = (u, t) => releaseJson;
            botFallback.FakeDownloadImport = (u, t) => u.EndsWith("update.sb") ? null : importSb;
            botFallback.DownloadUpdate();
            Assert(File.Exists(Path.Combine(versionDir, "import.sb")), "fallback updates/2.1.0/import.sb written");

            // Explicit 'full stable' flags request import.sb directly
            var botFull = NewBot();
            SetTwitchBroadcasterWithoutFlag(botFull.CPH);
            botFull.CPH.Args["rawInput"] = "full stable";
            botFull.FakePluginRootDir = pluginRoot;
            botFull.FakeFetchRelease = (u, t) => releaseJson;
            string fullUrl = "";
            botFull.FakeDownloadImport = (u, t) => { fullUrl = u; return importSb; };
            botFull.DownloadUpdate();
            Assert(fullUrl.EndsWith("/v2.1.0/import.sb"), "full flag directly requests import.sb");

            // Corrupted payload rejected by SBAE integrity check
            var botBad = NewBot();
            SetTwitchBroadcasterWithoutFlag(botBad.CPH);
            botBad.CPH.Args["rawInput"] = "stable";
            botBad.FakePluginRootDir = pluginRoot;
            botBad.FakeFetchRelease = (u, t) => releaseJson;
            botBad.FakeDownloadImport = (u, t) => "NOT_A_VALID_SBAE_PAYLOAD";
            botBad.DownloadUpdate();
            Assert(botBad.CPH.SentMessages[0].Contains("fehlgeschlagen"), "corrupted payload rejected");

            // Path-traversal tag_name rejected
            var botTrav = NewBot();
            SetTwitchBroadcasterWithoutFlag(botTrav.CPH);
            botTrav.CPH.Args["rawInput"] = "stable";
            botTrav.FakePluginRootDir = pluginRoot;
            botTrav.FakeFetchRelease = (u, t) => "{\"tag_name\":\"../../evil\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/latest\"}";
            botTrav.DownloadUpdate();
            Assert(botTrav.CPH.SentMessages[0].Contains("fehlgeschlagen"), "path traversal tag_name rejected");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPrivateRepoTokenFile()
    {
        string tempDir = Path.Combine(_suiteTempDir, "tok_" + Guid.NewGuid().ToString("N"));
        string pluginRoot = Path.Combine(Path.Combine(tempDir, "plugins"), "sbot_counter");
        string dataDir = Path.Combine(pluginRoot, "data");
        try
        {
            Directory.CreateDirectory(dataDir);
            File.WriteAllText(Path.Combine(dataDir, "github_token.txt"), "test_token_value_123\r\n", Encoding.UTF8);

            var bot = NewBot();
            bot.FakePluginRootDir = pluginRoot;
            Assert(bot.CallGetDataDirectory() == dataDir, "GetDataDirectory resolves to plugins/sbot_counter/data");
            Assert(bot.CallGetOptionalGitHubToken() == "test_token_value_123", "token read cleanly from data/github_token.txt");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestCounterPrefixIsolationForOverlays()
    {
        var bot = NewBot();
        SetTwitchBroadcasterWithoutFlag(bot.CPH);
        bot.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v2.0.0\"}";

        // Trigger settings, custom language, updater, and counter operations
        bot.CPH.Args["counterLanguage"] = "custom";
        bot.CPH.Args["counterMsgStatus"] = "Status: %amount%";
        bot.CPH.Args["counterCheckForUpdates"] = "true";
        bot.CPH.Args["counterUpdateNotifyChat"] = "true";
        bot.CPH.Args["counterAllowNegative"] = "true";
        bot.CPH.Args["counterDeleteConfirmSeconds"] = "60";
        bot.CPH.Args["rawInput"] = "stable";

        bot.CheckUpdateManual();

        bot.CPH.Args["command"] = "!fail";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();
        bot.CPH.Args["rawInput"] = "hide";
        bot.Execute();

        int counterGlobalsCount = 0;
        int internalGlobalsCount = 0;
        foreach (var kv in bot.CPH.GlobalPersisted)
        {
            if (kv.Key.StartsWith("COUNTER_", StringComparison.Ordinal))
            {
                counterGlobalsCount++;
                string json = kv.Value != null ? kv.Value.ToString() : "";
                var parsed = Newtonsoft.Json.Linq.JObject.Parse(json);
                Assert(parsed["Visible"] != null && parsed["Name"] != null && parsed["Amount"] != null && parsed["Type"] != null && parsed["Category"] != null,
                    "COUNTER_* global '" + kv.Key + "' must be pure Counter JSON");
            }
            else if (kv.Key.StartsWith("sbot_counter_", StringComparison.Ordinal))
            {
                internalGlobalsCount++;
            }
        }

        Assert(counterGlobalsCount == 1, "exactly 1 COUNTER_* global (COUNTER_fail) exists");
        Assert(internalGlobalsCount >= 5, "internal settings/i18n/updater globals live under sbot_counter_*");
        Assert(bot.CPH.GlobalPersisted.ContainsKey("COUNTER_fail") &&
               bot.CPH.GlobalPersisted["COUNTER_fail"].ToString().Contains("\"Visible\":false"),
            "COUNTER_fail persisted JSON reflects Visible=false after hide");
    }

    private static void TestSettingsJsonAtomicPersistenceAndBackupRotation()
    {
        var bot = NewBot();
        var s = CPHInline.CounterSettings.CreateDefaults();
        s.DefaultAction = "+";
        s.AllowNegative = false;
        s.DeleteConfirmSeconds = 45;
        s.BroadcastWebSocketEvents = false;
        s.PlusMinRights = "User";
        s.MinusMinRights = "VIP";
        s.SetMinRights = "Broadcaster";
        s.Language = "en";
        s.UpdateChannel = "stable";
        s.DebugMode = true;
        s.CustomMessages["counterMsgStatus"] = "CUSTOM:%amount%";

        Assert(bot.CallSaveSettings(s), "SaveSettings returns true");
        Assert(File.Exists(bot.CallGetSettingsFilePath()), "settings.json written to plugins/sbot_counter/data/settings.json");
        Assert(!File.Exists(bot.CallGetSettingsFilePath() + ".tmp"), "atomic .tmp file cleaned up");

        var loaded = bot.CallLoadSettings(forceReload: true);
        Assert(loaded.DefaultAction == "+", "settings.json DefaultAction roundtrips");
        Assert(!loaded.AllowNegative, "settings.json AllowNegative roundtrips");
        Assert(loaded.DeleteConfirmSeconds == 45, "settings.json DeleteConfirmSeconds roundtrips");
        Assert(!loaded.BroadcastWebSocketEvents, "settings.json BroadcastWebSocketEvents roundtrips");
        Assert(loaded.PlusMinRights == "User" && loaded.MinusMinRights == "VIP" && loaded.SetMinRights == "Broadcaster", "settings.json rights roundtrip");
        Assert(loaded.Language == "en" && loaded.UpdateChannel == "stable" && loaded.DebugMode, "settings.json language/channel/debug roundtrip");
        Assert(loaded.CustomMessages["counterMsgStatus"] == "CUSTOM:%amount%", "settings.json CustomMessages roundtrip");

        // Backup rotation: 13 saves -> max 10 backups kept
        for (int i = 0; i < 13; i++)
        {
            s.DeleteConfirmSeconds = 30 + i;
            bot.CallSaveSettings(s);
        }
        string[] backups = Directory.GetFiles(bot.CallGetSettingsBackupsDirectory(), "settings_*.json");
        Assert(backups.Length == 10, "backup rotation keeps exactly 10 latest backups in data/backups/");

        // Verify settings.json drives Execute() defaults (PlusMinRights=User, DefaultAction="+", AllowNegative=false)
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!gui_test";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();

        SetViewer(bot.CPH);
        bot.CPH.SentMessages.Clear();
        bot.CPH.BroadcastJsons.Clear();
        bot.CPH.Args["rawInput"] = ""; // DefaultAction="+" -> Viewer allowed via PlusMinRights="User"!
        bool okPlus = bot.Execute();
        Assert(okPlus && (int)bot.CPH.Args["COUNTER_Amount"] == 1, "settings.json DefaultAction='+' and PlusMinRights='User' applied in Execute()");
        Assert(bot.CPH.BroadcastJsons.Count == 0, "settings.json BroadcastWebSocketEvents=false suppresses WebSocket broadcast");

        // Action argument overrides settings.json
        bot.CPH.Args["COUNTER_plus_min_rights"] = "Broadcaster";
        bot.CPH.SentMessages.Clear();
        Assert(!bot.Execute() && bot.CPH.SentMessages[0].Contains("permission"), "per-action COUNTER_plus_min_rights overrides settings.json");
    }

    private static void TestLegacyMigrationAndHasLegacySettings()
    {
        // 1. Fresh bot -> HasLegacySettings() == false
        var fresh = NewBot();
        Assert(!fresh.CallHasLegacySettings(), "fresh bot has no legacy settings");

        // 2. Bot with ONLY unmodified DE/EN default messages -> HasLegacySettings() == false
        var defOnly = NewBot();
        defOnly.CPH.SetGlobalVar("SBOT_COUNTER_counterMsgStatus", "📊 Counter '%name%' [%category%]: %amount%", true);
        defOnly.CPH.SetGlobalVar("SBOT_COUNTER_counterMsgCreated", "✅ Counter '%name%' created! [Type: %type% | Category: %category%]", true);
        Assert(!defOnly.CallHasLegacySettings(), "unmodified DE/EN default messages are ignored by HasLegacySettings()");

        // 3. Bot with real legacy settings -> HasLegacySettings() == true and auto-migrates on first LoadSettings()
        var leg = NewBot();
        leg.CPH.SetGlobalVar("SBOT_COUNTER_counterLanguage", "custom", true);
        leg.CPH.SetGlobalVar("SBOT_COUNTER_counterAllowNegative", "false", true);
        leg.CPH.SetGlobalVar("SBOT_COUNTER_counterDeleteConfirmSeconds", "25", true);
        leg.CPH.SetGlobalVar("SBOT_COUNTER_counterMsgStatus", "LEG:%name%=%amount%", true);
        Assert(leg.CallHasLegacySettings(), "real legacy globals trigger HasLegacySettings()=true");

        var migrated = leg.CallLoadSettings();
        Assert(migrated.Language == "custom", "auto-migration preserves language='custom'");
        Assert(!migrated.AllowNegative, "auto-migration preserves AllowNegative=false");
        Assert(migrated.DeleteConfirmSeconds == 25, "auto-migration preserves DeleteConfirmSeconds=25");
        Assert(migrated.CustomMessages["counterMsgStatus"] == "LEG:%name%=%amount%", "auto-migration preserves custom message");
        Assert(File.Exists(leg.CallGetSettingsFilePath()), "auto-migration writes settings.json");
    }

    private static void TestDualChannelUpdaterDevUpgradeAndRollback(string importSb, string updateSb)
    {
        // 1. Default channel on 2.0.0-dev is 'dev': queries commits/dev and formats 'v2.0.0-dev (a1b2c3d)'
        var botDev = NewBot();
        SetTwitchBroadcasterWithoutFlag(botDev.CPH);
        string requestedApi = "";
        botDev.FakeFetchRelease = (u, t) =>
        {
            requestedApi = u;
            return "{\"sha\":\"a1b2c3d4e5f678901234567890abcdef12345678\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/commit/a1b2c3d\"}";
        };
        botDev.CheckUpdateManual();
        Assert(requestedApi.EndsWith("/commits/dev"), "default dev branch queries commits/dev");
        Assert(botDev.CPH.SentMessages[0].Contains("a1b2c3d"), "dev update message shows clean shortSha format");
        Assert(!botDev.CPH.SentMessages[0].Contains("vdev-"), "dev update message never shows broken vdev-... prefix");

        // 2. Invalid commit SHA rejected
        var botBadSha = NewBot();
        SetTwitchBroadcasterWithoutFlag(botBadSha.CPH);
        botBadSha.FakeFetchRelease = (u, t) => "{\"sha\":\"../../evil\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/commits/dev\"}";
        botBadSha.CheckUpdateManual();
        Assert(botBadSha.CPH.SentMessages[0].Contains("fehlgeschlagen"), "unsafe dev commit SHA rejected");

        // 3. Download dev update -> updates/dev-a1b2c3d/update.sb + sets installed_dev_sha
        var botDevDl = NewBot();
        SetTwitchBroadcasterWithoutFlag(botDevDl.CPH);
        botDevDl.FakeFetchRelease = (u, t) => "{\"sha\":\"a1b2c3d4e5f678901234567890abcdef12345678\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/commit/a1b2c3d\"}";
        string rawDevUrl = "";
        botDevDl.FakeDownloadImport = (u, t) => { rawDevUrl = u; return updateSb; };
        botDevDl.DownloadUpdate();
        string devDir = Path.Combine(Path.Combine(botDevDl.FakePluginRootDir, "updates"), "dev-a1b2c3d");
        Assert(rawDevUrl.EndsWith("/dev/update.sb"), "dev download fetches from /dev/update.sb");
        Assert(File.Exists(Path.Combine(devDir, "update.sb")), "dev update written to updates/dev-a1b2c3d/update.sb");
        Assert(botDevDl.CPH.GetGlobalVar<string>("sbot_counter_installed_dev_sha", true) == "a1b2c3d", "installed_dev_sha saved after dev download");

        // Subsequent !counterUpdate reports up-to-date when installed_dev_sha matches
        botDevDl.CPH.SentMessages.Clear();
        botDevDl.FakeNow = botDevDl.FakeNow.AddSeconds(30);
        botDevDl.CheckUpdateManual();
        Assert(botDevDl.CPH.SentMessages[0].Contains("neuesten Stand"), "matching installed_dev_sha reports up to date");

        // 4. Upgrade from 2.0.0-dev to stable 2.0.0 (pre-release -> stable release of same version!)
        var botUpgr = NewBot();
        SetTwitchBroadcasterWithoutFlag(botUpgr.CPH);
        botUpgr.CPH.Args["rawInput"] = "stable";
        botUpgr.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v2.1.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v2.1.0\"}";
        botUpgr.CheckUpdateManual();
        Assert(botUpgr.CPH.GetGlobalVar<string>("sbot_counter_update_available", true) == "true", "2.1.0 stable counts as newer than 2.0.1");

        // 5. Rollback from 2.0.0-dev to older stable 1.0.2 via '!counterGetUpdate stable'
        var botRollback = NewBot();
        SetTwitchBroadcasterWithoutFlag(botRollback.CPH);
        botRollback.CPH.Args["rawInput"] = "stable";
        botRollback.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v1.0.2\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v1.0.2\"}";
        botRollback.FakeDownloadImport = (u, t) => updateSb;
        botRollback.DownloadUpdate();
        string rollbackPath = Path.Combine(Path.Combine(Path.Combine(botRollback.FakePluginRootDir, "updates"), "1.0.2"), "update.sb");
        Assert(File.Exists(rollbackPath), "!counterGetUpdate stable allows rollback download from 2.0.0-dev to 1.0.2");
    }

    private static void TestCounterRegistryAndXamlValidation(string mainCsText)
    {
        // 1. Registry lifecycle & COUNTER_* isolation
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.Args["command"] = "!kills";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();

        string regRaw = bot.CPH.GetGlobalVar<string>("sbot_counter_known_counters", true);
        Assert(!string.IsNullOrEmpty(regRaw) && regRaw.Contains("COUNTER_kills"), "sbot_counter_known_counters registers COUNTER_kills");

        bot.CPH.Args["rawInput"] = "delete";
        bot.Execute();
        bot.CPH.Args["rawInput"] = "delete";
        bot.Execute();
        string regAfterDel = bot.CPH.GetGlobalVar<string>("sbot_counter_known_counters", true);
        Assert(!regAfterDel.Contains("COUNTER_kills"), "sbot_counter_known_counters removes deleted counter");

        // 2. Ensure no 'using System.Windows.Shapes;' (CS0104 guard)
        Assert(!mainCsText.Contains("using System.Windows.Shapes;"), "main.cs never imports System.Windows.Shapes");

        // 3. XAML well-formedness & mandatory controls check
        string xaml = bot.CallBuildSettingsXaml();
        var doc = new XmlDocument();
        doc.LoadXml(xaml);
        Assert(doc.DocumentElement != null && doc.DocumentElement.Name == "Window", "XAML root element is Window");

        string[] requiredNames = new string[]
        {
            "NavBtn0", "NavBtn1", "NavBtn2", "NavBtn3", "NavBtn4", "NavBtn5",
            "TabPanel0", "TabPanel1", "TabPanel2", "TabPanel3", "TabPanel4", "TabPanel5",
            "BdChanStable", "RbChanStable", "BdChanDev", "RbChanDev",
            "BdUpdBanner", "TxtUpdBannerVer", "TxtUpdBannerStatus",
            "BtnCheckNow", "BtnDlUpdate", "BtnRollback", "BtnOpenUpdDir",
            "EllLiveDot", "TxtLiveBadge", "TxtLiveBox", "PnlChangelogList",
            "ListCounters", "BtnCreateCounter", "ListMsgs", "TxtMsgEditor"
        };
        for (int i = 0; i < requiredNames.Length; i++)
        {
            Assert(xaml.Contains("x:Name=\"" + requiredNames[i] + "\""), "XAML defines x:Name=\"" + requiredNames[i] + "\"");
        }
    }

    private static void TestAutoDiscoverCountersFromGlobals()
    {
        // 1. Pre-existing COUNTER_* GlobalVars (e.g. from v1.0.x) without SBOT_COUNTER_known_counters
        var bot = NewBot();
        bot.CPH.SetGlobalVar("COUNTER_fail", "{\"Visible\":true,\"Name\":\"fail\",\"Type\":\"Global\",\"Category\":\"General\",\"Amount\":7}", true);
        bot.CPH.SetGlobalVar("COUNTER_deaths_Valorant", "{\"Visible\":false,\"Name\":\"deaths\",\"Type\":\"Specific\",\"Category\":\"Valorant\",\"Amount\":12}", true);
        bot.CPH.SetGlobalVar("COUNTER_unrelated_string", "not a json counter", true);
        bot.CPH.SetGlobalVar("COUNTER_unrelated_json", "{\"Foo\":\"Bar\"}", true);
        bot.CPH.SetGlobalVar("some_other_var", 42, true);
        bot.CPH.Logs.Clear();

        int found = bot.CallDiscoverAndSyncKnownCounters();
        Assert(found == 2, "auto-discovers exactly 2 valid COUNTER_* GlobalVars");

        List<string> known = bot.CallGetKnownCounterVarNames();
        Assert(known.Count == 2, "registry contains 2 counters after auto-discovery");
        Assert(known.Contains("COUNTER_fail"), "registry contains COUNTER_fail");
        Assert(known.Contains("COUNTER_deaths_Valorant"), "registry contains COUNTER_deaths_Valorant");
        Assert(!known.Contains("COUNTER_unrelated_string"), "non-JSON COUNTER_* var is ignored");
        Assert(!known.Contains("COUNTER_unrelated_json"), "non-counter JSON COUNTER_* var is ignored");
        Assert(bot.CPH.Logs.Count == 0, "non-JSON COUNTER_* var causes no warning log spam");

        // 2. Second run is idempotent (0 newly added)
        int secondRun = bot.CallDiscoverAndSyncKnownCounters();
        Assert(secondRun == 0, "second auto-discovery run is idempotent (0 new)");

        // 3. Externally removed counter is pruned from registry on next sync
        bot.CPH.UnsetGlobalVar("COUNTER_fail", true);
        int afterPrune = bot.CallDiscoverAndSyncKnownCounters();
        Assert(afterPrune == 0, "pruning returns 0 newly added");
        List<string> knownAfterPrune = bot.CallGetKnownCounterVarNames();
        Assert(knownAfterPrune.Count == 1 && knownAfterPrune[0] == "COUNTER_deaths_Valorant", "deleted external counter is pruned from registry");

        // 4. First LoadSettings() auto-discovers existing counters even when no legacy settings exist
        var botFresh = NewBot();
        botFresh.CPH.SetGlobalVar("COUNTER_wins", "{\"Visible\":true,\"Name\":\"wins\",\"Type\":\"Global\",\"Category\":\"General\",\"Amount\":3}", true);
        botFresh.CallLoadSettings(forceReload: true);
        List<string> knownFromLoad = botFresh.CallGetKnownCounterVarNames();
        Assert(knownFromLoad.Count == 1 && knownFromLoad[0] == "COUNTER_wins", "LoadSettings auto-discovers existing COUNTER_* GlobalVars");
        Assert(!File.Exists(botFresh.CallGetSettingsFilePath()), "LoadSettings does not create settings.json when only counters exist and no legacy settings");
    }

    private static void TestVisibilityTargetingCategoryGlobalAndAll()
    {
        var bot = NewBot();
        SetMod(bot.CPH);
        bot.CPH.BroadcasterExtended.Game = "Valorant";

        // Create fail (Global), fail (Valorant), fail (League of Legends), and fail_hard (Global)
        bot.CPH.Args["command"] = "!fail";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();
        bot.CPH.Args["rawInput"] = "create Valorant";
        bot.Execute();
        bot.CPH.Args["rawInput"] = "create League of Legends";
        bot.Execute();

        bot.CPH.Args["command"] = "!fail_hard";
        bot.CPH.Args["rawInput"] = "create global";
        bot.Execute();

        // Helper to read Visible flag from persisted JSON
        Func<string, bool> isVisible = delegate(string varName)
        {
            string raw = bot.CPH.GetGlobalVar<string>(varName, true);
            return raw != null && raw.Contains("\"Visible\":true");
        };

        Assert(isVisible("COUNTER_fail") && isVisible("COUNTER_fail_Valorant") && isVisible("COUNTER_fail_League_of_Legends") && isVisible("COUNTER_fail_hard"),
            "all 4 created counters start visible");

        // 1. Default '!fail hide' (no parameter) while playing Valorant -> hides ONLY Valorant
        bot.CPH.Args["command"] = "!fail";
        bot.CPH.SentMessages.Clear();
        bot.CPH.BroadcastJsons.Clear();
        bot.CPH.Args["rawInput"] = "hide";
        Assert(!bot.Execute(), "hide without arg returns false");
        Assert(!isVisible("COUNTER_fail_Valorant"), "default hide hides current category (Valorant)");
        Assert(isVisible("COUNTER_fail"), "default hide keeps Global fail visible");
        Assert(isVisible("COUNTER_fail_League_of_Legends"), "default hide keeps League of Legends visible");
        Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("Valorant"), "default hide message mentions Valorant");

        // 2. Explicit '!fail hide global' while playing Valorant -> hides Global without touching Valorant
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "hide global";
        Assert(!bot.Execute(), "hide global returns false");
        Assert(!isVisible("COUNTER_fail"), "hide global hides COUNTER_fail");
        Assert(!isVisible("COUNTER_fail_Valorant"), "Valorant remains hidden");
        Assert(isVisible("COUNTER_fail_League_of_Legends"), "League of Legends remains visible");
        Assert((string)bot.CPH.Args["COUNTER_Type"] == "Global", "hide global sets COUNTER_Type=Global");

        // 3. Explicit multi-word case-insensitive category '!fail hide league of legends' while playing Valorant
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "hide league of legends";
        Assert(!bot.Execute(), "hide league of legends returns false");
        Assert(!isVisible("COUNTER_fail_League_of_Legends"), "case-insensitive multi-word category hide works");
        Assert(bot.CPH.SentMessages[0].Contains("League of Legends"), "message preserves stored category name");

        // 4. Explicit '!fail show Valorant' while streaming a different category ('Just Chatting') with no counter for it
        bot.CPH.BroadcasterExtended.Game = "Just Chatting";
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "show Valorant";
        Assert(!bot.Execute(), "show Valorant while in Just Chatting returns false");
        Assert(isVisible("COUNTER_fail_Valorant"), "show Valorant shows Valorant even when streaming Just Chatting");
        Assert(!isVisible("COUNTER_fail"), "Global remains hidden");

        // 5. '!fail hide all' -> hides ALL 3 variants of 'fail' in one command, leaves 'fail_hard' untouched
        bot.CPH.SentMessages.Clear();
        bot.CPH.BroadcastJsons.Clear();
        bot.CPH.Args["rawInput"] = "hide all";
        Assert(!bot.Execute(), "hide all returns false");
        Assert(!isVisible("COUNTER_fail"), "hide all hides Global fail");
        Assert(!isVisible("COUNTER_fail_Valorant"), "hide all hides Valorant fail");
        Assert(!isVisible("COUNTER_fail_League_of_Legends"), "hide all hides League of Legends fail");
        Assert(isVisible("COUNTER_fail_hard"), "hide all must NOT touch COUNTER_fail_hard (prefix collision guard)");
        Assert(bot.CPH.BroadcastJsons.Count == 3, "hide all broadcasts 3 visibility WebSocket events");
        Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("3") && bot.CPH.SentMessages[0].Contains("ausgeblendet"),
            "hide all sends single summary chat message with count 3");

        // 6. '!fail show alle' (German alias) -> shows ALL 3 variants of 'fail'
        bot.CPH.SentMessages.Clear();
        bot.CPH.BroadcastJsons.Clear();
        bot.CPH.Args["rawInput"] = "show alle";
        Assert(!bot.Execute(), "show alle returns false");
        Assert(isVisible("COUNTER_fail") && isVisible("COUNTER_fail_Valorant") && isVisible("COUNTER_fail_League_of_Legends"),
            "show alle shows all 3 variants of fail");
        Assert(bot.CPH.BroadcastJsons.Count == 3, "show alle broadcasts 3 visibility WebSocket events");
        Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("3") && bot.CPH.SentMessages[0].Contains("eingeblendet"),
            "show alle sends single summary chat message with count 3");

        // 7. Unknown category -> counterMsgNotFound, no changes
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "hide Elden Ring";
        Assert(!bot.Execute(), "hide unknown category returns false");
        Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("Elden Ring") && bot.CPH.SentMessages[0].Contains("existiert"),
            "hide unknown category reports not found for Elden Ring");

        // 8. Permission check still enforced for 'all' and explicit category
        bot.CPH.Args.Remove("isMod");
        SetViewer(bot.CPH);
        bot.CPH.SentMessages.Clear();
        bot.CPH.Args["rawInput"] = "hide all";
        Assert(!bot.Execute(), "viewer denied hide all");
        Assert(bot.CPH.SentMessages[0].Contains("Berechtigung"), "viewer receives permission denied on hide all");
        Assert(isVisible("COUNTER_fail") && isVisible("COUNTER_fail_Valorant"), "counters remain unchanged after viewer denial");
    }

    private static void TestOsLanguageDetectionAndGuiI18n()
    {
        var bot = NewBot();
        var cases = new Dictionary<string, string>
        {
            ["de-DE"] = "de", ["en-US"] = "en", ["es-ES"] = "es", ["fr-FR"] = "fr",
            ["pt-BR"] = "pt-br", ["pt-PT"] = "pt-br", ["tr-TR"] = "tr", ["nl-NL"] = "nl",
            ["pl-PL"] = "pl", ["ja-JP"] = "en"
        };
        foreach (var kv in cases)
        {
            bot.MockOsCulture = kv.Key;
            Assert(bot.TestDetectSystemLanguage() == kv.Value, "OS culture " + kv.Key + " -> " + kv.Value);
        }
        Assert(bot.TestResolveGuiLanguage("custom") == "en", "custom GUI base must be en");
        Assert(bot.TestUiText("btn_save", "custom") == "💾 Save", "custom GUI Save button must be English");
        Assert(bot.TestUiText("btn_save", "fr") == "💾 Enregistrer", "French GUI Save button must be French");
    }
}
