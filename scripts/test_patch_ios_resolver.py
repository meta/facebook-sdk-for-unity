# Copyright (c) Meta Platforms, Inc. and affiliates.

import io
import tarfile
import tempfile
import unittest
import uuid
from pathlib import Path
from unittest import mock

import patch_ios_resolver as resolver


class ResolverPackageTest(unittest.TestCase):
    def make_package(self, include_dll=True):
        files = {}
        paths = [resolver.MANIFEST_PATH, resolver.PDB_PATH, "Assets/OtherPlugin.dll"]
        if include_dll:
            paths.append(resolver.DLL_PATH)
        for number, path in enumerate(paths, start=1):
            asset_id = uuid.UUID(int=number).hex
            files[f"{asset_id}/pathname"] = path.encode()
            files[f"{asset_id}/asset.meta"] = (
                f"guid: {asset_id}\nlabels:\n- gvh_version-1.2.188\n"
                f"- gvhp_exportpath-{path.removeprefix('Assets/')}\n"
            ).encode()
            files[f"{asset_id}/asset"] = b"unchanged asset"
            if path == resolver.MANIFEST_PATH:
                files[f"{asset_id}/asset"] = (
                    f"{resolver.DLL_PATH}\n{resolver.PDB_PATH}\nAssets/OtherPlugin.dll\n"
                ).encode()
        package = io.BytesIO()
        with tarfile.open(fileobj=package, mode="w:gz") as archive:
            for name, content in files.items():
                entry = tarfile.TarInfo(name)
                entry.size = len(content)
                archive.addfile(entry, io.BytesIO(content))
        return package.getvalue()

    def test_rebuilt_dll_has_distinct_guid_and_higher_version(self):
        rebuilt = resolver.rebuild_package(self.make_package(), b"rebuilt DLL")
        contents, paths = resolver.package_assets(rebuilt)
        dll_path = resolver.DLL_PATH.replace(
            resolver.UPSTREAM_VERSION, resolver.PATCH_VERSION
        )
        asset_id = next(key for key, path in paths.items() if path == dll_path)
        self.assertNotEqual(uuid.UUID(int=4).hex, asset_id)
        self.assertEqual(b"rebuilt DLL", contents[f"{asset_id}/asset"])
        metadata = contents[f"{asset_id}/asset.meta"].decode()
        self.assertIn(f"guid: {asset_id}", metadata)
        self.assertIn("gvh_version-1.2.188.1", metadata)
        self.assertIn("gvhp_exportpath-" + dll_path.removeprefix("Assets/"), metadata)
        self.assertNotIn(resolver.DLL_PATH, paths.values())

    def test_manifest_tracks_rebuilt_dll_without_stale_symbols(self):
        rebuilt = resolver.rebuild_package(self.make_package(), b"rebuilt DLL")
        contents, paths = resolver.package_assets(rebuilt)
        manifest_path = resolver.MANIFEST_PATH.replace(
            resolver.UPSTREAM_VERSION, resolver.PATCH_VERSION
        )
        manifest_id = next(key for key, path in paths.items() if path == manifest_path)
        manifest = contents[f"{manifest_id}/asset"].decode().splitlines()
        self.assertEqual(
            [
                resolver.DLL_PATH.replace(
                    resolver.UPSTREAM_VERSION, resolver.PATCH_VERSION
                ),
                "Assets/OtherPlugin.dll",
            ],
            manifest,
        )
        self.assertNotIn(resolver.PDB_PATH, paths.values())

    def test_unrelated_assets_are_byte_identical(self):
        original, original_paths = resolver.package_assets(self.make_package())
        rebuilt, paths = resolver.package_assets(
            resolver.rebuild_package(self.make_package(), b"new DLL")
        )
        asset_id = next(
            key
            for key, path in original_paths.items()
            if path == "Assets/OtherPlugin.dll"
        )
        self.assertEqual(original_paths[asset_id], paths[asset_id])
        for filename in ("pathname", "asset", "asset.meta"):
            self.assertEqual(
                original[f"{asset_id}/{filename}"], rebuilt[f"{asset_id}/{filename}"]
            )

    def test_rebuild_is_deterministic(self):
        package = self.make_package()
        self.assertEqual(
            resolver.rebuild_package(package, b"DLL"),
            resolver.rebuild_package(package, b"DLL"),
        )

    def test_missing_dll_is_rejected(self):
        with self.assertRaisesRegex(ValueError, "Expected exactly one"):
            resolver.rebuild_package(self.make_package(include_dll=False), b"DLL")

    def test_changed_archive_is_rejected_before_compilation(self):
        with tempfile.TemporaryDirectory() as directory:
            archive = Path(directory) / "resolver.zip"
            archive.write_bytes(b"wrong archive")
            with mock.patch.object(resolver.subprocess, "run") as compile_process:
                with self.assertRaisesRegex(ValueError, "pinned EDM4U"):
                    resolver.build(
                        archive, directory, Path(directory) / "output.unitypackage"
                    )
                compile_process.assert_not_called()

    def test_incomplete_unity_reference_set_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            with self.assertRaisesRegex(ValueError, "legacy managed assemblies"):
                resolver.compiler_references(directory)

    def test_replacements_reject_missing_or_ambiguous_anchors(self):
        for source in ("changed", "old old"):
            with self.subTest(source=source):
                with self.assertRaises(ValueError):
                    resolver.replace_once(source, "old", "new")
