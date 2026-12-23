# (c) Meta Platforms, Inc. and affiliates. Confidential and proprietary.

import json
import plistlib
import tempfile
import unittest
from pathlib import Path
from subprocess import CalledProcessError, TimeoutExpired
from unittest.mock import patch

from run_ios_init_smoke import (
    BUNDLE_ID,
    ConsoleLines,
    coordinates,
    InitObservation,
    install,
    PREFIX,
    publish,
    run_command,
    SmokeFailure,
)


def record(sequence: int, event: str, **changes: object) -> bytes:
    fields: dict[str, object] = {
        "v": 1,
        "boot": "a" * 32,
        "seq": sequence,
        "scene": "MainMenu",
        "epoch": 1,
        "attempt": int(sequence > 1),
        "event": event,
        "initialized": event == "init_complete",
        "logged_in": False,
    }
    fields.update(changes)
    return PREFIX + json.dumps(fields).encode()


class InitObservationTest(unittest.TestCase):
    def test_single_matching_callback_passes(self) -> None:
        observer = InitObservation()
        observer.consume(b"unrelated application output")
        observer.consume(b"log timestamp: " + record(1, "ready"))
        observer.arm()
        observer.consume(record(2, "init_clicked"))
        observer.consume(record(3, "unity_shown"))
        self.assertEqual(observer.phase, "waiting_for_callback")
        observer.consume(record(4, "init_complete"))
        self.assertEqual(observer.phase, "callback_verified")

    def test_callback_cannot_substitute_for_tap_or_click(self) -> None:
        observer = InitObservation()
        observer.consume(record(1, "ready"))
        observer.arm()
        with self.assertRaisesRegex(SmokeFailure, "unexpected_observer_event"):
            observer.consume(record(2, "init_complete"))

    def test_bad_callback_fails_closed(self) -> None:
        bad_callbacks = (
            ("authenticated", {"logged_in": True}),
            ("not_initialized", {"initialized": False}),
            ("wrong_boot", {"boot": "b" * 32}),
            ("wrong_epoch", {"epoch": 2}),
            ("wrong_scene", {"scene": "other"}),
            ("wrong_attempt", {"attempt": 2}),
            ("wrong_sequence", {"seq": 4}),
            ("type_coercion", {"epoch": True}),
        )
        for case, changes in bad_callbacks:
            with self.subTest(case=case):
                observer = InitObservation()
                observer.consume(record(1, "ready"))
                observer.arm()
                observer.consume(record(2, "init_clicked"))
                with self.assertRaises(SmokeFailure):
                    observer.consume(record(3, "init_complete", **changes))

    def test_schema_excludes_raw_values_and_duplicate_fields(self) -> None:
        observer = InitObservation()
        with self.assertRaisesRegex(SmokeFailure, "unexpected_observer_schema"):
            observer.consume(record(1, "ready", unexpected="not allowed"))
        with self.assertRaisesRegex(SmokeFailure, "duplicate_record_field"):
            observer.consume(record(1, "ready")[:-1] + b',"v":1}')

    def test_malformed_record_does_not_expose_payload(self) -> None:
        observer = InitObservation()
        with self.assertRaisesRegex(
            SmokeFailure, "^malformed_observer_record$"
        ) as failure:
            observer.consume(PREFIX + b"private value that is not valid JSON")
        self.assertTrue(failure.exception.__suppress_context__)
        self.assertIsNone(failure.exception.__cause__)

    def test_second_tap_is_never_armed(self) -> None:
        observer = InitObservation()
        observer.consume(record(1, "ready"))
        observer.arm()
        with self.assertRaisesRegex(SmokeFailure, "unexpected_tap_request"):
            observer.arm()


class ConsoleLinesTest(unittest.TestCase):
    def test_console_chunks_are_reassembled(self) -> None:
        reader = ConsoleLines()
        self.assertEqual(reader.feed(b"foo"), [])
        self.assertEqual(reader.feed(b"bar\noth"), [b"foobar"])
        self.assertEqual(reader.feed(b"er\n"), [b"other"])

    def test_unterminated_callback_is_delivered_once_at_end_of_stream(self) -> None:
        reader = ConsoleLines()
        observer = InitObservation()
        for line in reader.feed(record(1, "ready") + b"\n"):
            observer.consume(line)
        observer.arm()
        for line in reader.feed(record(2, "init_clicked") + b"\n"):
            observer.consume(line)

        self.assertEqual(reader.feed(record(3, "init_complete")), [])
        self.assertEqual(observer.phase, "waiting_for_callback")
        for line in reader.finish():
            observer.consume(line)
        self.assertEqual(observer.phase, "callback_verified")
        self.assertEqual(reader.finish(), [])

    def test_line_and_total_budgets_fail_closed(self) -> None:
        with patch("run_ios_init_smoke.MAX_LINE_BYTES", 3):
            reader = ConsoleLines()
            reader.feed(b"ab")
            with self.assertRaisesRegex(SmokeFailure, "console_line_limit"):
                reader.feed(b"cd\n")
        with patch("run_ios_init_smoke.MAX_CONSOLE_BYTES", 4):
            reader = ConsoleLines()
            reader.feed(b"abc\n")
            with self.assertRaisesRegex(SmokeFailure, "console_byte_limit"):
                reader.feed(b"d")


