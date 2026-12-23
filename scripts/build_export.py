#!/usr/bin/env python3
"""
Deterministic Dual-Package Exporter & Verifier for sbot_counter (Streamer.bot v1.0.7+).
Generates:
  - import.sb : Full Initial Setup (Core Engine, Settings - Open GUI,
                Update Check/Download/Startup Actions, Example !fail Counter Action)
  - update.sb : Safe Core-Update (Core Engine action only, identical GUIDs)

Also verifies XAML well-formedness, StaticResource keys, FindName vs x:Name parity,
CS0104 System.Windows.Shapes safety, structural integrity, GUID parity, byte-for-byte
C# sync, PII/secret scan, and README.md inline import block sync.
"""

import argparse
import base64
import gzip
import hashlib
import json
import pathlib
import re
import sys
import uuid
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parent.parent
MAIN_CS_PATH = ROOT / "main.cs"
IMPORT_SB_PATH = ROOT / "import.sb"
UPDATE_SB_PATH = ROOT / "update.sb"
SHA256SUMS_PATH = ROOT / "SHA256SUMS"
README_PATH = ROOT / "README.md"
CATALOG_JSON_PATH = ROOT / "plugin.catalog.json"

NAMESPACE_UUID = uuid.UUID("7f3b9a6c-4e1a-4c9d-9a21-5b07c00a7e01")

# Preserved GUIDs from original sbot_counter export (prevents duplicates on re-import)
CORE_ACTION_ID = "674b6e48-f1fd-4746-a7e3-65e1b6a6324d"
CORE_CSHARP_SUBACTION_ID = "723bc3fa-579e-4f95-9930-754492520cc1"
DEFAULT_QUEUE_ID = "00000000-0000-0000-0000-000000000000"

