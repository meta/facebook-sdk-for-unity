# Copyright (c) Meta Platforms, Inc. and affiliates.

import io
import os
import re
import subprocess
import tarfile
import tempfile
import unittest
import uuid
import zipfile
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


def extract_method(source, name, parameters="[^)]*"):
    signature = re.search(
        r"(?m)^    (?:public|private) static [^\n]+ "
        + name
        + r"\("
        + parameters
        + r"\)\s*\{",
        source,
    )
    if signature is None:
        raise ValueError(f"Missing resolver method: {name}")
    depth = 1
    position = signature.end()
    while depth:
        character = source[position]
        if character == "{":
            depth += 1
        elif character == "}":
            depth -= 1
        position += 1
    return source[signature.start() : position]


CSHARP_FIXTURE = r"""
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
enum BuildTarget { iOS, tvOS, Android }
static class ExecutionEnvironment { public static bool InBatchMode; }
static class EditorUserBuildSettings { public static BuildTarget activeBuildTarget = BuildTarget.iOS; }
class Pod {}
class ResolverGuardTest {
    static Dictionary<string, Pod> pods = new Dictionary<string, Pod>();
    static Dictionary<string, Pod> podfilePods = new Dictionary<string, Pod>();
    static HashSet<string> podsToIgnore = new HashSet<string>();
    const string XcodeTargetWithUnityLibraries = "UnityFramework";
    const string PODFILE_GENERATED_COMMENT = "# IOSResolver Generated Podfile";
    const string UNITY_PODFILE_BACKUP_POSTFIX = "_Unity.backup";
    static bool Enabled = true;
    static bool PodfileGenerationEnabled = true;
    static bool CocoapodsIntegrationEnabled = true;
    static bool AutoPodToolInstallInEditorEnabled = true;
    static bool podfileGenerationSkipped;
    static bool allowEmpty, spm;
    static bool AllowEmptyPodfileGeneration { get { return allowEmpty; } }
    static int xmlPods, toolInstalls, interactiveInstalls, generations, podInstalls, checks;
    static int projectPatches, swiftFiles;
    static bool CocoapodsProjectIntegrationEnabled = true;
    static bool cocoapodsToolsInstallPresent = true;
    static bool PodfileAddUseFrameworks = true;
    static bool SwiftFrameworkSupportWorkaroundEnabled = true;
    static bool InjectDependencies() {
        return (EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ||
                EditorUserBuildSettings.activeBuildTarget == BuildTarget.tvOS) &&
               Enabled && (pods.Count > 0 || allowEmpty || spm);
    }
    static void PatchProject(BuildTarget target, string path) { projectPatches++; }
    static void AddDummySwiftFile(BuildTarget target, string path) { swiftFiles++; }
    static void Log(string message, bool verbose = false) {}
    static void AddPodInternal(string name, string preformattedVersion,
        IEnumerable<string> sources, string createdBy, bool overwriteExistingPod,
        Dictionary<string, string> propertiesByName) {
        if (!pods.ContainsKey(name) || overwriteExistingPod) pods[name] = new Pod();
    }
    static void RefreshXmlDependencies() {
        ClearPodfilePods();
        pods.Remove("XmlPod");
        if (xmlPods > 0) pods["XmlPod"] = new Pod();
    }
    static void InstallCocoapods(bool interactive, string path) { toolInstalls++; }
    static void InstallCocoapodsInteractive(bool displayAlreadyInstalled = true) { interactiveInstalls++; }
    static void GenPodfile(BuildTarget target, string path, HashSet<string> ignored) {
        var existing = FindExistingUnityPodfile(GetPodfilePath(path));
        if (existing != null) ParseUnityDeps(existing);
        generations++;
        podfileGenerationSkipped = false;
    }
    static void Reset() {
        pods.Clear(); podfilePods.Clear(); xmlPods = 0; toolInstalls = 0; interactiveInstalls = 0;
        projectPatches = 0; swiftFiles = 0;
        EditorUserBuildSettings.activeBuildTarget = BuildTarget.iOS;
        generations = 0; podInstalls = 0; allowEmpty = true; spm = false;
        Enabled = true; PodfileGenerationEnabled = true; CocoapodsIntegrationEnabled = true;
        AutoPodToolInstallInEditorEnabled = true; ExecutionEnvironment.InBatchMode = false;
        File.Delete("Podfile"); File.Delete("Podfile_Unity.backup");
    }
    static void Expect(bool result, string message) {
        checks++;
        if (!result) throw new Exception(message);
    }
    public static void Main(string[] args) {
        Environment.CurrentDirectory = args[0];
        Reset(); InitializeAutomaticTools();
        Expect(interactiveInstalls == 0, "no-pods editor attempted tool installation");
        xmlPods = 1; InitializeAutomaticTools();
        Expect(interactiveInstalls == 1 && pods.ContainsKey("XmlPod"), "XML refreshed before installation");
        Reset(); pods["ProgrammaticPod"] = new Pod(); InitializeAutomaticTools();
        Expect(interactiveInstalls == 1, "programmatic pod was ignored");
        Reset(); xmlPods = 1; AutoPodToolInstallInEditorEnabled = false; InitializeAutomaticTools();
        Expect(interactiveInstalls == 0 && !AutoPodToolInstallInEditorEnabled, "auto-install preference changed");
        Reset(); xmlPods = 1; CocoapodsIntegrationEnabled = false; InitializeAutomaticTools();
        Expect(interactiveInstalls == 0, "disabled integration invoked editor installation");
        Reset(); InstallCocoapodsMenu();
        Expect(interactiveInstalls == 1, "explicit install menu was suppressed");
        Reset(); spm = true; OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, ".");
        Expect(toolInstalls == 0, "SPM-only export attempted tool installation");
        OnPostProcessGenPodfile(BuildTarget.iOS, "."); OnPostProcessInstallPods(BuildTarget.iOS, ".");
        Expect(generations == 0 && podInstalls == 0 && podfileGenerationSkipped, "SPM-only export ran pods");
        pods["AnotherPlugin"] = new Pod(); OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, ".");
        OnPostProcessGenPodfile(BuildTarget.iOS, "."); OnPostProcessInstallPods(BuildTarget.iOS, ".");
        Expect(toolInstalls == 1 && generations == 1 && podInstalls == 1, "later pod build retained skipped state");
        pods.Clear(); OnPostProcessGenPodfile(BuildTarget.iOS, "."); OnPostProcessInstallPods(BuildTarget.iOS, ".");
        Expect(generations == 1 && podInstalls == 1 && podfileGenerationSkipped, "later empty build ran pods");
        Reset(); allowEmpty = false; File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, "."); OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(toolInstalls == 1 && generations == 1, "existing-only Podfile did not reach dependency merging");
        Reset(); File.WriteAllText("Podfile", PODFILE_GENERATED_COMMENT + "\n");
        OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, "."); OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(toolInstalls == 0 && generations == 0, "stale generated Podfile triggered installation");
        File.WriteAllText("Podfile_Unity.backup", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, "."); OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(toolInstalls == 1 && generations == 1, "append build lost external Podfile backup");
        Reset(); pods["AnotherPlugin"] = new Pod(); CocoapodsIntegrationEnabled = false;
        OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, "."); OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(toolInstalls == 0 && generations == 1 && !CocoapodsIntegrationEnabled, "manual integration was changed");
        Reset(); pods["AnotherPlugin"] = new Pod(); PodfileGenerationEnabled = false;
        OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(generations == 0 && !PodfileGenerationEnabled, "disabled generation was changed");
        Reset(); pods["AnotherPlugin"] = new Pod(); OnPostProcessGenPodfile(BuildTarget.Android, ".");
        Expect(generations == 0, "iOS generator touched Android");
        Reset(); allowEmpty = false;
        File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessPatchProject(BuildTarget.iOS, ".");
        OnPostProcessAddDummySwiftFile(BuildTarget.iOS, ".");
        Expect(projectPatches == 1 && swiftFiles == 1, "existing-only Podfile skipped Xcode setup");
        Reset(); spm = true;
        OnPostProcessPatchProject(BuildTarget.iOS, ".");
        OnPostProcessAddDummySwiftFile(BuildTarget.iOS, ".");
        Expect(projectPatches == 1 && swiftFiles == 1, "resolver SPM injection was suppressed");
        Reset(); EditorUserBuildSettings.activeBuildTarget = BuildTarget.Android;
        OnPostProcessPatchProject(BuildTarget.Android, ".");
        OnPostProcessAddDummySwiftFile(BuildTarget.Android, ".");
        Expect(projectPatches == 0 && swiftFiles == 0, "path-aware injection touched Android");
        Reset(); allowEmpty = false;
        File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(podfilePods.Count == 1 && pods.ContainsKey("OtherSDK"), "parser ownership was not recorded");
        File.Delete("Podfile");
        OnPostProcessRefreshXmlDependencies(BuildTarget.iOS, ".");
        Expect(pods.Count == 0, "external pods survived the next build refresh");
        OnPostProcessEnsurePodsInstallation(BuildTarget.iOS, ".");
        Expect(toolInstalls == 0, "external pods leaked into the next empty build");
        Reset();
        File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        pods["ProgrammaticPod"] = new Pod();
        File.Delete("Podfile");
        OnPostProcessRefreshXmlDependencies(BuildTarget.iOS, ".");
        Expect(!pods.ContainsKey("OtherSDK") && pods.ContainsKey("ProgrammaticPod"), "refresh cleared unowned pods");
        Reset();
        File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Pod replacement = new Pod();
        pods["OtherSDK"] = replacement;
        File.Delete("Podfile");
        CocoapodsIntegrationEnabled = false;
        OnPostProcessRefreshXmlDependencies(BuildTarget.iOS, ".");
        Expect(System.Object.ReferenceEquals(replacement, pods["OtherSDK"]), "programmatic replacement was removed");
        Reset(); pods["OtherSDK"] = new Pod();
        File.WriteAllText("Podfile", "target 'UnityFramework' do\n  pod 'OtherSDK'\nend\n");
        OnPostProcessGenPodfile(BuildTarget.iOS, ".");
        Expect(podfilePods.Count == 0, "parser claimed a pre-existing dependency");
        Console.WriteLine(checks);
    }
"""


