#!/usr/bin/env python3
"""Check that 3D assets follow the Mini Flight GLB standard.

Usage (from the godot/ directory):

    python3 tools/check_glb.py                 # assets/models
    python3 tools/check_glb.py path/to/file.glb path/to/dir ...

Only the Python standard library is used. Exit status is 0 when every GLB is
valid and no unsupported model formats are present, 1 otherwise.
"""

from __future__ import annotations

import json
import struct
import sys
from pathlib import Path

MAGIC = 0x46546C67  # "glTF"
JSON_CHUNK = 0x4E4F534A  # "JSON"
BIN_CHUNK = 0x004E4942  # "BIN\0"

# Interchange formats that must not appear in the asset tree. GLB is the only
# accepted model format.
FORBIDDEN_SUFFIXES = {
    ".gltf", ".fbx", ".obj", ".dae", ".blend", ".blend1", ".stl",
    ".ply", ".3ds", ".x", ".usd", ".usda", ".usdc", ".usdz", ".abc",
}

# Textures belong inside the GLB. These are reported as warnings so a genuinely
# shared texture does not block the build, but the default is always embedded.
TEXTURE_SUFFIXES = {".png", ".jpg", ".jpeg", ".webp", ".ktx", ".ktx2", ".exr", ".hdr"}


class GlbError(Exception):
    pass


