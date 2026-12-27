"""Publication fault injection uses private temporary files. No project assets are modified."""
from copy import deepcopy
import json
import os
from pathlib import Path
import unittest
from unittest.mock import patch

import sync_brief as sync

inv = sync.inv
unittest.addModuleCleanup(sync.cleanup.after_validation, "sync-tests")


class SyncChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.record = inv.verify()

    def test_fresh_unity_and_canonical_json_produce_identical_page_and_zip(self):
        saved = self.record["snapshot"]
        raw = {k: saved[k] for k in reversed(saved)}
        first = inv.capture(raw)
        second = json.loads(inv.encoded(first))
        p, a = sync.compose(first)
        _, b = sync.compose(second)
        self.assertEqual(a, b)
        self.assertEqual(p["inventory"], inv.project(second)["inventory"])
        with sync.cleanup.workspace("check") as f, sync.cleanup.workspace("check") as g:
            z = sync.package_brief.build
            page = a[sync.PAGE]
            self.assertEqual(z(Path(f),sync.PAGE.name,page,inv.read(sync.MANUAL)),
                             z(Path(g),sync.PAGE.name,page,inv.read(sync.MANUAL)))

    def test_shader_line_endings_are_portable_but_changes_still_invalidate_the_art_inventory(self):
        with sync.cleanup.workspace("check") as folder:
            shader = Path(folder) / "Partner.shader"
            source = b'Shader "Sample/Partner"\n{\n}\n'
            shader.write_bytes(source)
            original = inv.digest(shader)
            shader.write_bytes(source.replace(b"\n", b"\r\n"))
            self.assertEqual(inv.digest(shader), original)
            shader.write_bytes(source.replace(b"Sample/Partner", b"Sample/Repaint"))
            self.assertNotEqual(inv.digest(shader), original)

    def test_stale_prefab_and_dependency_prevent_publication(self):
        record = deepcopy(self.record)
        record["snapshot"]["prefabs"].append("Assets/Removed.prefab")
        with self.assertRaisesRegex(SystemExit, "Prefab"):
            inv.verify(record)
        record = deepcopy(self.record)
        dep = next(p for p in record["files"] if p.endswith(".mat"))
        record["files"][dep] = "stale"
        with self.assertRaisesRegex(SystemExit, "文件已改变"):
            inv.verify(record)

    def test_broken_formal_mapping_fails_but_draft_is_listed(self):
        record = deepcopy(self.record)
        snapshot = record["snapshot"]
        role = snapshot["roles"][0]
        template = next(t for t in snapshot["templates"] if t["path"] == role["path"])
        template["error"] = "故意破坏"
        with self.assertRaisesRegex(SystemExit, "绑定"):
            inv.validate(snapshot)
        template["error"] = ""
        paths = {r["path"] for r in snapshot["roles"]}
        candidate = next(t for t in snapshot["templates"] if t["path"] not in paths)
        candidate["error"] = "故意破坏 <script> & 文件"
        inv.validate(snapshot)
        project, files = sync.compose(record)
        self.assertTrue(next(t for t in project["templates"] if t["path"] == candidate["path"])["error"])
        self.assertIn("待修", files[sync.guide.SOURCE].decode())
        self.assertNotIn("故意破坏 <script>", files[sync.guide.PAGE].decode())
        self.assertNotIn("故意破坏 <script>", files[sync.PAGE].decode())

    def test_rule_edits_do_not_change_the_shared_standard(self):
        source = inv.read(sync.guide.SOURCE)
        role = self.record["snapshot"]["roles"]
        rows, general = sync.instructions(source, role)
        added = source.replace("<!-- END BRIEF RULES -->",
                               "| Elephant | 检查 | 核对鼻子 |" + "\n\n<!-- END BRIEF RULES -->")
        rules, other = sync.instructions(added,role)
        self.assertEqual(general,other)
        self.assertEqual(rules,rows+[["Elephant","检查","核对鼻子"]])
        with self.assertRaisesRegex(SystemExit, "三列"):
            sync.instructions(added.replace("| Elephant | 检查","| UnknownRole | 检查"),role)
        with self.assertRaisesRegex(SystemExit, "标记"):
            sync.instructions(source.replace("<!-- END BRIEF RULES -->",""),role)

    def test_atomic_rename_failure_rolls_back_and_unchanged_file_keeps_timestamp(self):
        with sync.cleanup.workspace("check") as temp, patch.object(sync, "ROOT", Path(temp).resolve()):
            root = sync.ROOT
            staging = root / "staging"
            staging.mkdir()
            page, archive, new = root/"page.html", root/"bundle.zip", root/"new.json"
            page.write_bytes(b"old\n")
            archive.write_bytes(b"previous")
            when = page.stat().st_mtime_ns
            self.assertEqual(sync.install(staging,{page:b"old\n"}),[])
            self.assertEqual(when,page.stat().st_mtime_ns)
            replace = os.replace
            def refused(src,dest):
                if dest == archive:
                    raise PermissionError("模拟 ZIP 被占用")
                return replace(src,dest)
            with patch.object(sync.os, "replace", side_effect=refused):
                with self.assertRaises(PermissionError):
                    sync.install(staging,{page:b"new",new:b"temporary",archive:b"failed"})
            self.assertEqual(page.read_bytes(),b"old\n")
            self.assertEqual(archive.read_bytes(),b"previous")
            self.assertFalse(new.exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