@unittest.skipUnless(
    os.environ.get("EDM_TEST_ARCHIVE"),
    "requires the pinned EDM source archive and Mono",
)
class CompiledResolverGuardTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with zipfile.ZipFile(os.environ["EDM_TEST_ARCHIVE"]) as archive:
            cls.original_source = archive.read(
                "unity-jar-resolver-1.2.188/source/IOSResolver/src/IOSResolver.cs"
            ).decode()
        cls.patched_source = resolver.patch_source(cls.original_source)

    def fixture_program(self, source):
        methods = [
            extract_method(source, name)
            for name in (
                "AutoInstallCocoapods",
                "InstallCocoapodsMenu",
                "OnPostProcessEnsurePodsInstallation",
                "OnPostProcessGenPodfile",
                "GetPodfilePath",
                "FindExistingUnityPodfile",
                "OnPostProcessRefreshXmlDependencies",
                "OnPostProcessPatchProject",
                "OnPostProcessAddDummySwiftFile",
                "ParseUnityDeps",
            )
        ]
        for name in (
            "PODFILE_POD_REGEX",
            "PODFILE_SOURCE_REGEX",
            "PODFILE_COMMENT_REGEX",
        ):
            declaration = re.search(
                r"(?ms)^    private static Regex " + name + r" =\s*.*?;\n", source
            )
            if declaration is None:
                raise ValueError(f"Missing resolver regex: {name}")
            methods.append(declaration.group())
        methods.append(extract_method(self.patched_source, "HasPodDependencies"))
        methods.append(
            extract_method(
                self.patched_source, "InjectDependencies", "string pathToBuiltProject"
            )
        )
        methods.append(extract_method(self.patched_source, "ClearPodfilePods"))
        install = extract_method(source, "OnPostProcessInstallPods")
        methods.append(
            install[: install.index("if(EditorUserBuildSettings")]
            + "podInstalls++;\n    }"
        )
        initialization = re.search(
            r"if \(AutoPodToolInstallInEditorEnabled.*?AutoInstallCocoapods\(\);\n        }",
            source,
            re.DOTALL,
        ).group()
        methods.append(
            "static void InitializeAutomaticTools() {" + initialization + "}"
        )
        return CSHARP_FIXTURE + "\n".join(methods) + "\n}"

    def compile_and_run(self, source):
        program = self.fixture_program(source)
        with tempfile.TemporaryDirectory() as directory:
            script = Path(directory) / "GuardTest.cs"
            executable = Path(directory) / "GuardTest.exe"
            script.write_text(program)
            subprocess.run(
                [
                    os.environ.get("EDM_TEST_MCS", "mcs"),
                    f"-out:{executable}",
                    str(script),
                ],
                check=True,
                capture_output=True,
            )
            return subprocess.run(
                [os.environ.get("EDM_TEST_MONO", "mono"), str(executable), directory],
                capture_output=True,
                text=True,
            )

    def test_automatic_paths_preserve_pod_dependencies_and_preferences(self):
        result = self.compile_and_run(self.patched_source)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("25", result.stdout.strip())

    def test_unpatched_resolver_fails_the_same_regression_harness(self):
        result = self.compile_and_run(self.original_source)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("no-pods editor attempted tool installation", result.stderr)

    def test_generated_podfiles_are_marked_before_their_contents(self):
        generation = extract_method(self.patched_source, "GenPodfile")
        self.assertIn("file.WriteLine(PODFILE_GENERATED_COMMENT);", generation)
        self.assertLess(
            generation.index("file.WriteLine(PODFILE_GENERATED_COMMENT);"),
            generation.index("file.WriteLine(GeneratePodfileSourcesSection());"),
        )
