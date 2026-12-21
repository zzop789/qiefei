"""Validate one local disposable Unity clone, then release only proven duplicate package caches.

Without --editor this prints a preview and cannot delete anything. Normal editor and web
checks never enter this path. A clone must have been made from the current checkout.
"""
from __future__ import annotations

import argparse
from fnmatch import fnmatchcase
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import subprocess
import sys
from uuid import uuid4

sys.dont_write_bytecode = True
import cleanup
from package_brief import BUNDLE

LAB = re.compile(r"ArtSync-[0-9]{8}/(?:Base|Funny|Release)")
PACKAGE = re.compile(r"(com\.unity\.[a-z0-9.-]+)@[0-9a-f]{12}")
VERSION = "ProjectSettings/ProjectVersion.txt"
LOCK = "Packages/packages-lock.json"


def idle(project):
    if os.path.lexists(project / "Temp/UnityLockfile"):
        raise ValueError("独立检出仍被 Unity 占用，跳过缓存清理")


def checkout(name):
    if not LAB.fullmatch(name):
        raise ValueError("只能使用 .utmp 下的 ArtSync-日期/Base、Funny 或 Release 独立检出")
    project = cleanup.checked_directory(cleanup.ROOT / ".utmp" / name)
    cleanup.checked_directory(project / ".git")  # excludes linked worktrees and external checkouts
    idle(project)

    def git(*args):
        result = subprocess.run(["git", "-C", str(project), *args], capture_output=True, encoding="utf-8")
        if result.returncode:
            raise ValueError("无法核对检出来源或 Library 未被忽略")
        return result.stdout.strip()

    origin = Path(git("config", "--get", "remote.origin.url"))
    if (Path(git("rev-parse", "--show-toplevel")).resolve() != project or
            not origin.is_absolute() or origin.resolve() != cleanup.ROOT or
            git("ls-files", "--", "Library", "Builds/" + BUNDLE.name)):
        raise ValueError("检出来源不匹配或临时输出已入库")
    git("check-ignore", "-q", "Library/PackageCache/probe")
    for item in (VERSION, LOCK):
        if (project / item).read_text(encoding="utf-8-sig") != (cleanup.ROOT / item).read_text(encoding="utf-8-sig"):
            raise ValueError("Unity 版本或依赖锁文件不一致")
    return project


def inventory(directory):
    """Collect file identities, rejecting redirects and hardlinks before reading any content."""
    files, dirs = {}, []

    def scan(folder):
        dirs.append(folder.relative_to(directory))
        for item in folder.iterdir():
            info = item.lstat()
            if not cleanup.ordinary(info) or item.name.casefold() in (".git", ".svn"):
                raise ValueError("含重定向或检出")
            if stat.S_ISDIR(info.st_mode):
                scan(item)
            elif stat.S_ISREG(info.st_mode) and info.st_nlink == 1:
                files[item.relative_to(directory)] = info
            else:
                raise ValueError("含硬链接或特殊文件")

    scan(cleanup.checked_directory(directory))
    return files, dirs


def equal(first, second, size):
    block = min(size + 1, 256 * 1024)
    with first.open("rb") as a, second.open("rb") as b:
        while True:
            chunk = a.read(block)
            if chunk != b.read(block):
                return False
            if not chunk:
                return True


def unchanged(path, old):
    now = path.lstat()
    return (cleanup.ordinary(now) and now.st_nlink == 1 and os.path.samestat(now, old)
            and now.st_size == old.st_size and now.st_mtime_ns == old.st_mtime_ns)


