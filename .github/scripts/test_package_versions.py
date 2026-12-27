import io
import plistlib
import subprocess
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

from package_versions import PackageVersionError, verify_package


DLL_PATH = "AmphetamineNet/AmphetamineNet.dll"
DLL_DATA = b"managed application fixture"
PLIST_PATH = "AmphetamineNet.app/Contents/Info.plist"
MACHO_PATH = "AmphetamineNet.app/Contents/MacOS/AmphetamineNet"
ARM_HEADER = b"\xcf\xfa\xed\xfe\x0c\x00\x00\x01"
INTEL_HEADER = b"\xcf\xfa\xed\xfe\x07\x00\x00\x01"


class PackageVersionsTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def write_zip(self, member=DLL_PATH, launcher=True):
        path = self.root / "package.zip"
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr(member, DLL_DATA)
            if launcher:
                archive.writestr("AmphetamineNet/AmphetamineNet.exe", b"MZ" + bytes(58) + b"\x40\0\0\0PE\0\0\x64\x86")
        return path

    def write_tar(self, *, duplicate=False, symlink=False, executable=True):
        path = self.root / "package.tar.gz"
        with tarfile.open(path, "w:gz") as archive:
            launcher = tarfile.TarInfo("AmphetamineNet/AmphetamineNet")
            header = b"\x7fELF\x02\x01" + bytes(12) + b"\x3e\0"
            launcher.size = len(header)
            launcher.mode = 0o755 if executable else 0o644
            archive.addfile(launcher, io.BytesIO(header))
            member = tarfile.TarInfo(DLL_PATH)
            if symlink:
                member.type = tarfile.SYMTYPE
                member.linkname = "elsewhere.dll"
                archive.addfile(member)
            else:
                member.size = len(DLL_DATA)
                archive.addfile(member, io.BytesIO(DLL_DATA))
                if duplicate:
                    archive.addfile(member, io.BytesIO(DLL_DATA))
        return path

    def test_require_launchers_before_reading_version(self):
        with self.assertRaisesRegex(PackageVersionError, "launcher"):
            verify_package(self.write_zip(launcher=False), "win-x64", "1.3.0")
        with self.assertRaisesRegex(PackageVersionError, "launcher"):
            verify_package(self.write_tar(executable=False), "linux-x64", "1.3.0")

    def assembly_metadata(self, arguments, *, cwd, **kwargs):
        self.assertEqual(arguments[0], "pwsh")
        self.assertEqual((Path(cwd) / "AmphetamineNet.dll").read_bytes(), DLL_DATA)
        return subprocess.CompletedProcess(arguments, 0, b"AmphetamineNet\n1.3.0\n1.3.0-rc.2+abcd\n")

    @patch("package_versions.subprocess.run")
    def test_reads_the_packaged_dll_and_keeps_prerelease(self, run):
        run.side_effect = self.assembly_metadata
        for rid, path in (("win-x64", self.write_zip()), ("linux-x64", self.write_tar())):
            with self.subTest(rid=rid):
                verify_package(path, rid, "1.3.0-rc.2")
                for version in ("1.3.0", "1.3.0-rc.1"):
                    with self.assertRaisesRegex(PackageVersionError, "Informational version"):
                        verify_package(path, rid, version)

    @patch("package_versions.subprocess.run")
    def test_rejects_stale_assembly_even_if_informational_version_matches(self, run):
        run.return_value.stdout = b"AmphetamineNet\n1.2.0\n1.3.0\n"
        with self.assertRaisesRegex(PackageVersionError, "Assembly version"):
            verify_package(self.write_zip(), "win-x64", "1.3.0")

    @patch("package_versions.subprocess.run")
    def test_rejects_wrong_binary_identity(self, run):
        run.return_value.stdout = b"AnotherAssembly\n1.3.0\n1.3.0\n"
        with self.assertRaisesRegex(PackageVersionError, "AmphetamineNet assembly metadata"):
            verify_package(self.write_zip(), "win-x64", "1.3.0")

    @patch("package_versions.subprocess.run")
    def test_rejects_missing_duplicate_and_linked_dll(self, run):
        with self.assertRaisesRegex(PackageVersionError, "Expected a single"):
            verify_package(self.write_zip("elsewhere/AmphetamineNet.dll"), "win-x64", "1.3.0")
        with self.assertRaisesRegex(PackageVersionError, "Duplicate"):
            verify_package(self.write_tar(duplicate=True), "linux-x64", "1.3.0")
        with self.assertRaisesRegex(PackageVersionError, "regular file"):
            verify_package(self.write_tar(symlink=True), "linux-x64", "1.3.0")
        run.assert_not_called()

    @patch("package_versions.shutil.which", return_value="7zz")
    @patch("package_versions.read_dmg_prefix")
    def test_checks_both_macos_versions_and_architecture(self, read_prefix, which):
        for rid, header in (("osx-arm64", ARM_HEADER), ("osx-x64", INTEL_HEADER)):
            with self.subTest(rid=rid):
                read_prefix.side_effect = self.dmg_reader(header)
                verify_package(self.root / "package.dmg", rid, "1.3.0-rc.2")

    @patch("package_versions.shutil.which", return_value="7zz")
    @patch("package_versions.read_dmg_prefix")
    def test_rejects_stale_macos_build_version_and_wrong_architecture(self, read_prefix, which):
        path = self.root / "package.dmg"
        read_prefix.side_effect = self.dmg_reader(ARM_HEADER, CFBundleVersion="1.3.0-rc.1")
        with self.assertRaisesRegex(PackageVersionError, "CFBundleVersion"):
            verify_package(path, "osx-arm64", "1.3.0-rc.2")
        read_prefix.side_effect = self.dmg_reader(ARM_HEADER, CFBundleShortVersionString="1.3.0-rc.1")
        with self.assertRaisesRegex(PackageVersionError, "CFBundleShortVersionString"):
            verify_package(path, "osx-arm64", "1.3.0-rc.2")
        read_prefix.side_effect = self.dmg_reader(INTEL_HEADER)
        with self.assertRaisesRegex(PackageVersionError, "Mach-O header"):
            verify_package(path, "osx-arm64", "1.3.0-rc.2")

    @patch("package_versions.shutil.which", return_value="7zz")
    @patch("package_versions.read_dmg_prefix", return_value=b"not a plist")
    def test_rejects_malformed_macos_plist(self, read_prefix, which):
        with self.assertRaisesRegex(PackageVersionError, "Invalid Info.plist"):
            verify_package(self.root / "package.dmg", "osx-x64", "1.3.0")

    def dmg_reader(self, header, **overrides):
        info = {
            "CFBundleExecutable": "AmphetamineNet",
            "CFBundleShortVersionString": "1.3.0-rc.2",
            "CFBundleVersion": "1.3.0-rc.2",
            **overrides,
        }
        data = {PLIST_PATH: plistlib.dumps(info), MACHO_PATH: header}
        return lambda tool, path, member, limit: data[member][:limit]


if __name__ == "__main__":
    unittest.main()
