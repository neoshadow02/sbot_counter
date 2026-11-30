#!/usr/bin/env python3
"""
Deterministic Dual-Package Exporter & Verifier for sbot_counter (Streamer.bot v1.0.7+).
Generates:
  - import.sb : Full Initial Setup (Core Engine, Settings - Config, Settings - Language,
                Update Check/Download/Startup Actions, Example !fail Counter Action)
  - update.sb : Safe Core-Update (Core Engine action only, identical GUIDs)

Also verifies structural integrity, GUID parity, byte-for-byte C# sync, PII/secret scan,
and README.md inline import block sync.
"""

import base64
import gzip
import json
import pathlib
import re
import sys
import uuid

ROOT = pathlib.Path(__file__).resolve().parent
MAIN_CS_PATH = ROOT / "main.cs"
IMPORT_SB_PATH = ROOT / "import.sb"
UPDATE_SB_PATH = ROOT / "update.sb"
README_PATH = ROOT / "README.md"

NAMESPACE_UUID = uuid.UUID("7f3b9a6c-4e1a-4c9d-9a21-5b07c00a7e01")

# Preserved GUIDs from original sbot_counter export (prevents duplicates on re-import)
CORE_ACTION_ID = "674b6e48-f1fd-4746-a7e3-65e1b6a6324d"
CORE_CSHARP_SUBACTION_ID = "723bc3fa-579e-4f95-9930-754492520cc1"
SETTINGS_LANGUAGE_ACTION_ID = "fd200bf1-2b96-4212-bf81-81be41ee85ce"
SETTINGS_CONFIG_ACTION_ID = "89228b9f-06b5-4dbb-a48f-74acc4611c0a"
DEFAULT_QUEUE_ID = "00000000-0000-0000-0000-000000000000"

PORTABLE_REFERENCES = [
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll",
    r".\Newtonsoft.Json.dll",
]

FORBIDDEN_PATTERNS = [
    r"C:\\Users\\",
    r"D:\\",
    r"\\\\192\.168\.",
    r"eyJhbGci",
    r"ghp_",
    r"github_pat_",
    r"oauth:",
    r"Bearer ",
]


def det_id(name: str) -> str:
    return str(uuid.uuid5(NAMESPACE_UUID, f"sbot_counter:{name}"))


def extract_script_version(cs_text: str) -> str:
    m = re.search(r'private\s+const\s+string\s+ScriptVersion\s*=\s*"([^"]+)"\s*;', cs_text)
    if not m:
        raise ValueError("Could not find ScriptVersion constant in main.cs")
    return m.group(1)


