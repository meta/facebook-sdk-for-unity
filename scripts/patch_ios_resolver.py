#!/usr/bin/env fbpython
# Copyright (c) Meta Platforms, Inc. and affiliates.

"""Rebuild the release-pinned iOS resolver without changing the shared archive."""

import argparse
import copy
import gzip
import hashlib
import io
import shutil
import subprocess
import tarfile
import tempfile
import uuid
import zipfile
from pathlib import Path

UPSTREAM_VERSION = "1.2.188"
PATCH_VERSION = "1.2.188.1"
ARCHIVE_SHA256 = "ee7e53b39edc8bdc35db6ac8cfbc62b964676f4998d7a11fa971f1ef0ca71f58"
EDITOR_PATH = "Assets/ExternalDependencyManager/Editor/"
DLL_PATH = f"{EDITOR_PATH}{UPSTREAM_VERSION}/Google.IOSResolver.dll"
PDB_PATH = DLL_PATH.replace(".dll", ".pdb")
MANIFEST_PATH = (
    f"{EDITOR_PATH}external-dependency-manager_version-{UPSTREAM_VERSION}_manifest.txt"
)
SOURCE_FILES = [
    "src/IOSResolver.cs",
    "src/IOSResolverSettingsDialog.cs",
    "src/SwiftPackageManager.cs",
    "src/VersionNumber.cs",
    "Properties/AssemblyInfo.cs",
]


SOURCE_PATCHES = [
    (
        """    public static void AutoInstallCocoapods() {
        InstallCocoapodsInteractive(displayAlreadyInstalled: false);
    }""",
        """    public static void AutoInstallCocoapods() {
        RefreshXmlDependencies();
        if (!HasPodDependencies(".")) return;
        InstallCocoapodsInteractive(displayAlreadyInstalled: false);
    }""",
    ),
    (
        """        if (!CocoapodsIntegrationEnabled) return;
        InstallCocoapods(false, pathToBuiltProject);""",
        """        if (!CocoapodsIntegrationEnabled || !HasPodDependencies(pathToBuiltProject)) return;
        InstallCocoapods(false, pathToBuiltProject);""",
    ),
    (
        """        if (!InjectDependencies() || !PodfileGenerationEnabled) return;
        if (pods.Count == 0 && !AllowEmptyPodfileGeneration) return;
        GenPodfile(buildTarget, pathToBuiltProject, podsToIgnore);""",
        """        podfileGenerationSkipped = true;
        if (!Enabled || !PodfileGenerationEnabled) return;
        if (buildTarget != BuildTarget.iOS && buildTarget != BuildTarget.tvOS) return;
        if (!HasPodDependencies(pathToBuiltProject)) return;
        GenPodfile(buildTarget, pathToBuiltProject, podsToIgnore);""",
    ),
    (
        """    /// <summary>
    /// Get the path to the generated Podfile.
    /// </summary>
    private static string GetPodfilePath(string pathToBuiltProject) {""",
        """    private static bool HasPodDependencies(string pathToBuiltProject) {
        return pods.Count > 0 ||
            FindExistingUnityPodfile(GetPodfilePath(pathToBuiltProject)) != null;
    }

    private static bool InjectDependencies(string pathToBuiltProject) {
        return InjectDependencies() ||
            ((EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ||
              EditorUserBuildSettings.activeBuildTarget == BuildTarget.tvOS) &&
             Enabled && HasPodDependencies(pathToBuiltProject));
    }

    private static void ClearPodfilePods() {
        foreach (var entry in podfilePods) {
            Pod current;
            if (pods.TryGetValue(entry.Key, out current) &&
                System.Object.ReferenceEquals(current, entry.Value)) {
                pods.Remove(entry.Key);
            }
        }
        podfilePods.Clear();
    }

    /// <summary>
    /// Get the path to the generated Podfile.
    /// </summary>
    private static string GetPodfilePath(string pathToBuiltProject) {""",
    ),
    (
        """        using (StreamWriter file = new StreamWriter(podfilePath)) {
            file.WriteLine(GeneratePodfileSourcesSection());""",
        """        using (StreamWriter file = new StreamWriter(podfilePath)) {
            file.WriteLine(PODFILE_GENERATED_COMMENT);
            file.WriteLine(GeneratePodfileSourcesSection());""",
    ),
    (
        """        if (!InjectDependencies() || !PodfileGenerationEnabled) return;
        
        // If the Podfile Generation was skipped because of no pods to install, skip this step.""",
        """        if (!InjectDependencies() || !PodfileGenerationEnabled ||
            !HasPodDependencies(pathToBuiltProject)) return;

        // If the Podfile Generation was skipped because of no pods to install, skip this step.""",
    ),
    (
        "private static HashSet<string> podsToIgnore = new HashSet<string>();",
        """private static HashSet<string> podsToIgnore = new HashSet<string>();
    private static Dictionary<string, Pod> podfilePods = new Dictionary<string, Pod>();""",
    ),
    (
        """        if (!InjectDependencies() || !PodfileGenerationEnabled ||
            !CocoapodsProjectIntegrationEnabled || !cocoapodsToolsInstallPresent) {""",
        """        if (!InjectDependencies(pathToBuiltProject) || !PodfileGenerationEnabled ||
            !CocoapodsProjectIntegrationEnabled || !cocoapodsToolsInstallPresent) {""",
    ),
    (
        """        if (!InjectDependencies() ||
            !PodfileGenerationEnabled ||
            !PodfileAddUseFrameworks ||""",
        """        if (!InjectDependencies(pathToBuiltProject) ||
            !PodfileGenerationEnabled ||
            !PodfileAddUseFrameworks ||""",
    ),
    (
        """        if (!CocoapodsIntegrationEnabled) return;
        RefreshXmlDependencies();""",
        """        ClearPodfilePods();
        if (!CocoapodsIntegrationEnabled) return;
        RefreshXmlDependencies();""",
    ),
    (
        """    private static void RefreshXmlDependencies() {
        // Remove all pods that were added via XML dependencies.""",
        """    private static void RefreshXmlDependencies() {
        ClearPodfilePods();
        // Remove all pods that were added via XML dependencies.""",
    ),
    (
        """                AddPodInternal(
                    podName,
                    preformattedVersion: String.IsNullOrEmpty(podVersion) ? null : podVersion,
                    sources: sources, createdBy: unityPodfilePath, overwriteExistingPod: false,
                    propertiesByName: propertiesByName);""",
        """                bool existingPod = pods.ContainsKey(podName);
                AddPodInternal(
                    podName,
                    preformattedVersion: String.IsNullOrEmpty(podVersion) ? null : podVersion,
                    sources: sources, createdBy: unityPodfilePath, overwriteExistingPod: false,
                    propertiesByName: propertiesByName);
                if (!existingPod && pods.ContainsKey(podName)) {
                    podfilePods[podName] = pods[podName];
                }""",
    ),
]