def read_glb(path: Path) -> tuple[dict, int]:
    """Return (glTF JSON document, length of the BIN chunk)."""
    data = path.read_bytes()
    if len(data) < 12:
        raise GlbError("too short to be a GLB (missing 12-byte header)")

    magic, version, declared = struct.unpack_from("<III", data, 0)
    if magic != MAGIC:
        raise GlbError("not a binary glTF (magic is not 'glTF')")
    if version != 2:
        raise GlbError(f"glTF version {version}, need binary glTF 2.0")
    if declared != len(data):
        raise GlbError(f"header says {declared} bytes, file is {len(data)}")

    offset = 12
    document = None
    bin_length = 0
    index = 0
    while offset < len(data):
        if offset + 8 > len(data):
            raise GlbError("truncated chunk header")
        chunk_length, chunk_type = struct.unpack_from("<II", data, offset)
        offset += 8
        end = offset + chunk_length
        if end > len(data):
            raise GlbError("chunk runs past the end of the file")
        chunk = data[offset:end]
        offset = end

        if index == 0 and chunk_type != JSON_CHUNK:
            raise GlbError("first chunk is not JSON")
        if chunk_type == JSON_CHUNK:
            if document is not None:
                raise GlbError("more than one JSON chunk")
            try:
                document = json.loads(chunk.decode("utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError) as exc:
                raise GlbError(f"invalid JSON chunk: {exc}") from exc
        elif chunk_type == BIN_CHUNK:
            bin_length = chunk_length
        index += 1

    if document is None:
        raise GlbError("no JSON chunk")
    return document, bin_length


def data_uri(value: str) -> bool:
    return value.startswith("data:")


def validate_document(document: dict, bin_length: int) -> tuple[dict, list[str], list[str]]:
    errors: list[str] = []
    warnings: list[str] = []

    asset = document.get("asset", {})
    version = str(asset.get("version", ""))
    if not version.startswith("2."):
        errors.append(f"asset.version is {version or 'missing'!r}, need 2.x")

    buffers = document.get("buffers", [])
    if buffers and not bin_length and not any("uri" in b for b in buffers):
        errors.append("buffers are declared but the GLB has no BIN chunk")

    for i, buffer in enumerate(buffers):
        uri = buffer.get("uri")
        if uri is None:
            if buffer.get("byteLength", 0) > bin_length:
                errors.append(
                    f"buffer {i} declares {buffer.get('byteLength')} bytes but the BIN chunk is {bin_length}"
                )
            continue
        if data_uri(uri):
            warnings.append(f"buffer {i} uses a data URI; prefer the GLB BIN chunk")
        else:
            errors.append(f"buffer {i} references external file {uri!r} (must be embedded)")

    images = document.get("images", [])
    for i, image in enumerate(images):
        uri = image.get("uri")
        if uri is not None:
            if data_uri(uri):
                warnings.append(f"image {i} uses a data URI; prefer an embedded bufferView")
            else:
                errors.append(f"image {i} references external file {uri!r} (must be embedded)")
        elif "bufferView" not in image:
            errors.append(f"image {i} has neither bufferView nor uri")

    for i, view in enumerate(document.get("bufferViews", [])):
        buffer_index = view.get("buffer")
        if not isinstance(buffer_index, int) or not 0 <= buffer_index < len(buffers):
            errors.append(f"bufferView {i} points at missing buffer {buffer_index!r}")
            continue
        end = view.get("byteOffset", 0) + view.get("byteLength", 0)
        if end > buffers[buffer_index].get("byteLength", 0):
            errors.append(f"bufferView {i} runs past buffer {buffer_index}")

    nodes = document.get("nodes", [])
    node_count = len(nodes)
    for i, node in enumerate(nodes):
        for child in node.get("children", []):
            if not 0 <= child < node_count:
                errors.append(f"node {i} has invalid child {child!r}")

    for s, skin in enumerate(document.get("skins", [])):
        joints = skin.get("joints", [])
        if not joints:
            errors.append(f"skin {s} has no joints")
        for joint in joints:
            if not 0 <= joint < node_count:
                errors.append(f"skin {s} has invalid joint node {joint!r}")
        if "skeleton" in skin and not 0 <= skin["skeleton"] < node_count:
            errors.append(f"skin {s} has invalid skeleton node {skin['skeleton']!r}")

    for a, animation in enumerate(document.get("animations", [])):
        name = animation.get("name") or f"#{a}"
        samplers = animation.get("samplers", [])
        channels = animation.get("channels", [])
        if not channels:
            errors.append(f"animation {name!r} has no channels")
        if not samplers:
            errors.append(f"animation {name!r} has no samplers")
        for c, channel in enumerate(channels):
            sampler = channel.get("sampler")
            if not isinstance(sampler, int) or not 0 <= sampler < len(samplers):
                errors.append(f"animation {name!r} channel {c} has invalid sampler {sampler!r}")
            target = channel.get("target", {})
            node = target.get("node")
            if node is not None and not 0 <= node < node_count:
                errors.append(f"animation {name!r} channel {c} targets missing node {node!r}")

    triangles = 0
    for mesh in document.get("meshes", []):
        for primitive in mesh.get("primitives", []):
            mode = primitive.get("mode", 4)
            accessors = document.get("accessors", [])
            index = primitive.get("indices")
            if index is None:
                index = primitive.get("attributes", {}).get("POSITION")
            count = 0
            if isinstance(index, int) and 0 <= index < len(accessors):
                count = accessors[index].get("count", 0)
            if mode == 4:
                triangles += count // 3

    stats = {
        "meshes": len(document.get("meshes", [])),
        "triangles": triangles,
        "textures": len(document.get("images", [])),
        "animations": [a.get("name") or f"#{i}" for i, a in enumerate(document.get("animations", []))],
        "skins": len(document.get("skins", [])),
        "nodes": node_count,
    }
    return stats, errors, warnings


def human_size(size: int) -> str:
    if size < 1024:
        return f"{size} B"
    if size < 1024 * 1024:
        return f"{size / 1024:.1f} KiB"
    return f"{size / (1024 * 1024):.1f} MiB"


def check_file(path: Path) -> tuple[bool, list[str], list[str]]:
    try:
        document, bin_length = read_glb(path)
        stats, errors, warnings = validate_document(document, bin_length)
    except (OSError, GlbError) as exc:
        return False, [str(exc)], []

    summary = (
        f"{stats['meshes']} mesh(es), {stats['triangles']} tris, "
        f"{stats['textures']} image(s), {stats['skins']} skin(s), "
        f"{len(stats['animations'])} animation(s)"
    )
    if stats["animations"]:
        summary += " [" + ", ".join(stats["animations"]) + "]"
    summary += f", {human_size(path.stat().st_size)}"
    return not errors, errors, warnings + [summary]


def collect(targets: list[str]) -> tuple[list[Path], list[Path], list[Path]]:
    files: list[Path] = []
    forbidden: list[Path] = []
    textures: list[Path] = []
    for target in map(Path, targets):
        if target.is_dir():
            for path in sorted(target.rglob("*")):
                if not path.is_file():
                    continue
                if any(part.startswith(".") for part in path.relative_to(target).parts):
                    continue
                suffix = path.suffix.lower()
                if suffix == ".glb":
                    files.append(path)
                elif suffix in FORBIDDEN_SUFFIXES:
                    forbidden.append(path)
                elif suffix in TEXTURE_SUFFIXES:
                    textures.append(path)
        elif target.is_file():
            if target.suffix.lower() == ".glb":
                files.append(target)
            else:
                forbidden.append(target)
        else:
            forbidden.append(target)
    return files, forbidden, textures


def main(argv: list[str]) -> int:
    if any(arg in ("-h", "--help") for arg in argv):
        print(__doc__.strip())
        return 0

    default_target = Path(__file__).resolve().parents[1] / "assets" / "models"
    targets = argv or [str(default_target)]
    files, forbidden, textures = collect(targets)

    failures = 0
    print(f"Checking {len(files)} GLB file(s) under {', '.join(targets)}")
    for path in files:
        ok, errors, notes = check_file(path)
        label = "OK  " if ok else "FAIL"
        print(f"  {label} {path}")
        if ok:
            for note in notes:
                print(f"       {note}")
        else:
            failures += 1
            for error in errors:
                print(f"       error: {error}")
            for note in notes:
                print(f"       note: {note}")

    for path in forbidden:
        failures += 1
        print(f"  FAIL {path}")
        print("       error: unsupported asset format; use a self-contained .glb")

    for path in textures:
        print(f"  WARN {path}")
        print("       warning: texture outside a GLB; embed it in the model")

    if not files and not forbidden:
        print("  (no models found)")

    print(f"\n{len(files)} file(s) checked, {failures} failure(s), {len(textures)} warning(s)")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