def invalidate_index(project, report):
    # Unity 6000.4 trusts this generated index even when cached packages are missing.
    # Retire it before the first rename so a crash cannot leave a stale package list.
    if "packageIndex" in report:
        return
    manager = project / "Library/PackageManager"
    index = manager / "ProjectCache"
    if not os.path.lexists(index):
        return
    cleanup.checked_directory(manager)
    checksum = manager / "ProjectCache.md5"
    context = manager / "projectResolution.json"
    states = {}
    rules, _ = cleanup.read_rules()
    for item in (index, checksum, context):
        info = item.lstat()
        if not cleanup.ordinary(info) or not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
            raise ValueError("包索引存在重定向或硬链接")
        states[item] = info
    content = index.read_bytes()
    project_path = json.loads(context.read_bytes()).get("context", {}).get("projectPath", "")
    # Only compare Unity's own integrity field. A custom or incomplete index is never altered.
    if (Path(project_path) != project / "Packages" or not content.startswith(b"m_ProjectFiles:") or
            hashlib.md5(content, usedforsecurity=False).hexdigest() != checksum.read_text().strip().lower() or
            any(cleanup.kept(item.name, rules) for item in (index, checksum))):
        raise ValueError("包索引受保护或与检出不一致")
    idle(project)
    for item in (index, checksum):
        if not unchanged(item, states[item]):
            raise ValueError("包索引发生变化")
        if not report["preview"]:
            item.unlink()
        report["bytes"] += states[item].st_size
        cleanup.record(report, "planned" if report["preview"] else "removed", item, "下次启动重新解析依赖")
    report["packageIndex"] = index.relative_to(cleanup.ROOT).as_posix()


def duplicate(project, folder, archived, package_id, version, report):
    source = cleanup.ROOT / "Library/PackageCache" / folder.name
    if not source.is_dir():
        raise ValueError("主工程没有同名缓存副本")
    files, dirs = inventory(folder)
    original, expected = inventory(source)
    if Path("package.json") not in original:
        raise ValueError("找不到参考包描述")
    info = json.loads((source / "package.json").read_bytes())
    # A previous interrupted run can leave a verified subset in the private holding folder.
    if (not isinstance(info, dict) or info.get("name") != package_id or info.get("version") != version or
            not files.keys() <= original.keys() or not set(dirs) <= set(expected) or
            (not archived and (files.keys() != original.keys() or set(dirs) != set(expected)))):
        raise ValueError("包身份或目录内容不同")
    for rel, before in files.items():
        if before.st_size != original[rel].st_size or not equal(folder / rel, source / rel, before.st_size):
            raise ValueError("缓存内容不同 " + rel.as_posix())
    size = sum(entry.st_size for entry in files.values())
    if report["preview"]:
        if not archived:
            invalidate_index(project, report)
        cleanup.record(report, "planned", folder, f"完整副本，{len(files)} 个文件", len(files))
        report["bytes"] += size
        return
    idle(project)
    target = folder
    if not archived:
        # Remove a complete, verified package from Unity's view in one rename. A busy or
        # changed package stays intact. A later validation can resume an interrupted cleanup.
        destination = cleanup.checked_directory(project / "Library/QiefeiArtBrief/verified-packages", create=True)
        target = destination / folder.name
        if os.path.lexists(target):
            raise ValueError("上次清理未完成，暂不处理新缓存")
        cleanup.checked_directory(folder)
        current, current_dirs = inventory(folder)
        if (current.keys() != files.keys() or set(current_dirs) != set(dirs)
                or any(not unchanged(folder / rel, before) for rel, before in files.items())):
            raise ValueError("缓存已变化")
        invalidate_index(project, report)
        idle(project)
        folder.rename(target)
    cleanup.checked_directory(target)
    for rel in reversed(dirs):
        directory = target / rel
        if not cleanup.ordinary(directory.lstat()) or directory.resolve(strict=True) != directory:
            raise ValueError("目录在检查期间改变")
    for rel, before in files.items():
        item = target / rel
        if not unchanged(item, before) or not unchanged(source / rel, original[rel]):
            raise OSError("比对期间文件已变化 " + str(rel))
        item.unlink()
        report["bytes"] += before.st_size
        report["removed"] += 1
    for rel in reversed(dirs):
        (target / rel).rmdir()
    cleanup.record(report, "removed", folder, f"已核对副本，{len(files)} 个文件", 0)


