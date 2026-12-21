"""Exercise the cleaner in a disposable checkout, including files it must leave alone."""
import io
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.dont_write_bytecode = True
import cleanup
import validate_unity as lab

unittest.addModuleCleanup(cleanup.after_validation, "cleanup-tests")


class CleanupChecks(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="qf-sweep-")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        self.cache = self.root / "Library/QiefeiArtBrief"
        self.rules = self.root / "keep.json"
        self.rules.write_bytes(cleanup.RULES.read_bytes())
        overrides = patch.multiple(cleanup, ROOT=self.root, CACHE=self.cache, RULES=self.rules)
        overrides.start()
        self.addCleanup(overrides.stop)

    def put(self, path, content=b"temporary"):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        return path

    def report(self):
        return json.loads((self.cache / "last-cleanup.json").read_text(encoding="utf-8"))

    def test_preview_apply_and_repeat(self):
        with cleanup.workspace("package") as data:
            self.put(data / "sample/test.zip")
            self.put(data / "中文.json")
        preview = cleanup.sweep()
        self.assertEqual((preview["planned"], preview["removed"]), (2, 0))
        self.assertTrue((data / "中文.json").exists())
        self.assertFalse((self.cache / "last-cleanup.json").exists())
        cleanup.after_validation("test")
        actual = self.report()
        self.assertEqual((actual["origin"], actual["removed"], actual["errors"]), ("test", 2, 0))
        self.assertEqual(actual["bytes"], preview["bytes"])
        self.assertFalse(data.parent.exists())
        self.assertEqual(cleanup.sweep(True)["removed"], 0)

    def test_rules_protect_evidence_nested_sources_and_checkouts(self):
        policy = json.loads(self.rules.read_bytes())
        policy["keep"].append("导出/定稿-*.html")
        self.rules.write_text(json.dumps(policy), encoding="utf-8")
        with cleanup.workspace("browser") as data:
            keep = [self.put(data / p) for p in (
                "play.LOG", "run/results.xml", "results.CSV", "保留/草稿.json", "evidence/图.png",
                "导出/定稿-1.html", "Assets/model.bin", "source.fbx", "scene.unity", "x.cs",
                "checkout/.git/HEAD", "checkout/user.txt")]
            temporary = self.put(data / "导出/草稿.html")
        self.assertEqual(cleanup.sweep(True)["removed"], 1)
        self.assertFalse(temporary.exists())
        self.assertTrue(all(p.read_bytes() == b"temporary" for p in keep))
        self.assertEqual(cleanup.sweep(True)["removed"], 0)

    def test_unknown_directories_mismatched_marker_and_other_project_files(self):
        with cleanup.workspace("stage") as data:
            invalid = self.put(data / "mismatch.zip")
        (data.parent / cleanup.OWNER).write_bytes(b"other run")
        keep = [invalid, self.put(self.cache / "work/free/file.tmp"),
                self.put(self.cache / "work" / ("stage-" + "1" * 32) / "data/no-marker.tmp"),
                self.put(self.cache / "snapshot.json"), self.put(self.cache / "publish.lock"),
                self.put(self.root / "Builds/output.zip"), self.put(self.root / "Library/PackageCache/x"),
                self.put(self.root / "Assets/model.prefab"), self.put(self.root / ".utmp/other/temp.bin")]
        report = cleanup.sweep(True)
        self.assertEqual((report["removed"], report["skipped"]), (0, 3))
        self.assertTrue(all(p.exists() for p in keep))
        with self.assertRaises(ValueError):
            with cleanup.workspace("../stage"):
                self.fail("unrecognised producer")

    def test_live_run_is_never_swept_by_another_check(self):
        with cleanup.workspace("check") as active:
            live = self.put(active / "active.json")
            with cleanup.workspace("check") as done:
                self.put(done / "done.json")
            report = cleanup.sweep(True)
            self.assertEqual((report["removed"], report["skipped"]), (1, 1))
            self.assertTrue(live.is_file())
            self.assertFalse(done.exists())
        self.assertEqual(cleanup.sweep(True)["removed"], 1)

    def test_crash_releases_process_lock_and_next_validation_finishes(self):
        program = """
import cleanup, os, sys
from pathlib import Path
cleanup.ROOT = Path(sys.argv[1])
cleanup.CACHE = cleanup.ROOT / "Library/QiefeiArtBrief"
with cleanup.workspace("stage") as work:
    (work / "unfinished.zip").write_bytes(b"unfinished")
    os._exit(9)
"""
        proc = subprocess.run([sys.executable, "-B", "-c", program, str(self.root)], cwd=cleanup.HERE)
        self.assertEqual(proc.returncode, 9)
        self.assertEqual(cleanup.sweep(True)["removed"], 1)
        self.assertFalse(any((self.cache / "work").iterdir()))

    def test_real_failed_publication_runs_finalizer_and_preserves_its_error(self):
        tools = self.root / "docs/design/art-brief"
        for relative in ("cleanup.py", "sync_brief.py", "package_brief.py",
                         "../actor-template/inventory.py", "../actor-template/sync_standard.py"):
            self.put(tools / relative, (cleanup.HERE / relative).read_bytes())
        self.put(tools / "cleanup-keep.json", self.rules.read_bytes())
        with cleanup.workspace("stage") as data:
            self.put(data / "old.tmp")
        old = self.put(self.root / "Builds/大飞企鹅-3D美术需求单-离线包.zip", b"previous")
        proc = subprocess.run([sys.executable, "-B", "-X", "utf8", str(tools / "sync_brief.py"),
                               "--from-unity", "-"], input="{", capture_output=True, encoding="utf-8")
        self.assertNotEqual(proc.returncode, 0)
        self.assertIn("FAILED", proc.stderr)
        self.assertEqual(self.report()["origin"], "unity")
        self.assertEqual(self.report()["removed"], 1)
        self.assertFalse(data.exists())
        self.assertEqual(old.read_bytes(), b"previous")

    def test_changed_file_is_skipped_between_scan_and_unlink(self):
        with cleanup.workspace("check") as data:
            file = self.put(data / "changed.tmp")
        check = cleanup.checked_directory

        def edit(path, create=False):
            if path == data and edit.visited:
                self.put(file, b"edited during cleanup")
            edit.visited |= path == data
            return check(path, create)

        edit.visited = False
        with patch.object(cleanup, "checked_directory", edit):
            report = cleanup.sweep(True)
        self.assertEqual((report["removed"], report["skipped"]), (0, 1))
        self.assertEqual(file.read_bytes(), b"edited during cleanup")

    def test_invalid_or_missing_keep_list_fails_closed(self):
        with cleanup.workspace("stage") as data:
            file = self.put(data / "must-stay.json")
        for value in (b"broken", b'{"version":1,"keep":[],"keepPackages":[]}',
                      b'{"version":1,"keep":["../x"],"keepPackages":[]}',
                      b'{"version":1,"keep":["/"],"keepPackages":[]}',
                      b'{"version":1,"keep":["x"],"keepPackages":[1]}',
                      b'{"version":2,"keep":["x"],"keepPackages":[]}', None):
            with self.subTest(value=value):
                if value is None:
                    self.rules.unlink()
                else:
                    self.rules.write_bytes(value)
                report = cleanup.sweep(True)
                self.assertEqual((report["errors"], report["removed"]), (1, 0))
                self.assertTrue(file.exists())

    def test_hard_link_is_protected(self):
        target = self.put(self.root / "outside.txt")
        with cleanup.workspace("check") as data:
            alias = data / "alias.txt"
            os.link(target, alias)
        self.assertEqual(cleanup.sweep(True)["skipped"], 1)
        self.assertTrue(target.samefile(alias))

    def test_directory_redirect_is_not_followed(self):
        target = self.put(self.root / "outside/file.tmp")
        with cleanup.workspace("stage") as data:
            alias = data / "link"
            try:
                alias.symlink_to(target.parent, target_is_directory=True)
            except OSError:
                # Creating a symlink requires a special Windows privilege. Exercise a reparse point.
                alias.mkdir()
                target = self.put(alias / "nested.tmp")
        original = Path.lstat

        simulated = not alias.is_symlink()

        def lstat(path):
            info = original(path)
            if simulated and path == alias:
                from types import SimpleNamespace
                return SimpleNamespace(st_mode=info.st_mode, st_file_attributes=0x400)
            return info

        with patch.object(Path, "lstat", lstat):
            self.assertEqual(cleanup.sweep(True)["skipped"], 1)
        self.assertEqual(target.read_bytes(), b"temporary")

    def test_denied_file_is_reported_and_original_failure_survives(self):
        with cleanup.workspace("stage") as data:
            locked = self.put(data / "busy.zip")
            self.put(data / "done.txt")
        unlink = Path.unlink

        def deny(path, *args, **kwargs):
            if path == locked:
                raise PermissionError("file in use")
            return unlink(path, *args, **kwargs)

        with self.assertRaisesRegex(RuntimeError, "original validation error"), \
                patch.object(Path, "unlink", deny), patch.object(sys, "stderr", io.StringIO()):
            try:
                raise RuntimeError("original validation error")
            finally:
                cleanup.after_validation("test")
        report = self.report()
        self.assertEqual((report["errors"], report["removed"]), (1, 1))
        self.assertTrue(locked.is_file())
        self.assertEqual(cleanup.sweep(True)["removed"], 1)

    def fake_lab(self):
        project = self.root / ".utmp/ArtSync-20261221/Release"
        group = "com.unity.sample"
        pkg = Path("Library/PackageCache") / (group + "@123456789abc")
        metadata = {"name": group, "version": "1.0.0"}
        deps = {"dependencies": {group: {"source": "registry", "version": "1.0.0"}}}
        for base in (self.root, project):
            self.put(base / lab.LOCK, json.dumps(deps).encode())
            self.put(base / lab.VERSION, b"2026\n")
            self.put(base / pkg / "package.json", json.dumps(metadata).encode())
            self.put(base / pkg / "data/test.dll", b"verified")
        return project, pkg

    def test_duplicate_packages_require_matching_files_and_keep_list(self):
        project, pkg = self.fake_lab()
        output = project / pkg / "data/test.dll"
        original = self.root / pkg / "data/test.dll"
        marker = self.put(project / "Assets/source.prefab")
        run = lambda report, keep: lab.finish(project, report, keep)
        self.assertEqual(cleanup.sweep(finish=run)["planned"], 2)
        self.assertTrue(output.exists())
        self.put(output, b"modified")
        self.assertEqual(cleanup.sweep(True, finish=run)["skipped"], 1)
        self.assertEqual(output.read_bytes(), b"modified")
        self.put(output, b"verified")
        rules = self.rules.read_bytes()
        self.rules.write_text(json.dumps({**json.loads(rules), "keepPackages": ["com.unity.*"]}))
        self.assertEqual(cleanup.sweep(True, finish=run)["kept"], 1)
        self.assertTrue(output.exists())
        self.rules.write_bytes(rules)
        self.assertEqual(cleanup.sweep(True, finish=run)["removed"], 2)
        self.assertFalse((project / pkg).exists())
        self.assertEqual(original.read_bytes(), b"verified")
        self.assertTrue(marker.is_file())

    def test_lab_ignores_unknown_cache_entries_and_rejects_active_editor(self):
        project, pkg = self.fake_lab()
        extra = self.put(project / pkg / "unexpected.txt")
        unlisted = self.put(project / pkg.parent / "other/tmp.bin")
        run = lambda report, keep: lab.finish(project, report, keep)
        report = cleanup.sweep(True, finish=run)
        self.assertEqual((report["removed"], report["kept"], report["skipped"]), (0, 1, 1))
        self.assertTrue(extra.exists() and unlisted.exists())
        self.put(project / "Temp/UnityLockfile")
        self.assertEqual(cleanup.sweep(True, finish=run)["errors"], 1)
        with self.assertRaisesRegex(ValueError, "占用"):
            lab.idle(project)
        for name in ("../Base", "ArtSync-20261221/..", "Assets", str(project), "ArtSync-20261221/Merge"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                lab.checkout(name)
        with self.assertRaises(ValueError):
            lab.finish(self.root, {"preview": False}, [])

    def test_partial_cache_cleanup_can_resume_after_permission_error(self):
        project, pkg = self.fake_lab()
        run = lambda report, keep: lab.finish(project, report, keep)
        unlink = Path.unlink

        def busy(path, *args, **kwargs):
            if path.name == "test.dll":
                raise PermissionError("in use")
            return unlink(path, *args, **kwargs)

        with patch.object(Path, "unlink", busy):
            first = cleanup.sweep(True, finish=run)
        self.assertEqual(first["errors"], 1)
        self.assertFalse((project / pkg).exists())
        later = cleanup.sweep(True, finish=run)
        self.assertEqual(first["removed"] + later["removed"], 2)
        self.assertEqual(later["errors"], 0)
        self.assertTrue((self.root / pkg / "data/test.dll").exists())

    def test_unity_resolution_index_is_invalidated_only_for_verified_duplicates(self):
        project, pkg = self.fake_lab()
        manager = project / "Library/PackageManager"
        context = {"context": {"projectPath": str(project / "Packages")}}
        resolution = self.put(manager / "projectResolution.json", json.dumps(context).encode())
        index = self.put(manager / "ProjectCache", b"m_ProjectFiles:\n")
        signature = hashlib.md5(index.read_bytes(), usedforsecurity=False).hexdigest().encode()
        checksum = self.put(manager / "ProjectCache.md5", b"wrong")
        run = lambda report, keep: lab.finish(project, report, keep)
        self.assertEqual(cleanup.sweep(True, finish=run)["removed"], 0)
        self.assertTrue((project / pkg).exists() and index.exists())
        self.put(checksum, signature)
        preview = cleanup.sweep(finish=run)
        self.assertEqual(preview["planned"], 4)
        self.assertTrue(index.exists() and checksum.exists())
        self.assertEqual(cleanup.sweep(True, finish=run)["removed"], 4)
        self.assertFalse(index.exists() or checksum.exists() or (project / pkg).exists())
        self.assertTrue(resolution.exists() and (self.root / pkg).exists())

    def test_only_the_new_verified_lab_bundle_is_disposable(self):
        project, _ = self.fake_lab()
        output = self.put(project / "Builds" / lab.BUNDLE.name)
        official = self.put(self.root / "Builds" / lab.BUNDLE.name)
        other = self.put(project / "Builds/other.zip")

        def run(info):
            return cleanup.sweep(True, finish=lambda r, _: lab.finish(project, r, ["*"], info))

        self.assertEqual(run(None)["removed"], 0)
        old = output.lstat()
        self.put(output, b"changed")
        self.assertEqual(run(old)["skipped"], 1)
        rules = self.rules.read_bytes()
        self.rules.write_text(json.dumps({**json.loads(rules), "keep": ["*.zip"]}))
        self.assertEqual(run(output.lstat())["removed"], 0)
        self.rules.write_bytes(rules)
        self.assertEqual(run(output.lstat())["removed"], 1)
        self.assertFalse(output.exists())
        self.assertTrue(other.exists() and official.exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
