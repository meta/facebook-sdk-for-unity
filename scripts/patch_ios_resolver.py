# Copyright (c) Meta Platforms, Inc. and affiliates.

"""Replace the iOS resolver in a unitypackage, preserving other plugin assets."""

import copy
import gzip
import io
import tarfile
import uuid

UPSTREAM_VERSION = "1.2.188"
PATCH_VERSION = "1.2.188.1"
EDITOR_PATH = "Assets/ExternalDependencyManager/Editor/"
DLL_PATH = f"{EDITOR_PATH}{UPSTREAM_VERSION}/Google.IOSResolver.dll"
PDB_PATH = DLL_PATH.replace(".dll", ".pdb")
MANIFEST_PATH = (
    f"{EDITOR_PATH}external-dependency-manager_version-{UPSTREAM_VERSION}_manifest.txt"
)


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