def patch_source(source):
    for old, new in SOURCE_PATCHES:
        source = replace_once(source, old, new)
    return source


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError("The pinned resolver source or metadata no longer matches")
    return text.replace(old, new, 1)


def package_assets(package):
    with tarfile.open(fileobj=io.BytesIO(package), mode="r:gz") as archive:
        contents = {
            member.name: archive.extractfile(member).read()
            for member in archive.getmembers()
            if member.isfile()
        }
    paths = {
        name.rsplit("/", 1)[0]: data.decode().strip()
        for name, data in contents.items()
        if name.endswith("/pathname")
    }
    return contents, paths


def replacement_assets(contents, paths, resolver_dll):
    replacements = {}
    for path in (DLL_PATH, MANIFEST_PATH):
        matches = [asset_id for asset_id, name in paths.items() if name == path]
        if len(matches) != 1:
            raise ValueError(f"Expected exactly one release-pinned asset: {path}")
        asset_id = matches[0]
        new_id = uuid.uuid5(uuid.UUID(asset_id), PATCH_VERSION).hex
        metadata = contents[f"{asset_id}/asset.meta"].decode()
        metadata = replace_once(metadata, f"guid: {asset_id}", f"guid: {new_id}")
        asset = resolver_dll
        if path == MANIFEST_PATH:
            manifest = contents[f"{asset_id}/asset"].decode()
            manifest = replace_once(
                manifest, DLL_PATH, DLL_PATH.replace(UPSTREAM_VERSION, PATCH_VERSION)
            )
            asset = (
                "\n".join(line for line in manifest.splitlines() if line != PDB_PATH)
                + "\n"
            ).encode()
        replacements[asset_id] = (
            new_id,
            {
                "pathname": path.replace(UPSTREAM_VERSION, PATCH_VERSION).encode(),
                "asset.meta": metadata.replace(
                    UPSTREAM_VERSION, PATCH_VERSION
                ).encode(),
                "asset": asset,
            },
        )
    return replacements