def make_comment(key: str, text: str, index: int, color: str = "#80FF00", parent_id=None) -> dict:
    return {
        "value": text,
        "color": color,
        "id": det_id(f"comment:{key}"),
        "weight": 0.0,
        "type": 1009,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_set_arg(key: str, var_name: str, value: str, index: int, parent_id=None, auto_type: bool = True) -> dict:
    return {
        "variableName": var_name,
        "value": value,
        "autoType": auto_type,
        "id": det_id(f"setarg:{key}"),
        "weight": 0.0,
        "type": 123,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_group(key: str, name: str, sub_actions: list, index: int, color: str = "#00FFFF", parent_id=None, enabled: bool = True) -> dict:
    gid = det_id(f"group:{key}")
    for i, sub in enumerate(sub_actions):
        sub["parentId"] = gid
        sub["index"] = i
    return {
        "name": name,
        "color": color,
        "random": False,
        "subActions": sub_actions,
        "id": gid,
        "weight": 0.0,
        "type": 99900,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_run_action(key: str, action_id: str, index: int, run_immediately: bool = True, parent_id=None) -> dict:
    return {
        "actionId": action_id,
        "runImmedately": run_immediately,
        "id": det_id(f"runaction:{key}"),
        "weight": 0.0,
        "type": 4,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_exec_csharp_method(key: str, method: str, index: int, parent_id=None) -> dict:
    return {
        "executeCodeId": CORE_CSHARP_SUBACTION_ID,
        "method": method,
        "runOnUiThread": False,
        "saveResultToVariable": False,
        "saveToVariable": None,
        "id": det_id(f"execmethod:{key}"),
        "weight": 0.0,
        "type": 99998,
        "parentId": parent_id,
        "enabled": True,
        "index": index,
    }


def make_command(key: str, name: str, cmd: str, group: str = "[COUNTER]", enabled: bool = True) -> dict:
    return {
        "id": det_id(f"cmd:{key}"),
        "name": name,
        "enabled": enabled,
        "include": False,
        "mode": 0,
        "command": cmd,
        "regexExplicitCapture": False,
        "location": 0,
        "ignoreBotAccount": True,
        "ignoreInternal": True,
        "sources": 3,
        "persistCounter": False,
        "persistUserCounter": False,
        "caseSensitive": False,
        "globalCooldown": 0,
        "userCooldown": 0,
        "group": group,
        "grantType": 0,
        "permittedUsers": [],
        "permittedGroups": [],
        "_uiIwwMNAAL8h4D3YWTFGiJcGDYdb": cmd,
    }


def make_cmd_trigger(key: str, command_id: str) -> dict:
    return {
        "commandId": command_id,
        "id": det_id(f"trig:{key}"),
        "type": 401,
        "enabled": True,
        "exclusions": [],
    }


def make_action(action_id: str, name: str, sub_actions: list, triggers: list = None, group: str = "[COUNTER]") -> dict:
    return {
        "id": action_id,
        "queue": DEFAULT_QUEUE_ID,
        "enabled": True,
        "excludeFromHistory": False,
        "excludeFromPending": False,
        "name": name,
        "group": group,
        "alwaysRun": False,
        "randomAction": False,
        "concurrent": False,
        "triggers": triggers if triggers is not None else [],
        "subActions": sub_actions,
        "collapsedGroups": [],
    }


def build_core_action(main_cs_bytes: bytes) -> dict:
    csharp_sub = {
        "name": "[COUNTER] Core Engine",
        "description": "Counter System Core Engine (C# 7.3 / .NET 4.8)",
        "byteCode": base64.b64encode(main_cs_bytes).decode("ascii"),
        "precompile": True,
        "delayStart": False,
        "saveResultToVariable": False,
        "saveToVariable": None,
        "references": list(PORTABLE_REFERENCES),
        "id": CORE_CSHARP_SUBACTION_ID,
        "weight": 0.0,
        "type": 99999,
        "parentId": None,
        "enabled": True,
        "index": 0,
    }
    return make_action(CORE_ACTION_ID, "[COUNTER] - Core Engine", [csharp_sub])


def build_settings_config_action() -> dict:
    grp_general = make_group(
        "cfg:general",
        "1. General & Behavior",
        [
            make_set_arg("cfg:default_action", "COUNTER_default_action", "status", 0),
            make_set_arg("cfg:allow_negative", "counterAllowNegative", "true", 1),
            make_set_arg("cfg:delete_confirm_sec", "counterDeleteConfirmSeconds", "60", 2),
        ],
        index=1,
    )
    grp_rights = make_group(
        "cfg:rights",
        "2. Minimum Rights (User, Subscriber, VIP, Moderator, Broadcaster)",
        [
            make_set_arg("cfg:plus_rights", "COUNTER_plus_min_rights", "Moderator", 0),
            make_set_arg("cfg:minus_rights", "COUNTER_minus_min_rights", "Moderator", 1),
            make_set_arg("cfg:set_rights", "COUNTER_set_min_rights", "Moderator", 2),
            make_set_arg("cfg:create_rights", "COUNTER_create_min_rights", "Moderator", 3),
            make_set_arg("cfg:delete_rights", "COUNTER_delete_min_rights", "Moderator", 4),
            make_set_arg("cfg:show_rights", "COUNTER_show_min_rights", "Moderator", 5),
            make_set_arg("cfg:hide_rights", "COUNTER_hide_min_rights", "Moderator", 6),
        ],
        index=2,
    )
    grp_updater = make_group(
        "cfg:updater",
        "3. Update Checker (GitHub Releases)",
        [
            make_set_arg("cfg:check_updates", "counterCheckForUpdates", "true", 0),
            make_set_arg("cfg:update_notify", "counterUpdateNotifyChat", "true", 1),
        ],
        index=3,
    )

    subs = [
        make_comment(
            "cfg:header",
            "Counter System Configuration – Valid Rights: User, Subscriber, VIP, Moderator, Broadcaster",
            index=0,
        ),
        grp_general,
        grp_rights,
        grp_updater,
    ]
    return make_action(SETTINGS_CONFIG_ACTION_ID, "[COUNTER] - Settings - Config", subs)


def build_settings_language_action() -> dict:
    grp_status = make_group(
        "lang:status",
        "1. Status & Visibility",
        [
            make_set_arg("lang:status", "counterMsgStatus", "📊 Counter '%name%' [%category%]: %amount%", 0, auto_type=False),
            make_set_arg("lang:updated", "counterMsgUpdated", "📊 Counter '%name%' [%category%]: %oldAmount% ➔ %newAmount%", 1, auto_type=False),
            make_set_arg("lang:vis", "counterMsgVisibilityChanged", "👁️ Counter '%name%' [%category%] ist jetzt %state%.", 2, auto_type=False),
            make_set_arg("lang:state_vis", "counterMsgStateVisible", "eingeblendet", 3, auto_type=False),
            make_set_arg("lang:state_hid", "counterMsgStateHidden", "ausgeblendet", 4, auto_type=False),
        ],
        index=0,
    )
    grp_mgmt = make_group(
        "lang:mgmt",
        "2. Management (Create / Delete)",
        [
            make_set_arg("lang:created", "counterMsgCreated", "✅ Counter '%name%' erstellt! [Typ: %type% | Kategorie: %category%]", 0, auto_type=False),
            make_set_arg("lang:exists", "counterMsgAlreadyExists", "⚠️ Counter '%name%' [%category%] existiert bereits!", 1, auto_type=False),
            make_set_arg("lang:notfound", "counterMsgNotFound", "❌ Counter '%name%' existiert für die Kategorie '%category%' nicht.", 2, auto_type=False),
            make_set_arg("lang:delconfirm", "counterMsgDeleteConfirm", "⚠️ BIST DU SICHER? Gib '!%name% delete' innerhalb von %seconds%s erneut ein, um den Counter [%category%] zu löschen.", 3, auto_type=False),
            make_set_arg("lang:deleted", "counterMsgDeleted", "🗑️ Counter '%name%' [%category%] wurde endgültig gelöscht.", 4, auto_type=False),
        ],
        index=1,
    )
    grp_errors = make_group(
        "lang:errors",
        "3. Errors & Permissions",
        [
            make_set_arg("lang:denied", "counterMsgPermissionDenied", "❌ %user%, du hast keine Berechtigung für diesen Befehl! (Benötigt: %requiredRight%)", 0, auto_type=False),
            make_set_arg("lang:invalidnum", "counterMsgInvalidNumber", "❌ Ungültige Zahl übergeben.", 1, auto_type=False),
            make_set_arg("lang:neg", "counterMsgNegativeNotAllowed", "❌ Der Counter '%name%' darf nicht negativ werden.", 2, auto_type=False),
            make_set_arg("lang:setsyn", "counterMsgSetSyntax", "ℹ️ Syntax: !%name% = <Wert>", 3, auto_type=False),
            make_set_arg("lang:unknown", "counterMsgUnknownAction", "❓ Unbekannter Befehl '%action%'. Nutze: status, +, -, =, create, delete, show, hide", 4, auto_type=False),
            make_set_arg("lang:error", "counterMsgError", "⚠️ Es ist ein unerwarteter Fehler aufgetreten.", 5, auto_type=False),
        ],
        index=2,
    )
    grp_update = make_group(
        "lang:update",
        "4. Update System",
        [
            make_set_arg("lang:upd_avail", "counterMsgUpdateAvailable", "🔔 Counter System-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%", 0, auto_type=False),
            make_set_arg("lang:upd_ok", "counterMsgUpdateUpToDate", "✅ Counter System ist auf dem neuesten Stand (v%currentVersion%).", 1, auto_type=False),
            make_set_arg("lang:upd_fail", "counterMsgUpdateCheckFailed", "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.", 2, auto_type=False),
            make_set_arg("lang:upd_denied", "counterMsgUpdateDenied", "❌ %user%, nur der Broadcaster darf den Update-Check ausführen!", 3, auto_type=False),
            make_set_arg("lang:upd_dl_ok", "counterMsgUpdateDownloadSuccess", "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.", 4, auto_type=False),
            make_set_arg("lang:upd_dl_file", "counterMsgUpdateDownloadFileOnly", "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).", 5, auto_type=False),
            make_set_arg("lang:upd_dl_fail", "counterMsgUpdateDownloadFailed", "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.", 6, auto_type=False),
            make_set_arg("lang:upd_dl_denied", "counterMsgUpdateDownloadDenied", "❌ %user%, nur der Broadcaster darf das Update herunterladen!", 7, auto_type=False),
        ],
        index=3,
    )

    grp_custom = make_group(
        "lang:custom_root",
        "Custom Language: Only applies when %counterLanguage% is set to 'custom'",
        [grp_status, grp_mgmt, grp_errors, grp_update],
        index=2,
    )

    subs = [
        make_comment(
            "lang:header",
            "Available Built-in Languages: custom, de (German), en (English), es (Spanish), fr (French), pt-br (Portuguese), tr (Turkish), nl (Dutch), pl (Polish)",
            index=0,
        ),
        make_set_arg("lang:selected", "counterLanguage", "de", index=1, auto_type=True),
        grp_custom,
    ]
    return make_action(SETTINGS_LANGUAGE_ACTION_ID, "[COUNTER] - Settings - Language", subs)


def build_import_and_update_packages(main_cs_bytes: bytes, version: str):
    core_action = build_core_action(main_cs_bytes)
    settings_config = build_settings_config_action()
    settings_lang = build_settings_language_action()

    cmd_update = make_command("update", "[COUNTER] Update Check", "!counterUpdate")
    cmd_get_update = make_command("getupdate", "[COUNTER] Update Download", "!counterGetUpdate")
    cmd_example_fail = make_command("example_fail", "[COUNTER] Fail (Example)", "!fail")

    action_update_check = make_action(
        det_id("action:update_check"),
        "[COUNTER] - Update Check",
        [
            make_run_action("upd_chk:lang", SETTINGS_LANGUAGE_ACTION_ID, 0),
            make_run_action("upd_chk:cfg", SETTINGS_CONFIG_ACTION_ID, 1),
            make_exec_csharp_method("upd_chk:exec", "CheckUpdateManual", 2),
        ],
        triggers=[make_cmd_trigger("upd_chk", cmd_update["id"])],
    )

    action_update_download = make_action(
        det_id("action:update_download"),
        "[COUNTER] - Update Download",
        [
            make_run_action("upd_dl:lang", SETTINGS_LANGUAGE_ACTION_ID, 0),
            make_run_action("upd_dl:cfg", SETTINGS_CONFIG_ACTION_ID, 1),
            make_exec_csharp_method("upd_dl:exec", "DownloadUpdate", 2),
        ],
        triggers=[make_cmd_trigger("upd_dl", cmd_get_update["id"])],
    )

    action_startup_update = make_action(
        det_id("action:startup_update"),
        "[COUNTER] - Startup Update Check",
        [
            make_comment(
                "startup:info",
                "Optional: Add trigger 'Core -> System -> Streamer.bot Started' to check for updates automatically on startup.",
                0,
            ),
            make_run_action("startup:lang", SETTINGS_LANGUAGE_ACTION_ID, 1),
            make_run_action("startup:cfg", SETTINGS_CONFIG_ACTION_ID, 2),
            make_exec_csharp_method("startup:exec", "CheckForUpdate", 3),
        ],
        triggers=[],
    )

    grp_override_example = make_group(
        "ex_fail:override",
        "[COUNTER] - Overwrite Rights (Optional Example - Enable to override)",
        [
            make_set_arg("ex_fail:def_act", "COUNTER_default_action", "+", 0),
            make_set_arg("ex_fail:plus_r", "COUNTER_plus_min_rights", "User", 1),
        ],
        index=3,
        color="#FF8800",
        enabled=False,
    )

    action_example_fail = make_action(
        det_id("action:example_fail"),
        "[COUNTER] - Example - Fail",
        [
            make_run_action("ex_fail:lang", SETTINGS_LANGUAGE_ACTION_ID, 0),
            make_run_action("ex_fail:cfg", SETTINGS_CONFIG_ACTION_ID, 1),
            make_comment(
                "ex_fail:hint_override",
                "Duplicate this Action + Command for any new counter (e.g. !deaths, !wins, !aces). Enable the group below to override rights for this counter only.",
                2,
            ),
            grp_override_example,
            make_exec_csharp_method("ex_fail:exec", "Execute", 4),
            make_comment(
                "ex_fail:hint_post",
                "Sub-actions below only run on 'status' or '+/-/=' (not on create/delete/show/hide/error). Available args: %COUNTER_Name%, %COUNTER_Amount%, %COUNTER_Visible%, %COUNTER_Type%, %COUNTER_Category%",
                5,
            ),
        ],
        triggers=[make_cmd_trigger("ex_fail", cmd_example_fail["id"])],
    )

    import_obj = {
        "meta": {
            "name": "Counter System (sbot_counter) - Full Setup",
            "author": "NEoShadow02",
            "version": version,
            "description": "Category-aware Streamer.bot Counter System with 8 languages (+ custom), role permissions, WebSocket events & GitHub Releases auto-updater.",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [
                core_action,
                settings_config,
                settings_lang,
                action_update_check,
                action_update_download,
                action_startup_update,
                action_example_fail,
            ],
            "queues": [],
            "commands": [cmd_update, cmd_get_update, cmd_example_fail],
            "websocketServers": [],
            "websocketClients": [],
            "timers": [],
        },
        "version": 24,
        "exportedFrom": "1.0.7",
        "minimumVersion": "1.0.0-alpha.1",
    }

    update_obj = {
        "meta": {
            "name": "Counter System (sbot_counter) - Safe Core Update",
            "author": "NEoShadow02",
            "version": version,
            "description": "Safe Core-Update: Updates only [COUNTER] - Core Engine while preserving all user Settings, Languages, Commands and Custom Actions.",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [core_action],
            "queues": [],
            "commands": [],
            "websocketServers": [],
            "websocketClients": [],
            "timers": [],
        },
        "version": 24,
        "exportedFrom": "1.0.7",
        "minimumVersion": "1.0.0-alpha.1",
    }

    return import_obj, update_obj


def encode_sb(obj: dict) -> str:
    json_bytes = json.dumps(obj, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    payload = b"SBAE" + gzip.compress(json_bytes, compresslevel=9, mtime=0)
    sb_str = base64.b64encode(payload).decode("ascii")
    if not sb_str.startswith("U0JBRR+LCAAAAAAA"):
        raise AssertionError(f"Encoded .sb does not start with U0JBRR+LCAAAAAAA: {sb_str[:24]}")
    return sb_str


def decode_sb(sb_str: str) -> dict:
    raw = base64.b64decode(sb_str.strip())
    if raw[:4] != b"SBAE":
        raise AssertionError("Missing SBAE magic header")
    return json.loads(gzip.decompress(raw[4:]).decode("utf-8"))


def verify_package(name: str, sb_str: str, expected_cs_bytes: bytes, expected_version: str):
    if not sb_str.startswith("U0JBRR+LCAAAAAAA"):
        raise AssertionError(f"{name}: missing deterministic U0JBRR+LCAAAAAAA prefix")

    obj = decode_sb(sb_str)
    assert obj.get("version") == 24, f"{name}: version != 24"
    assert obj.get("exportedFrom") == "1.0.7", f"{name}: exportedFrom mismatch"
    assert obj.get("minimumVersion") == "1.0.0-alpha.1", f"{name}: minimumVersion mismatch"
    assert obj["meta"]["version"] == expected_version, f"{name}: meta.version mismatch"

    data = obj["data"]
    action_ids = {a["id"] for a in data["actions"]}
    cmd_ids = {c["id"] for c in data["commands"]}
    queue_ids = {q["id"] for q in data["queues"]} | {DEFAULT_QUEUE_ID}
    timer_ids = {t["id"] for t in data["timers"]}
    csharp_ids = set()

    def collect_csharp(subs):
        for s in subs:
            if s.get("type") == 99999:
                csharp_ids.add(s["id"])
                decoded_cs = base64.b64decode(s["byteCode"])
                assert decoded_cs == expected_cs_bytes, f"{name}: byteCode != main.cs"
                assert s["references"] == PORTABLE_REFERENCES, f"{name}: non-portable references"
            if s.get("subActions"):
                collect_csharp(s["subActions"])

    for a in data["actions"]:
        assert a["queue"] in queue_ids, f"{name}: dangling queue {a['queue']}"
        collect_csharp(a["subActions"])

    def check_refs(subs):
        for s in subs:
            t = s.get("type")
            if t == 4:
                assert s["actionId"] in action_ids, f"{name}: dangling actionId {s['actionId']}"
            elif t == 99998:
                assert s["executeCodeId"] in csharp_ids, f"{name}: dangling executeCodeId {s['executeCodeId']}"
            if s.get("subActions"):
                check_refs(s["subActions"])

    for a in data["actions"]:
        for tr in a.get("triggers", []):
            if tr.get("type") == 401:
                assert tr["commandId"] in cmd_ids, f"{name}: dangling commandId {tr['commandId']}"
            elif tr.get("type") == 701:
                assert tr["timerId"] in timer_ids, f"{name}: dangling timerId {tr['timerId']}"
        check_refs(a["subActions"])

    # Secret & PII scan on decoded JSON (skip C# code itself for the literal "Bearer " header construction)
    decoded_no_code = json.dumps(obj, ensure_ascii=False)
    for pat in FORBIDDEN_PATTERNS:
        if pat == r"Bearer ":
            # Only flag Bearer outside byteCode
            obj_copy = json.loads(decoded_no_code)
            for a in obj_copy["data"]["actions"]:
                for s in a["subActions"]:
                    if s.get("type") == 99999:
                        s["byteCode"] = ""
            if re.search(pat, json.dumps(obj_copy, ensure_ascii=False)):
                raise AssertionError(f"{name}: forbidden pattern '{pat}' found in metadata/actions!")
        else:
            if re.search(pat, decoded_no_code):
                raise AssertionError(f"{name}: forbidden pattern '{pat}' found!")

    assert CORE_ACTION_ID in action_ids, f"{name}: missing CORE_ACTION_ID"
    assert CORE_CSHARP_SUBACTION_ID in csharp_ids, f"{name}: missing CORE_CSHARP_SUBACTION_ID"
    return obj


def sync_readme(import_sb: str):
    if not README_PATH.exists():
        return
    content = README_PATH.read_text(encoding="utf-8")
    pattern = re.compile(
        r"(<!-- IMPORT_SB_START -->\s*```text\s*)(.*?)(\s*```\s*<!-- IMPORT_SB_END -->)",
        re.DOTALL,
    )
    if not pattern.search(content):
        print("WARN: README.md has no IMPORT_SB_START/END markers; skipping sync.")
        return
    updated = pattern.sub(lambda m: m.group(1) + import_sb + m.group(3), content)
    if updated != content:
        README_PATH.write_text(updated, encoding="utf-8")
        print("Updated inline import.sb block in README.md.")
    # Verify exact match
    m = pattern.search(README_PATH.read_text(encoding="utf-8"))
    assert m and m.group(2).strip() == import_sb, "README.md import block mismatch!"


def main():
    main_cs_bytes = MAIN_CS_PATH.read_bytes()
    main_cs_text = main_cs_bytes.decode("utf-8")
    version = extract_script_version(main_cs_text)

    import_obj, update_obj = build_import_and_update_packages(main_cs_bytes, version)
    import_sb = encode_sb(import_obj)
    update_sb = encode_sb(update_obj)

    IMPORT_SB_PATH.write_text(import_sb + "\n", encoding="ascii")
    UPDATE_SB_PATH.write_text(update_sb + "\n", encoding="ascii")

    verify_package("import.sb", import_sb, main_cs_bytes, version)
    verify_package("update.sb", update_sb, main_cs_bytes, version)

    # Verify update.sb strictly contains ONLY the Core Engine action
    upd_decoded = decode_sb(update_sb)
    assert len(upd_decoded["data"]["actions"]) == 1, "update.sb must contain exactly 1 action"
    assert len(upd_decoded["data"]["commands"]) == 0, "update.sb must contain 0 commands"
    assert len(upd_decoded["data"]["timers"]) == 0, "update.sb must contain 0 timers"
    assert len(upd_decoded["data"]["queues"]) == 0, "update.sb must contain 0 queues"

    sync_readme(import_sb)

    print(f"OK: Built & verified import.sb ({len(import_sb)} chars) and update.sb ({len(update_sb)} chars) for v{version}.")


if __name__ == "__main__":
    main()