PORTABLE_REFERENCES = [
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscorlib.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll",
    r".\Newtonsoft.Json.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll",
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll",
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


def extract_settings_xaml(cs_text: str) -> str:
    m = re.search(
        r'BuildSettingsXaml\s*\(\s*\)\s*\{\s*return\s*@"(<Window[\s\S]*?</Window>)"\s*;\s*\}',
        cs_text,
    )
    if not m:
        raise AssertionError("Could not extract BuildSettingsXaml() verbatim string from main.cs")
    return m.group(1).replace('""', '"')


def verify_xaml_and_cs(cs_text: str):
    if re.search(r"^\s*using\s+System\.Windows\.Shapes\s*;", cs_text, re.MULTILINE):
        raise AssertionError("Forbidden 'using System.Windows.Shapes;' detected (causes CS0104 Path collision)")

    xaml_text = extract_settings_xaml(cs_text)
    try:
        root = ET.fromstring(xaml_text)
    except ET.ParseError as ex:
        raise AssertionError(f"XAML in BuildSettingsXaml() is not well-formed XML: {ex}")

    x_ns = "{http://schemas.microsoft.com/winfx/2006/xaml}"
    defined_keys = set()
    defined_names = set()
    referenced_resources = set()

    for elem in root.iter():
        k = elem.attrib.get(f"{x_ns}Key")
        if k:
            defined_keys.add(k)
        n = elem.attrib.get(f"{x_ns}Name")
        if n:
            defined_names.add(n)
        for val in elem.attrib.values():
            for res_name in re.findall(r"\{StaticResource\s+([A-Za-z0-9_]+)\}", val):
                referenced_resources.add(res_name)

    missing_keys = sorted(referenced_resources - defined_keys)
    if missing_keys:
        raise AssertionError(f"XAML references undefined StaticResource key(s): {missing_keys}")

    find_names = set(re.findall(r'win\.FindName\(\s*"([^"]+)"\s*\)', cs_text))
    missing_names = sorted(find_names - defined_names)
    if missing_names:
        raise AssertionError(f"C# win.FindName() references missing x:Name(s) in XAML: {missing_names}")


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


def make_command(key: str, name: str, cmd: str, group: str = "[sbot_counter] Counter", enabled: bool = True) -> dict:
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


def make_test_trigger(key: str, enabled: bool = True) -> dict:
    return {
        "variables": {},
        "id": det_id(f"trig:{key}"),
        "type": 702,
        "enabled": enabled,
        "exclusions": [],
    }


def make_action(action_id: str, name: str, sub_actions: list, triggers: list = None, group: str = "[sbot_counter] Counter - Core") -> dict:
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
        "description": "Counter System Core Engine & WPF Settings GUI (C# 7.3 / .NET 4.8)",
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
    return make_action(CORE_ACTION_ID, "[Counter] - Core - Main Engine", [csharp_sub], group="[sbot_counter] Counter - Core")


def build_import_and_update_packages(main_cs_bytes: bytes, version: str):
    core_action = build_core_action(main_cs_bytes)

    action_settings_gui = make_action(
        det_id("action:settings_open_gui"),
        "[Counter] - Settings GUI - Open GUI",
        [
            make_exec_csharp_method("settings_gui:exec", "OpenSettingsGui", 0),
        ],
        triggers=[make_test_trigger("settings_gui:test", enabled=True)],
        group="[sbot_counter] Counter - Settings GUI",
    )

    cmd_update = make_command("update", "[COUNTER] Update Check", "!counterUpdate")
    cmd_get_update = make_command("getupdate", "[COUNTER] Update Download", "!counterGetUpdate")
    cmd_example_fail = make_command("example_fail", "[COUNTER] Fail (Example)", "!fail")

    action_update_check = make_action(
        det_id("action:update_check"),
        "[Counter] - Core - Update Check (!counterUpdate)",
        [
            make_exec_csharp_method("upd_chk:exec", "CheckUpdateManual", 0),
        ],
        triggers=[make_cmd_trigger("upd_chk", cmd_update["id"])],
        group="[sbot_counter] Counter - Core",
    )

    action_update_download = make_action(
        det_id("action:update_download"),
        "[Counter] - Core - Update Download (!counterGetUpdate)",
        [
            make_exec_csharp_method("upd_dl:exec", "DownloadUpdate", 0),
        ],
        triggers=[make_cmd_trigger("upd_dl", cmd_get_update["id"])],
        group="[sbot_counter] Counter - Core",
    )

    action_startup_update = make_action(
        det_id("action:startup_update"),
        "[Counter] - Core - Startup Update Check",
        [
            make_comment(
                "startup:info",
                "Optional: Add trigger 'Core -> System -> Streamer.bot Started' to check for updates automatically on startup.",
                0,
            ),
            make_exec_csharp_method("startup:exec", "CheckForUpdate", 1),
        ],
        triggers=[],
        group="[sbot_counter] Counter - Core",
    )

    grp_override_example = make_group(
        "ex_fail:override",
        "[COUNTER] - Overwrite Rights (Optional Example - Enable to override)",
        [
            make_set_arg("ex_fail:def_act", "COUNTER_default_action", "+", 0),
            make_set_arg("ex_fail:plus_r", "COUNTER_plus_min_rights", "User", 1),
        ],
        index=1,
        color="#FF8800",
        enabled=False,
    )

    action_example_fail = make_action(
        det_id("action:example_fail"),
        "[Counter] - Fail",
        [
            make_comment(
                "ex_fail:hint_override",
                "Duplicate this Action + Command for any new counter (e.g. !deaths, !wins, !aces). Enable the group below to override rights for this counter only.",
                0,
            ),
            grp_override_example,
            make_exec_csharp_method("ex_fail:exec", "Execute", 2),
            make_comment(
                "ex_fail:hint_post",
                "Sub-actions below only run on 'status' or '+/-/=' (not on create/delete/show/hide/error). Available args: %COUNTER_Name%, %COUNTER_Amount%, %COUNTER_Visible%, %COUNTER_Type%, %COUNTER_Category%",
                3,
            ),
        ],
        triggers=[make_cmd_trigger("ex_fail", cmd_example_fail["id"])],
        group="[sbot_counter] Counter - Examples",
    )

    import_obj = {
        "meta": {
            "name": "Counter System (sbot_counter) - Full Setup",
            "author": "NEoShadow02",
            "version": version,
            "description": "Category-aware Streamer.bot Counter System with WPF Dark-Mode Settings GUI, 8 languages (+ custom), role permissions, WebSocket events & Dual-Channel GitHub auto-updater.",
            "autoRunAction": None,
            "minimumVersion": None,
        },
        "data": {
            "actions": [
                core_action,
                action_settings_gui,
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


def verify_package(name: str, sb_str: str, expected_cs_bytes: bytes, expected_version: str, is_update_only: bool):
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

    if is_update_only:
        assert len(data["actions"]) == 1, f"{name}: update.sb must contain exactly 1 action"
        assert len(data["commands"]) == 0, f"{name}: update.sb must contain 0 commands"
        assert len(data["timers"]) == 0, f"{name}: update.sb must contain 0 timers"
        assert len(data["queues"]) == 0, f"{name}: update.sb must contain 0 queues"
    else:
        gui_actions = [a for a in data["actions"] if a.get("name") == "[Counter] - Settings GUI - Open GUI"]
        assert len(gui_actions) == 1, f"{name}: missing '[Counter] - Settings GUI - Open GUI' action"
        gui_trigs = gui_actions[0].get("triggers", [])
        assert any(t.get("type") == 702 and t.get("enabled") is True for t in gui_trigs), (
            f"{name}: Open GUI action missing enabled test trigger (type 702)"
        )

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
        assert isinstance(a.get("collapsedGroups"), list), f"{name}: action '{a.get('name')}' missing collapsedGroups[]"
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

    decoded_no_code = json.dumps(obj, ensure_ascii=False)
    for pat in FORBIDDEN_PATTERNS:
        if pat == r"Bearer ":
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


def sync_catalog(version: str):
    if not CATALOG_JSON_PATH.exists() or not version:
        return
    data = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
    if data.get("version") != version:
        data["version"] = version
        CATALOG_JSON_PATH.write_text(
            json.dumps(data, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
            newline="\n",
        )
        print(f"Synced plugin.catalog.json version -> {version}.")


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
    m = pattern.search(README_PATH.read_text(encoding="utf-8"))
    assert m and m.group(2).strip() == import_sb, "README.md import block mismatch!"


def main():
    parser = argparse.ArgumentParser(description="Build and verify sbot_counter .sb packages")
    parser.add_argument("--verify", action="store_true", help="Only verify existing packages without overwriting")
    args = parser.parse_args()

    main_cs_bytes = MAIN_CS_PATH.read_bytes()
    main_cs_text = main_cs_bytes.decode("utf-8")
    version = extract_script_version(main_cs_text)

    verify_xaml_and_cs(main_cs_text)

    if args.verify:
        import_sb = IMPORT_SB_PATH.read_text(encoding="ascii").strip()
        update_sb = UPDATE_SB_PATH.read_text(encoding="ascii").strip()
        verify_package("import.sb", import_sb, main_cs_bytes, version, is_update_only=False)
        verify_package("update.sb", update_sb, main_cs_bytes, version, is_update_only=True)
        if CATALOG_JSON_PATH.exists():
            catalog = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
            assert catalog.get("version") == version, f"plugin.catalog.json version ({catalog.get('version')}) != ScriptVersion ({version})"
        content = README_PATH.read_text(encoding="utf-8")
        m = re.search(r"<!-- IMPORT_SB_START -->\s*```text\s*(.*?)\s*```\s*<!-- IMPORT_SB_END -->", content, re.DOTALL)
        assert m and m.group(1).strip() == import_sb, "README.md import block mismatch!"
        print(f"OK: Verified XAML, import.sb ({len(import_sb)} chars), update.sb ({len(update_sb)} chars), and README.md for v{version}.")
        return

    import_obj, update_obj = build_import_and_update_packages(main_cs_bytes, version)
    import_sb = encode_sb(import_obj)
    update_sb = encode_sb(update_obj)

    IMPORT_SB_PATH.write_text(import_sb + "\n", encoding="ascii", newline="\n")
    UPDATE_SB_PATH.write_text(update_sb + "\n", encoding="ascii", newline="\n")

    import_sha = hashlib.sha256(IMPORT_SB_PATH.read_bytes()).hexdigest()
    update_sha = hashlib.sha256(UPDATE_SB_PATH.read_bytes()).hexdigest()
    SHA256SUMS_PATH.write_text(f"{import_sha}  import.sb\n{update_sha}  update.sb\n", encoding="ascii", newline="\n")

    verify_package("import.sb", import_sb, main_cs_bytes, version, is_update_only=False)
    verify_package("update.sb", update_sb, main_cs_bytes, version, is_update_only=True)

    sync_catalog(version)
    sync_readme(import_sb)

    print(f"OK: Built & verified import.sb ({len(import_sb)} chars), update.sb ({len(update_sb)} chars), and SHA256SUMS for v{version}.")


if __name__ == "__main__":
    main()
