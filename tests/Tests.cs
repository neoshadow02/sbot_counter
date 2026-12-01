using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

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

    protected override string DownloadImportString(string rawUrl, int timeoutMs)
    {
        return FakeDownloadImport != null ? FakeDownloadImport(rawUrl, timeoutMs) : null;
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

    public string CallGetDataDirectory()
    {
        return GetDataDirectory();
    }

    public string CallGetOptionalGitHubToken()
    {
        return GetOptionalGitHubToken();
    }
}

public static class Program
{
    private static int _passed = 0;
    private static int _failed = 0;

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
        var bot = new TestableCounter();
        // Pre-seed last_update_check_iso so scheduled 24h update check doesn't fire unexpectedly during counter tests
        bot.CPH.SetGlobalVar("SBOT_COUNTER_last_update_check_iso", bot.FakeNow.ToString("o"), true);
        return bot;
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
        string importSb = File.ReadAllText(Path.Combine("..", "import.sb"), Encoding.ASCII).Trim();
        string updateSb = File.ReadAllText(Path.Combine("..", "update.sb"), Encoding.ASCII).Trim();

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

        Console.WriteLine($"Tests completed: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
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
        string releaseJson = "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v1.2.0\"}";

        // 1. Viewer rejected on !counterUpdate
        var botV = NewBot();
        SetViewer(botV.CPH);
        botV.FakeFetchRelease = (u, t) => releaseJson;
        botV.CheckUpdateManual();
        Assert(botV.CPH.SentMessages[0].Contains("nur der Broadcaster"), "viewer denied !counterUpdate");

        // 2. Moderator ALSO rejected on !counterUpdate (strictly Broadcaster-only!)
        var botM = NewBot();
        SetMod(botM.CPH);
        botM.FakeFetchRelease = (u, t) => releaseJson;
        botM.CheckUpdateManual();
        Assert(botM.CPH.SentMessages[0].Contains("nur der Broadcaster"), "moderator denied !counterUpdate");

        // 3. Shared chat guest broadcaster rejected
        var botG = NewBot();
        SetTwitchBroadcasterWithoutFlag(botG.CPH);
        botG.CPH.Args["isFromSharedChatGuest"] = true;
        botG.FakeFetchRelease = (u, t) => releaseJson;
        botG.CheckUpdateManual();
        Assert(botG.CPH.SentMessages[0].Contains("nur der Broadcaster"), "shared chat guest denied !counterUpdate");

        // 4. Real Twitch Broadcaster (without isBroadcaster) allowed + cooldown works
        var botB = NewBot();
        SetTwitchBroadcasterWithoutFlag(botB.CPH);
        int fetchCalls = 0;
        botB.FakeFetchRelease = (u, t) => { fetchCalls++; return releaseJson; };
        botB.CheckUpdateManual();
        Assert(fetchCalls == 1 && botB.CPH.SentMessages[0].Contains("v1.2.0"), "broadcaster gets update available message");

        // Immediate second call throttled by 15s cooldown
        botB.CheckUpdateManual();
        Assert(fetchCalls == 1, "manual update cooldown throttles rapid repeat");

        // Phishing URL rejected and replaced by GitHubReleasesFallbackUrl
        var botPhish = NewBot();
        SetTwitchBroadcasterWithoutFlag(botPhish.CPH);
        botPhish.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://evil.example.com/phish\"}";
        botPhish.CheckUpdateManual();
        Assert(botPhish.CPH.SentMessages[0].Contains("https://github.com/neoshadow02/sbot_counter/releases/latest"),
            "phishing html_url replaced with safe fallback URL");
    }