def finish(project, report, keep, generated=None):
    if not LAB.fullmatch(project.relative_to(cleanup.ROOT / ".utmp").as_posix()):
        raise ValueError("只允许校验程序自己的独立检出")
    idle(project)
    if generated is not None:
        # Only the copy created in this invocation, after --check-package verified every byte.
        # The production archive and pre-existing checkout files are never cleanup candidates.
        archive = cleanup.checked_directory(project / "Builds") / BUNDLE.name
        rules, _ = cleanup.read_rules()
        if cleanup.kept(archive.name, rules):
            cleanup.record(report, "kept", archive, "包在保留名单中")
        elif not stat.S_ISREG(generated.st_mode) or not unchanged(archive, generated):
            cleanup.record(report, "skipped", archive, "本次临时包已变化")
        elif not report["preview"]:
            archive.unlink()
            report["bytes"] += generated.st_size
            cleanup.record(report, "removed", archive, "本次校验生成并复核的测试包")
    dependencies = json.loads((cleanup.ROOT / LOCK).read_bytes())["dependencies"]
    for archived, location in ((True, "Library/QiefeiArtBrief/verified-packages"), (False, "Library/PackageCache")):
        base = project / location
        if not base.exists():
            continue
        for folder in sorted(cleanup.checked_directory(base).iterdir()):
            match = PACKAGE.fullmatch(folder.name)
            name = match[1] if match else ""
            package = dependencies.get(name, {})
            if (not name or not package.get("version") or package.get("source") not in ("registry", "builtin")
                    or any(fnmatchcase(name, pattern) for pattern in keep)):
                cleanup.record(report, "kept", folder, "包受保护或来源未确认")
                continue
            try:
                duplicate(project, folder, archived, name, package["version"], report)
            except ValueError as error:
                cleanup.record(report, "skipped", folder, str(error))
            except OSError as error:
                cleanup.record(report, "errors", folder, str(error))


def main():
    parser = argparse.ArgumentParser(description="检查独立检出的重复包。不指定编辑器时只预览。")
    parser.add_argument("lab", help="相对 .utmp 的独立检出名，例如 ArtSync-20261221/Base")
    parser.add_argument("--editor", type=Path, help="指定 Unity 编辑器则执行实际扫描与校验，省略时只预览")
    args = parser.parse_args()
    project = checkout(args.lab)
    generated = None

    def callback(report, keep):
        finish(project, report, keep, generated)

    if not args.editor:
        report = cleanup.sweep(finish=callback)
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return int(bool(report["errors"]))

    editor = args.editor.resolve(strict=True)
    if not editor.is_file() or editor.name.lower() not in ("unity", "unity.exe"):
        raise SystemExit("请指定 Unity 编辑器路径")
    root = cleanup.checked_directory(project / "Library/QiefeiArtBrief", create=True)
    with (root / "validation.lock").open("a+b") as handle:
        cleanup.lock(handle)
        archive = project / "Builds" / BUNDLE.name
        if os.path.lexists(archive.parent):
            cleanup.checked_directory(archive.parent)
        existing = os.path.lexists(archive)
        log = project.parent / (project.name + "-validate-" + uuid4().hex[:8] + ".log")
        verified = False
        try:
            cmd = [str(editor), "-batchmode", "-nographics", "-projectPath", str(project),
                   "-logFile", str(log), "-quit", "-executeMethod", "Qiefei.ArtBriefSync.SyncBatch"]
            result = subprocess.run(cmd, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
            if result.returncode:
                raise ValueError(f"Unity 退出码 {result.returncode}，请查阅 {log}")
            status = next((line for line in log.read_text(encoding="utf-8", errors="replace").splitlines()
                           if line.startswith("QIEFEI_ART_BRIEF_OK ")), "")
            if not status:
                raise ValueError("Unity 未报告美术校验通过")
            if not existing and "UPDATED " in status and BUNDLE.name in status:
                generated = archive.lstat()
            subprocess.run([sys.executable, "-B", "-X", "utf8", "docs/design/art-brief/sync_brief.py",
                            "--check-package"], cwd=project, check=True)
            verified = True
        finally:
            # Keep import caches for investigation on failure. Always finish normal scratch work.
            if not verified:
                cleanup.after_validation("unity-lab")
            else:
                checkout(args.lab)
                report = cleanup.sweep(True, "unity-lab", callback)
                print("Unity", log, "·", report["removed"], "个文件，", report["bytes"], "字节，",
                      report["kept"], "项保留，", report["skipped"], "项跳过，", report["errors"], "项未完成")
    return int(bool(report["errors"]))


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        raise SystemExit("独立检出校验未完成 " + str(error)) from None
