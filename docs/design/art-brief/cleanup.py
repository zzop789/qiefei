"""Sweep only validation work owned by this checkout. With no arguments this is a preview."""
from __future__ import annotations

import argparse
from contextlib import contextmanager
from fnmatch import fnmatchcase
import json
import os
from pathlib import Path
import re
import stat
import sys
import time
from uuid import uuid4

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
CACHE = ROOT / "Library/QiefeiArtBrief"
RULES = HERE / "cleanup-keep.json"
OWNER = ".qf-validation"
RUN = re.compile(r"(?:stage|package|browser|check)-[0-9a-f]{32}")
PROTECTED = {".git", ".svn", "assets", "artsource", "packages", "projectsettings", "usersettings", "docs", "builds"}
SOURCE = {".cs", ".py", ".cjs", ".js", ".ps1", ".meta", ".unity", ".prefab", ".blend", ".fbx"}


def read_rules():
    data = json.loads(RULES.read_text(encoding="utf-8-sig"))
    if not isinstance(data, dict) or set(data) != {"version", "keep", "keepPackages"} or data["version"] != 1:
        raise ValueError("无法识别清理保留名单")
    rules = data["keep"]
    if not isinstance(rules, list) or not rules:
        raise ValueError("保留名单不能为空")
    for rule in rules:
        if (not isinstance(rule, str) or rule != rule.strip() or any(c in rule for c in "\\:\0") or
                any(s in ("", ".", "..") for s in rule.removesuffix("/").split("/"))):
            raise ValueError("保留项须为临时目录内的相对路径")
    packages = data["keepPackages"]
    if not isinstance(packages, list) or any(not isinstance(p, str) or
                                            not re.fullmatch(r"[a-z0-9.*_-]+", p) for p in packages):
        raise ValueError("包保留名单须使用小写包名，可用 * 匹配")
    return [s.casefold() for s in rules], packages


def kept(relative, rules):
    parts = relative.casefold().split("/")
    if PROTECTED.intersection(parts) or Path(parts[-1]).suffix in SOURCE:
        return True
    for rule in rules:
        # A plain filename pattern applies at any depth. A slash anchors it to this run.
        pattern = rule.removesuffix("/")
        if "/" not in pattern:
            if any(fnmatchcase(name, pattern) for name in parts):
                return True
        elif any(fnmatchcase("/".join(parts[:n]), pattern) for n in range(1, len(parts)+1)):
            return True
    return False


def ordinary(info):
    return not (stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT)


def checked_directory(path, create=False):
    """No link in any component, including junctions on Windows. Never follow an alternate root."""
    current = ROOT
    for component in path.relative_to(ROOT).parts:
        if component in ("", ".", ".."):
            raise ValueError("非法临时路径")
        current /= component
        if create:
            current.mkdir(exist_ok=True)
        info = current.lstat()
        if not ordinary(info) or not stat.S_ISDIR(info.st_mode) or current.resolve(strict=True) != current:
            raise ValueError("临时目录存在链接或重定向 " + str(current))
    return current


def lock(handle):
    """Non-blocking. A crash releases the OS lock, allowing the next validation to finish cleanup."""
    handle.seek(0)
    if os.name == "nt":
        import msvcrt
        msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
    else:
        import fcntl
        fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)


def token(run):
    return ("QiefeiArtBrief/scratch/1\n" + run.name + "\n").encode("ascii")


@contextmanager
def workspace(kind):
    run = CACHE / "work" / (kind + "-" + uuid4().hex)
    if not RUN.fullmatch(run.name) or run.parent != CACHE / "work":
        raise ValueError("未知校验用途")
    checked_directory(run.parent, create=True)
    run.mkdir()
    with (run / OWNER).open("xb+") as owner:
        lock(owner)
        owner.write(token(run))
        owner.flush()
        # Keep control state outside the data subtree. The packager must never see it.
        data = run / "data"
        data.mkdir()
        yield data


def record(report, kind, path, reason="", count=1):
    report[kind] += count
    if len(report["details"]) < 100 or kind == "errors":
        report["details"].append(dict(result=kind, path=path.relative_to(ROOT).as_posix(), reason=reason))


