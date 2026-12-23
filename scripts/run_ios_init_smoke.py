#!/usr/bin/env fbpython
# (c) Meta Platforms, Inc. and affiliates. Confidential and proprietary.

"""Observer and install prerequisites for the FBUnitySDK iOS smoke test."""

import json
import plistlib
import re
import subprocess
from pathlib import Path
from xml.parsers.expat import ExpatError

BUNDLE_ID = "com.facebook.internal.sdk.samples.UnitySDKSimulator"
PREFIX = b"UNITY_SDK_INIT_V1 "
FIELDS = set("v boot seq scene epoch attempt event initialized logged_in".split())
MAX_CONSOLE_BYTES = 16 * 1024 * 1024
MAX_LINE_BYTES = 4096


class SmokeFailure(Exception):
    """Use fixed messages only; app and tool output can contain sensitive values."""


def unique_fields(pairs: list[tuple[str, object]]) -> dict[str, object]:
    result = dict(pairs)
    if len(result) != len(pairs):
        raise SmokeFailure("duplicate_record_field")
    return result


def read_record(line: bytes) -> dict[str, object] | None:
    _, prefix, payload = line.partition(PREFIX)
    if not prefix:
        return None
    try:
        record = json.loads(payload, object_pairs_hook=unique_fields)
    except (ValueError, RecursionError):
        raise SmokeFailure("malformed_observer_record") from None
    if not isinstance(record, dict) or set(record) != FIELDS:
        raise SmokeFailure("unexpected_observer_schema")
    for key in ("v", "seq", "epoch", "attempt"):
        if type(record[key]) is not int:
            raise SmokeFailure("unexpected_observer_schema")
    for key in ("boot", "scene", "event"):
        if not isinstance(record[key], str):
            raise SmokeFailure("unexpected_observer_schema")
    if type(record["initialized"]) is not bool or record["logged_in"] is not False:
        raise SmokeFailure("unexpected_sdk_state")
    if not re.fullmatch(r"[0-9a-f]{32}", record["boot"]):
        raise SmokeFailure("invalid_boot_identifier")
    return record


class InitObservation:
    def __init__(self) -> None:
        self.phase = "waiting_for_main_menu"
        self.sequence = 0
        self.boot: object = None

    def arm(self) -> None:
        if self.phase != "ready_for_tap":
            raise SmokeFailure("unexpected_tap_request")
        self.phase = "waiting_for_click"

    def consume(self, line: bytes) -> None:
        record = read_record(line)
        if record is None:
            return
        if record["v"] != 1 or record["scene"] != "MainMenu" or record["epoch"] != 1:
            raise SmokeFailure("wrong_scene_or_epoch")
        next_sequence = self.sequence + 1
        if record["seq"] != next_sequence or next_sequence >= 512:
            raise SmokeFailure("unexpected_event_sequence")
        if self.boot is not None and self.boot != record["boot"]:
            raise SmokeFailure("app_restarted")
        self.boot = record["boot"]
        self.sequence = next_sequence
        self.update_phase(record)

    def update_phase(self, record: dict[str, object]) -> None:
        event = record["event"]
        sdk_state = (record["attempt"], record["initialized"])
        if (
            self.phase == "waiting_for_main_menu"
            and event == "ready"
            and sdk_state == (0, False)
        ):
            self.phase = "ready_for_tap"
        elif (
            self.phase == "waiting_for_click"
            and event == "init_clicked"
            and sdk_state == (1, False)
        ):
            self.phase = "waiting_for_callback"
        elif (
            self.phase == "waiting_for_callback"
            and event == "init_complete"
            and sdk_state == (1, True)
        ):
            self.phase = "callback_verified"
        elif event in ("unity_shown", "unity_hidden"):
            if self.phase == "waiting_for_callback" and sdk_state == (1, False):
                return
            if self.phase == "callback_verified" and sdk_state == (1, True):
                return
            raise SmokeFailure("unexpected_visibility_state")
        else:
            raise SmokeFailure("unexpected_observer_event")


class ConsoleLines:
    def __init__(self) -> None:
        self.pending = b""
        self.total = 0

    def feed(self, chunk: bytes) -> list[bytes]:
        self.total += len(chunk)
        if self.total > MAX_CONSOLE_BYTES:
            raise SmokeFailure("console_byte_limit")
        *lines, self.pending = (self.pending + chunk).split(b"\n")
        if len(self.pending) > MAX_LINE_BYTES or any(
            len(line) > MAX_LINE_BYTES for line in lines
        ):
            raise SmokeFailure("console_line_limit")
        return lines

    def finish(self) -> list[bytes]:
        """Drain the final unterminated line at end of stream."""
        pending = self.pending
        self.pending = b""
        return [pending] if pending else []


def publish(run_dir: Path, status: str, reason: str = "") -> None:
    temporary = run_dir / "state.tmp"
    try:
        temporary.write_text(json.dumps({"status": status, "reason": reason}) + "\n")
        temporary.replace(run_dir / "state.json")
    except OSError:
        raise SmokeFailure("state_write_failed") from None


def idb(udid: str, command: list[str], *args: str) -> list[str]:
    return [
        "idb",
        *command,
        "--udid",
        udid,
        "--reason",
        "FBUnitySDK init smoke test",
        *args,
    ]


def run_command(command: list[str], timeout: int, capture: bool = False) -> bytes:
    try:
        result = subprocess.run(
            command,
            stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE if capture else subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            timeout=timeout,
            check=True,
        )
    except subprocess.TimeoutExpired:
        raise SmokeFailure("idb_timeout") from None
    except (OSError, subprocess.CalledProcessError):
        raise SmokeFailure("idb_command_failed") from None
    return result.stdout if capture else b""


def require_fresh_lease(installed: bytes) -> None:
    # idb list-apps --json prints one JSON object per installed app.
    for line in installed.splitlines():
        try:
            entry = json.loads(line)
        except (ValueError, RecursionError):
            raise SmokeFailure("invalid_installed_app_list") from None
        bundle_id = entry.get("bundle_id") if isinstance(entry, dict) else None
        if not isinstance(bundle_id, str) or not bundle_id:
            raise SmokeFailure("invalid_installed_app_list")
        if bundle_id == BUNDLE_ID:
            raise SmokeFailure("app_already_installed_lease_must_be_fresh")


def install(udid: str, app: Path) -> None:
    try:
        app = app.resolve()
        with (app / "Info.plist").open("rb") as plist:
            info = plistlib.load(plist)
    except (OSError, ValueError, ExpatError, IndexError, AttributeError, RuntimeError):
        raise SmokeFailure("invalid_app_plist") from None
    if not isinstance(info, dict) or info.get("CFBundleIdentifier") != BUNDLE_ID:
        raise SmokeFailure("wrong_app_bundle")
    if info.get("CFBundleSupportedPlatforms") != ["iPhoneSimulator"]:
        raise SmokeFailure("not_a_simulator_app")
    installed = run_command(idb(udid, ["list-apps"], "--json"), 15, capture=True)
    require_fresh_lease(installed)
    run_command(idb(udid, ["install"], str(app)), 90)


def coordinates(request: bytes) -> tuple[str, str]:
    match = re.fullmatch(rb"([0-9]{1,4}) ([0-9]{1,4})\n", request)
    if match is None:
        raise SmokeFailure("invalid_tap_coordinates")
    x, y = match.groups()
    return x.decode(), y.decode()