    private static void TestUpdateDownloaderDualPackageAndSecurity(string importSb, string updateSb)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "sbot_counter_test_" + Guid.NewGuid().ToString("N"));
        string pluginRoot = Path.Combine(Path.Combine(tempDir, "plugins"), "sbot_counter");
        try
        {
            string releaseJson = "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v1.2.0\"}";

            // Moderator denied on !counterGetUpdate
            var botMod = NewBot();
            SetMod(botMod.CPH);
            botMod.FakePluginRootDir = pluginRoot;
            botMod.DownloadUpdate();
            Assert(botMod.CPH.SentMessages[0].Contains("nur der Broadcaster"), "moderator denied !counterGetUpdate");

            // Default download -> plugins\sbot_counter\updates\version\1.2.0\update.sb + readme.url fallback
            var botUpd = NewBot();
            SetTwitchBroadcasterWithoutFlag(botUpd.CPH);
            botUpd.FakePluginRootDir = pluginRoot;
            botUpd.FakeFetchRelease = (u, t) => releaseJson;
            string requestedUrl = "";
            botUpd.FakeDownloadImport = (u, t) => { requestedUrl = u; return updateSb; };
            botUpd.DownloadUpdate();
            string versionDir = Path.Combine(Path.Combine(Path.Combine(pluginRoot, "updates"), "version"), "1.2.0");
            Assert(requestedUrl.EndsWith("/v1.2.0/update.sb"), "default !counterGetUpdate requests update.sb");
            Assert(File.Exists(Path.Combine(versionDir, "update.sb")), "updates/version/1.2.0/update.sb written");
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
            botFallback.FakePluginRootDir = pluginRoot;
            botFallback.FakeFetchRelease = (u, t) => releaseJson;
            botFallback.FakeDownloadImport = (u, t) => u.EndsWith("update.sb") ? null : importSb;
            botFallback.DownloadUpdate();
            Assert(File.Exists(Path.Combine(versionDir, "import.sb")), "fallback updates/version/1.2.0/import.sb written");

            // Explicit 'full' flag requests import.sb directly
            var botFull = NewBot();
            SetTwitchBroadcasterWithoutFlag(botFull.CPH);
            botFull.CPH.Args["rawInput"] = "full";
            botFull.FakePluginRootDir = pluginRoot;
            botFull.FakeFetchRelease = (u, t) => releaseJson;
            string fullUrl = "";
            botFull.FakeDownloadImport = (u, t) => { fullUrl = u; return importSb; };
            botFull.DownloadUpdate();
            Assert(fullUrl.EndsWith("/v1.2.0/import.sb"), "full flag directly requests import.sb");

            // Corrupted payload rejected by SBAE integrity check
            var botBad = NewBot();
            SetTwitchBroadcasterWithoutFlag(botBad.CPH);
            botBad.FakePluginRootDir = pluginRoot;
            botBad.FakeFetchRelease = (u, t) => releaseJson;
            botBad.FakeDownloadImport = (u, t) => "NOT_A_VALID_SBAE_PAYLOAD";
            botBad.DownloadUpdate();
            Assert(botBad.CPH.SentMessages[0].Contains("fehlgeschlagen"), "corrupted payload rejected");

            // Path-traversal tag_name rejected
            var botTrav = NewBot();
            SetTwitchBroadcasterWithoutFlag(botTrav.CPH);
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
        string tempDir = Path.Combine(Path.GetTempPath(), "sbot_counter_tok_" + Guid.NewGuid().ToString("N"));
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
        bot.FakeFetchRelease = (u, t) => "{\"tag_name\":\"v1.0.1\",\"html_url\":\"https://github.com/neoshadow02/sbot_counter/releases/tag/v1.0.1\"}";

        // Trigger settings, custom language, updater, and counter operations
        bot.CPH.Args["counterLanguage"] = "custom";
        bot.CPH.Args["counterMsgStatus"] = "Status: %amount%";
        bot.CPH.Args["counterCheckForUpdates"] = "true";
        bot.CPH.Args["counterUpdateNotifyChat"] = "true";
        bot.CPH.Args["counterAllowNegative"] = "true";
        bot.CPH.Args["counterDeleteConfirmSeconds"] = "60";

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
            else if (kv.Key.StartsWith("SBOT_COUNTER_", StringComparison.Ordinal))
            {
                internalGlobalsCount++;
            }
        }

        Assert(counterGlobalsCount == 1, "exactly 1 COUNTER_* global (COUNTER_fail) exists");
        Assert(internalGlobalsCount >= 5, "internal settings/i18n/updater globals live under SBOT_COUNTER_*");
        Assert(bot.CPH.GlobalPersisted.ContainsKey("COUNTER_fail") &&
               bot.CPH.GlobalPersisted["COUNTER_fail"].ToString().Contains("\"Visible\":false"),
            "COUNTER_fail persisted JSON reflects Visible=false after hide");
    }
}