def visit(folder, base, rules, report, apply):
    if (folder / ".git").exists():
        record(report, "kept", folder, "工程检出")
        return
    for item in sorted(folder.iterdir()):
        try:
            before = item.lstat()
            if not ordinary(before) or item.resolve(strict=True) != item:
                record(report, "skipped", item, "链接或重定向")
            elif kept(item.relative_to(base).as_posix(), rules):
                record(report, "kept", item, "保留名单或受保护的文件")
            elif stat.S_ISDIR(before.st_mode):
                visit(item, base, rules, report, apply)
                if apply and not any(item.iterdir()):
                    item.rmdir()
            elif not stat.S_ISREG(before.st_mode) or before.st_nlink != 1:
                record(report, "skipped", item, "非普通文件或有硬链接")
            else:
                if apply:
                    checked_directory(item.parent)
                    now = item.lstat()
                    if (not ordinary(now) or now.st_nlink != 1 or not os.path.samestat(before, now)
                            or before.st_size != now.st_size or before.st_mtime_ns != now.st_mtime_ns):
                        record(report, "skipped", item, "检查期间已变动")
                        continue
                    item.unlink()
                report["bytes"] += before.st_size
                record(report, "removed" if apply else "planned", item)
        except OSError as error:
            record(report, "errors", item, str(error))


def clean_run(run, rules, report, apply):
    if not RUN.fullmatch(run.name):
        record(report, "skipped", run, "未登记的目录")
        return
    checked_directory(run)
    marker = run / OWNER
    info = marker.lstat()
    if not ordinary(info) or not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
        record(report, "skipped", run, "无效的归属标记")
        return
    with marker.open("r+b") as owner:
        try:
            lock(owner)
        except OSError:
            record(report, "skipped", run, "正在校验或无法锁定")
            return
        if owner.read(128) != token(run):
            record(report, "skipped", run, "归属标记不匹配")
            return
        data = run / "data"
        if data.exists():
            visit(checked_directory(data), data, rules, report, apply)
            if apply and not any(data.iterdir()):
                data.rmdir()
        finished = apply and all(child == marker for child in run.iterdir())
    if finished:
        checked_directory(run)
        if os.path.samestat(info, marker.lstat()):
            marker.unlink()
            run.rmdir()


def sweep(apply=False, origin="manual", finish=None):
    report = dict(origin=origin, time=time.strftime("%Y-%m-%d %H:%M:%S"), preview=not apply,
                  removed=0, planned=0, kept=0, skipped=0, errors=0, bytes=0, details=[])
    try:
        rules, packages = read_rules()
        work = CACHE / "work"
        if work.exists():
            for run in sorted(checked_directory(work).iterdir()):
                try:
                    clean_run(run, rules, report, apply)
                except (OSError, ValueError) as error:
                    record(report, "skipped" if isinstance(error, FileNotFoundError) else "errors", run, str(error))
        # Only the isolated Unity runner can nominate its own completed checkout.
        if finish:
            finish(report, packages)
    except (OSError, ValueError) as error:
        record(report, "errors", CACHE, str(error))
    if apply:
        checked_directory(CACHE, create=True)
        temp = CACHE / ("cleanup-" + uuid4().hex + ".tmp")
        out = temp.open("x", encoding="utf-8")
        try:
            with out:
                json.dump(report, out, ensure_ascii=False, indent=2)
            os.replace(temp, CACHE / ("last-unity-cleanup.json" if finish else "last-cleanup.json"))
        except BaseException:
            temp.unlink(missing_ok=True)
            raise
    return report


def after_validation(origin):
    # A cleanup error must not mask the original check failure or revoke a valid publication.
    try:
        report = sweep(True, origin)
        if report["errors"]:
            print("临时文件清理有未完成项，详见 Library/QiefeiArtBrief/last-cleanup.json", file=sys.stderr)
    except Exception as error:
        print("未完成临时文件清理", error, file=sys.stderr)


def main():
    parser = argparse.ArgumentParser(description="预览美术校验的临时文件。只处理本检出登记的工作目录。")
    parser.add_argument("--apply", action="store_true", help="清理已完成校验的临时文件，省略则仅预览")
    parser.add_argument("--origin", default="manual", choices=["manual", "node", "unity"])
    args = parser.parse_args()
    report = sweep(args.apply, args.origin)
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return int(bool(report["errors"]))


if __name__ == "__main__":
    raise SystemExit(main())