def rebuild_package(package, resolver_dll):
    contents, paths = package_assets(package)
    replacements = replacement_assets(contents, paths, resolver_dll)
    result = io.BytesIO()
    with gzip.GzipFile(fileobj=result, mode="wb", mtime=0) as compressed:
        with tarfile.open(fileobj=compressed, mode="w") as output:
            for member in tarfile.open(fileobj=io.BytesIO(package), mode="r:gz"):
                asset_id, _, filename = member.name.partition("/")
                if paths.get(asset_id) == PDB_PATH:
                    continue
                data = contents.get(member.name, b"")
                updated = copy.copy(member)
                if asset_id in replacements:
                    new_id, files = replacements[asset_id]
                    updated.name = new_id + (f"/{filename}" if filename else "")
                    data = files.get(filename, data)
                if updated.isfile():
                    updated.size = len(data)
                    output.addfile(updated, io.BytesIO(data))
                else:
                    output.addfile(updated)
    return result.getvalue()


def compiler_references(unity_app):
    root = Path(unity_app) / "Contents"
    managed = root / "Managed"
    references = [managed / "UnityEditor.dll", managed / "UnityEngine.dll"]
    profile = root / "MonoBleedingEdge/lib/mono/2.0-api"
    references += [
        profile / name
        for name in (
            "mscorlib.dll",
            "System.dll",
            "System.Core.dll",
            "System.Xml.dll",
            "System.Xml.Linq.dll",
        )
    ]
    xcode = root / "PlaybackEngines/iOSSupport/UnityEditor.iOS.Extensions.Xcode.dll"
    if not xcode.is_file():
        xcode = (
            Path(unity_app).parent
            / "PlaybackEngines/iOSSupport/UnityEditor.iOS.Extensions.Xcode.dll"
        )
    references.append(xcode)
    if not all(reference.is_file() for reference in references):
        raise ValueError(
            "Unity legacy managed assemblies and iOS Build Support are required"
        )
    return references


def stage_sources(archive, staging):
    root = f"unity-jar-resolver-{UPSTREAM_VERSION}/source/IOSResolver/"
    sources = []
    for filename in SOURCE_FILES:
        source = archive.read(root + filename).decode("utf-8-sig")
        if filename == "src/IOSResolver.cs":
            source = patch_source(source)
        elif filename == "src/VersionNumber.cs":
            source = replace_once(
                source,
                f'VERSION_STRING = "{UPSTREAM_VERSION}"',
                f'VERSION_STRING = "{PATCH_VERSION}"',
            )
        destination = staging / Path(filename).name
        destination.write_text(source)
        sources.append(destination)
    return sources


def stage_references(package, staging):
    contents, paths = package_assets(package)
    references = []
    for name in (
        "Google.JarResolver.dll",
        "Google.VersionHandler.dll",
        "Google.VersionHandlerImpl.dll",
    ):
        matches = [
            asset_id for asset_id, path in paths.items() if Path(path).name == name
        ]
        if len(matches) != 1:
            raise ValueError(f"Expected exactly one compiler dependency: {name}")
        destination = staging / name
        destination.write_bytes(contents[f"{matches[0]}/asset"])
        references.append(destination)
    return references


def build(archive_path, unity_app, output_path, compiler="mcs"):
    archive_bytes = Path(archive_path).read_bytes()
    if hashlib.sha256(archive_bytes).hexdigest() != ARCHIVE_SHA256:
        raise ValueError("Expected the pinned EDM4U 1.2.188 source archive")
    references = compiler_references(unity_app)
    if shutil.which(compiler) is None:
        raise ValueError("The Mono C# compiler (mcs) is required")
    with tempfile.TemporaryDirectory(prefix="facebook-ios-resolver-") as temporary:
        staging = Path(temporary)
        with zipfile.ZipFile(io.BytesIO(archive_bytes)) as archive:
            package = archive.read(
                f"unity-jar-resolver-{UPSTREAM_VERSION}/external-dependency-manager-{UPSTREAM_VERSION}.unitypackage"
            )
            sources = stage_sources(archive, staging)
        references += stage_references(package, staging)
        resolver = staging / "Google.IOSResolver.dll"
        command = [
            compiler,
            "-target:library",
            "-optimize+",
            "-define:UNITY_EDITOR,UNITY_IOS",
            "-noconfig",
            "-nostdlib+",
            f"-out:{resolver}",
        ]
        command += [f"-r:{reference}" for reference in references]
        subprocess.run(command + [str(source) for source in sources], check=True)
        Path(output_path).write_bytes(rebuild_package(package, resolver.read_bytes()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive")
    parser.add_argument("unity_app")
    parser.add_argument("output")
    parser.add_argument("--compiler", default="mcs")
    arguments = parser.parse_args()
    build(arguments.archive, arguments.unity_app, arguments.output, arguments.compiler)


if __name__ == "__main__":
    main()
