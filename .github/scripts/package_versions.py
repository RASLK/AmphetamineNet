"""Verify app versions inside release packages without launching their contents."""

import argparse
import plistlib
import re
import shutil
import stat
import subprocess
import tarfile
import tempfile
import zipfile
import zlib
from pathlib import Path
from typing import BinaryIO
from xml.parsers.expat import ExpatError

from release_platforms import PLATFORMS


DLL = "AmphetamineNet.dll"
DLL_MEMBER = f"AmphetamineNet/{DLL}"
APP_CONTENTS = "AmphetamineNet.app/Contents"
# Little-endian 64-bit Mach-O magic followed by the CPU type for each thin apphost.
MAC_HEADERS = {
    "osx-arm64": bytes.fromhex("cf fa ed fe 0c 00 00 01"),
    "osx-x64": bytes.fromhex("cf fa ed fe 07 00 00 01"),
}
RIDS = tuple(platform.rid for platform in PLATFORMS)
MAX_DLL_SIZE = 8 * 1024 * 1024
MAX_PLIST_SIZE = 64 * 1024
TOOL_TIMEOUT = 30

# GetAssemblyName and FileVersionInfo read metadata without loading the assembly.
READ_ASSEMBLY_METADATA = """
$ErrorActionPreference = 'Stop'
$path = Join-Path (Get-Location) 'AmphetamineNet.dll'
$assembly = [Reflection.AssemblyName]::GetAssemblyName($path)
[Console]::WriteLine($assembly.Name)
[Console]::WriteLine($assembly.Version.ToString(3))
[Console]::WriteLine([Diagnostics.FileVersionInfo]::GetVersionInfo($path).ProductVersion)
"""


class PackageVersionError(ValueError):
    """The package could not be verified against the requested version and RID."""


def read_dll(member_file: BinaryIO, size: int) -> bytes:
    with member_file:
        if not 0 < size <= MAX_DLL_SIZE:
            raise PackageVersionError(f"Unexpected size for {DLL_MEMBER}")
        data = member_file.read(size + 1)
    if len(data) != size:
        raise PackageVersionError(f"Invalid contents for {DLL_MEMBER}")
    return data


def read_zip_dll(path: Path) -> bytes:
    with zipfile.ZipFile(path) as archive:
        launchers = [m for m in archive.infolist() if m.filename == "AmphetamineNet/AmphetamineNet.exe"]
        if len(launchers) != 1 or stat.S_IFMT(launchers[0].external_attr >> 16) not in (0, stat.S_IFREG):
            raise PackageVersionError("Missing or invalid Windows launcher")
        with archive.open(launchers[0]) as executable:
            # The DOS stub points to the PE signature and COFF machine type.
            header = executable.read(65536)
            offset = int.from_bytes(header[60:64], "little")
            if header[:2] != b"MZ" or header[offset:offset+6] != b"PE\0\0\x64\x86":
                raise PackageVersionError("Expected a Windows x64 launcher")
        members = [member for member in archive.infolist() if member.filename == DLL_MEMBER]
        if len(members) != 1:
            raise PackageVersionError(f"Expected a single {DLL_MEMBER} in ZIP package")
        member = members[0]
        if stat.S_IFMT(member.external_attr >> 16) not in (0, stat.S_IFREG):
            raise PackageVersionError(f"Expected a regular file for {DLL_MEMBER}")
        return read_dll(archive.open(member), member.file_size)


def read_tar_dll(path: Path) -> bytes:
    data = None
    launcher = False
    with tarfile.open(path, "r|gz") as archive:
        for member in archive:
            if member.name == "AmphetamineNet/AmphetamineNet":
                if launcher or not member.isfile() or not member.mode & stat.S_IXUSR:
                    raise PackageVersionError("Missing or invalid executable Linux launcher")
                with archive.extractfile(member) as executable:
                    header = executable.read(20)
                if header[:6] != b"\x7fELF\x02\x01" or header[18:20] != b"\x3e\0":
                    raise PackageVersionError("Expected a Linux x64 launcher")
                launcher = True
                continue
            if member.name != DLL_MEMBER:
                continue
            if data is not None:
                raise PackageVersionError(f"Duplicate {DLL_MEMBER} in tar package")
            if not member.isfile():
                raise PackageVersionError(f"Expected a regular file for {DLL_MEMBER}")
            contents = archive.extractfile(member)
            if contents is None:
                raise PackageVersionError(f"Missing file contents for {DLL_MEMBER}")
            data = read_dll(contents, member.size)
    if not launcher:
        raise PackageVersionError("Missing Linux launcher")
    if data is None:
        raise PackageVersionError(f"Missing {DLL_MEMBER} in tar package")
    return data