class InstallTest(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.app = Path(directory.name)
        self.plist = self.app / "Info.plist"
        self.plist.write_bytes(
            plistlib.dumps(
                {
                    "CFBundleIdentifier": BUNDLE_ID,
                    "CFBundleSupportedPlatforms": ["iPhoneSimulator"],
                }
            )
        )

    def test_existing_app_is_not_overwritten(self) -> None:
        installed = json.dumps({"bundle_id": BUNDLE_ID}).encode() + b"\n"
        with patch("run_ios_init_smoke.run_command", return_value=installed) as command:
            with self.assertRaisesRegex(SmokeFailure, "app_already_installed"):
                install("owned-simulator", self.app)
            self.assertEqual(command.call_count, 1)

    def test_unrelated_apps_do_not_block_install(self) -> None:
        installed = b"\n".join(
            json.dumps(entry).encode()
            for entry in (
                {"bundle_id": BUNDLE_ID + ".other"},
                {"bundle_id": "com.example.app", "name": BUNDLE_ID},
            )
        )
        for output in (b"", installed):
            with self.subTest(output=output):
                with patch(
                    "run_ios_init_smoke.run_command", return_value=output
                ) as command:
                    install("owned-simulator", self.app)
                self.assertEqual(command.call_count, 2)
                self.assertEqual(command.call_args.args[0][1], "install")

    def test_unreadable_app_list_does_not_allow_install(self) -> None:
        for output in (b"unrecognized tool output", b'{"name":"missing bundle id"}'):
            with self.subTest(output=output):
                with patch(
                    "run_ios_init_smoke.run_command", return_value=output
                ) as command:
                    with self.assertRaisesRegex(
                        SmokeFailure, "^invalid_installed_app_list$"
                    ):
                        install("owned-simulator", self.app)
                self.assertEqual(command.call_count, 1)

    def test_missing_or_invalid_plist_does_not_query_idb(self) -> None:
        self.plist.unlink()
        for contents in (None, b"not a plist", b'<?xml version="1.0"?><plist><dict>'):
            with self.subTest(contents=contents):
                if contents is not None:
                    self.plist.write_bytes(contents)
                with patch("run_ios_init_smoke.run_command") as command:
                    with self.assertRaisesRegex(SmokeFailure, "^invalid_app_plist$"):
                        install("owned-simulator", self.app)
                command.assert_not_called()


class SmokeHelpersTest(unittest.TestCase):
    def test_failed_idb_commands_do_not_expose_tool_details(self) -> None:
        command = ["idb", "private argument"]
        for error, reason in (
            (TimeoutExpired(command, 15), "idb_timeout"),
            (CalledProcessError(1, command), "idb_command_failed"),
            (FileNotFoundError("private path"), "idb_command_failed"),
        ):
            with self.subTest(error=type(error).__name__):
                with patch("run_ios_init_smoke.subprocess.run", side_effect=error):
                    with self.assertRaises(SmokeFailure) as failure:
                        run_command(command, 15, capture=True)
                self.assertEqual(str(failure.exception), reason)
                self.assertTrue(failure.exception.__suppress_context__)
                self.assertIsNone(failure.exception.__cause__)

    def test_state_write_failure_uses_fixed_reason(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            run_dir = Path(directory)
            (run_dir / "state.json").mkdir()
            for path in (run_dir / "missing", run_dir):
                with self.subTest(path=path):
                    with self.assertRaisesRegex(SmokeFailure, "^state_write_failed$"):
                        publish(path, "failed")

    def test_invalid_coordinates_are_rejected(self) -> None:
        for request in (b"1 2", b"-1 2\n", b"12345 2\n", b"1 2 3\n"):
            with self.subTest(request=request):
                with self.assertRaisesRegex(SmokeFailure, "^invalid_tap_coordinates$"):
                    coordinates(request)