def check_dll_version(data: bytes, version: str) -> None:
    with tempfile.TemporaryDirectory() as directory:
        (Path(directory) / DLL).write_bytes(data)
        try:
            result = subprocess.run(
                ["pwsh", "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", READ_ASSEMBLY_METADATA],
                cwd=directory, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                stderr=subprocess.DEVNULL, check=True, timeout=TOOL_TIMEOUT,
            )
        except FileNotFoundError as error:
            raise PackageVersionError("PowerShell (pwsh) is required to read .NET assembly metadata") from error
        except subprocess.SubprocessError as error:
            raise PackageVersionError(f"Could not read the .NET assembly metadata from {DLL}") from error

    lines = result.stdout.splitlines()
    if len(lines) != 3 or lines[0] != b"AmphetamineNet":
        raise PackageVersionError(f"Expected AmphetamineNet assembly metadata in {DLL}")
    if lines[1] != version.split("-", 1)[0].encode("ascii"):
        raise PackageVersionError(f"Assembly version in {DLL} does not match {version}")
    # .NET SDK appends source revision metadata to the informational version.
    if lines[2].split(b"+", 1)[0] != version.encode("ascii"):
        raise PackageVersionError(f"Informational version in {DLL} does not match {version}")


def read_dmg_prefix(tool: str, path: Path, member: str, limit: int) -> bytes:
    # Read a bounded prefix. For the Mach-O header, stop 7-Zip once we have it.
    command = [tool, "x", "-so", "-spd", "--", str(path.resolve()), member]
    try:
        with subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                              stderr=subprocess.DEVNULL) as extractor:
            try:
                result = subprocess.run(
                    ["head", "-c", str(limit)], stdin=extractor.stdout, stdout=subprocess.PIPE,
                    stderr=subprocess.DEVNULL, check=True, timeout=TOOL_TIMEOUT,
                )
                if len(result.stdout) < limit and extractor.wait(timeout=TOOL_TIMEOUT) != 0:
                    raise PackageVersionError(f"Could not read {member} from DMG")
                return result.stdout
            finally:
                if extractor.poll() is None:
                    extractor.kill()
    except (OSError, subprocess.SubprocessError) as error:
        raise PackageVersionError(f"Could not read {member} from DMG") from error


def check_dmg_version(path: Path, rid: str, version: str) -> None:
    tool = shutil.which("7zz") or shutil.which("7z")
    if tool is None:
        raise PackageVersionError("7-Zip with APFS support (7zz or 7z) is required to read DMG packages")

    plist_data = read_dmg_prefix(tool, path, f"{APP_CONTENTS}/Info.plist", MAX_PLIST_SIZE + 1)
    if not 0 < len(plist_data) <= MAX_PLIST_SIZE:
        raise PackageVersionError("Missing or oversized Info.plist in DMG")
    try:
        info = plistlib.loads(plist_data)
    except (plistlib.InvalidFileException, ExpatError, ValueError, TypeError, OverflowError) as error:
        raise PackageVersionError("Invalid Info.plist in DMG") from error

    if not isinstance(info, dict) or info.get("CFBundleExecutable") != "AmphetamineNet":
        raise PackageVersionError("Expected AmphetamineNet bundle metadata in Info.plist")
    for key in ("CFBundleShortVersionString", "CFBundleVersion"):
        if info.get(key) != version:
            raise PackageVersionError(f"{key} in Info.plist does not match {version}")

    expected_header = MAC_HEADERS[rid]
    header = read_dmg_prefix(tool, path, f"{APP_CONTENTS}/MacOS/AmphetamineNet", len(expected_header))
    if header != expected_header:
        raise PackageVersionError(f"Mach-O header in DMG does not match {rid}")


def verify_package(path: Path, rid: str, version: str) -> None:
    if rid not in RIDS:
        raise PackageVersionError("Unsupported package RID")
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?", version):
        raise PackageVersionError("Expected version in X.Y.Z or X.Y.Z-prerelease form")
    if rid in MAC_HEADERS:
        check_dmg_version(path, rid, version)
        return

    readers = {"win-x64": read_zip_dll, "linux-x64": read_tar_dll}
    if rid not in readers:
        raise PackageVersionError(f"No version reader for {rid}")
    try:
        data = readers[rid](path)
    except (OSError, EOFError, RuntimeError, tarfile.TarError, zipfile.BadZipFile, zlib.error) as error:
        raise PackageVersionError(f"Could not read {DLL_MEMBER} from {rid} package") from error
    check_dll_version(data, version)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--all", type=Path, metavar="DIRECTORY", help="Inspect every package in the catalog")
    mode.add_argument("--rid", choices=RIDS, help="Inspect a single package specified by --path")
    parser.add_argument("--path", type=Path)
    parser.add_argument("version")
    args = parser.parse_args()
    if (args.rid is None) != (args.path is None):
        parser.error("--rid and --path must be used together")
    packages = [(args.rid, args.path)] if args.rid else [
        (p.rid, args.all / p.filename(args.version)) for p in PLATFORMS
    ]
    for rid, path in packages:
        try:
            verify_package(path, rid, args.version)
        except PackageVersionError as error:
            parser.exit(1, f"{rid} package verification failed: {error}\n")
        print(f"Verified {rid} version {args.version}")


if __name__ == "__main__":
    main()
