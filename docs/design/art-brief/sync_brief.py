"""Publish a verified Unity snapshot, two guides and the offline handoff as a single transaction."""
from __future__ import annotations

import argparse
import base64
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import sys
import time

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "actor-template"))
try:
    import markdown
except ImportError:
    raise SystemExit("请为 Python 3.10+ 安装 Markdown 3.7，再同步。")
import inventory as inv
from inventory import CURRENT, DOCS, ROOT, read, require, signature
import sync_standard as guide
import package_brief
import cleanup

PAGE = DOCS / "大飞企鹅-3D美术需求单.html"
POSES = DOCS / "stage-2-evidence/actor-poses.png"
MANUAL = DOCS / "art-brief.md"
CACHE = ROOT / "Library/QiefeiArtBrief"
BUNDLE = package_brief.BUNDLE


def instructions(source, roles):
    """Keep editable art direction in the existing Markdown and both audiences on the same rows."""
    first, last = guide.manual_parts(source)
    begin, end = "<!-- BEGIN BRIEF RULES -->", "<!-- END BRIEF RULES -->"
    manual = first + last
    require(manual.count(begin) == manual.count(end) == 1 and manual.index(begin) < manual.index(end),
            "请保留制作要求表的两个标记。")
    table = manual.split(begin)[1].split(end)[0]
    rows = [line.strip() for line in table.splitlines() if line.strip()]
    require(len(rows) >= 2 and rows[0] == "| 范围 | 检查主题 | 制作要求 |" and rows[1] == "| --- | --- | --- |",
            "请保留制作要求表的三列表头。")
    allowed = {"全部", "独立资产", "角色模板", *(role["id"] for role in roles)}
    rules = []
    for line in rows[2:]:
        parts = [s.strip() for s in line.strip("|").split("|")]
        require(line.startswith("|") and line.endswith("|") and len(parts) == 3 and all(parts)
                and parts[0] in allowed and not re.search(r"[<>]", line),
                "制作要求须为三列纯文字，请检查范围和分隔符 " + line[:120])
        rules.append(parts)
    return rules, manual.split(begin)[0] + manual.split(end)[1]


def contract(record=None) -> dict:
    record = record if record is not None else inv.verify()
    result = inv.project(record)
    # Never let an unrelated candidate invalidate a report. The standard covers shared rules.
    # The editor stores separate role and selected-input revisions on each saved order.
    result["rules"], standard = instructions(read(guide.SOURCE), result["roles"])
    result["stamp"] = signature([result["unity"], result["sockets"], read(HERE / "brief.js"), standard,
                                 *(record["files"][k] for k in [inv.GATE, inv.TEMPLATE, inv.DRIVER])])
    return result


def render(project: dict) -> str:
    require(POSES.read_bytes()[16:24] == (1256).to_bytes(4, "big") + (1378).to_bytes(4, "big"),
            "参考图尺寸已变更，请重新核对六个角色的取景")
    atlas = base64.b64encode(POSES.read_bytes()).decode("ascii")
    source_pose = base64.b64encode((DOCS / "actor-template/glide.png").read_bytes()).decode("ascii")
    manual = markdown.markdown(read(MANUAL), extensions=["tables", "fenced_code"])
    parts = {
        "STYLES": read(HERE / "style.css").replace("/*POSES*/", f"url(data:image/png;base64,{atlas})"),
        "HELP": manual,
        "LOGIC": read(HERE / "brief.js"),
        "SHARED": read(HERE / "shared.js"),
        "PANEL": read(HERE / "project-panel.js"),
        "EDITOR": read(HERE / "editor.js"),
    }
    html = read(HERE / "shell.html")
    embedded = {**project, "sourcePose": "data:image/png;base64," + source_pose}
    embedded["release"] = signature([embedded, html, parts])
    parts["PROJECT"] = json.dumps(embedded, ensure_ascii=False, separators=(",", ":"), sort_keys=True).replace("<", r"\u003c")
    for key, value in parts.items():
        marker = f"<!-- {key} -->"
        require(html.count(marker) == 1, "缺少唯一的模板标记 " + key)
        if key in ("LOGIC", "SHARED", "PANEL", "EDITOR"):
            require("</script" not in value.lower(), "脚本中有未转义的结束标签 " + key)
        html = html.replace(marker, value)
    return html


@contextmanager
def exclusive():
    """A process lock releases even when an editor is closed during publication."""
    CACHE.mkdir(parents=True, exist_ok=True)
    with (CACHE / "publish.lock").open("a+b") as handle:
        if handle.tell() == 0:
            handle.write(b"0")
            handle.flush()
        handle.seek(0)
        if os.name == "nt":
            import msvcrt
            msvcrt.locking(handle.fileno(), msvcrt.LK_LOCK, 1)
        else:
            import fcntl
            fcntl.flock(handle, fcntl.LOCK_EX)
        yield


def unchanged(path: Path, data: bytes) -> bool:
    if not path.is_file():
        return False
    old = path.read_bytes()
    return old == data if path.suffix == ".zip" else old.replace(b"\r\n", b"\n") == data


def install(folder: Path, outputs: dict[Path, bytes]) -> list[str]:
    """Stage on the target volume. Undo installed files in reverse order if a later rename fails."""
    staged = []
    for path, data in outputs.items():
        if unchanged(path, data):
            continue
        require(ROOT in path.resolve().parents and not path.is_symlink(), "目标路径超出工程 " + str(path))
        path.parent.mkdir(parents=True, exist_ok=True)
        before = path.read_bytes() if path.exists() else None
        temp = folder / ("out-" + str(len(staged)))
        temp.write_bytes(data)
        staged.append((path, temp, before))
    installed = []
    try:
        for path, temp, before in staged:
            require((path.read_bytes() if path.exists() else None) == before, "交付文件被并行修改 " + str(path))
            os.replace(temp, path)
            installed.append((path, temp, before))
    except BaseException:
        for path, temp, before in reversed(installed):
            if before is None:
                path.unlink(missing_ok=True)
            else:
                temp.write_bytes(before)
                os.replace(temp, path)
        raise
    return [path.name for path, _, _ in staged]


def compose(record):
    p = contract(record)
    inventory_text = inv.encoded(record)
    source = guide.generated(read(guide.SOURCE), p)
    standard = guide.page_for(source, inventory_text)
    page = render(p)
    files = {CURRENT: inventory_text.encode(), guide.SOURCE: source.encode(), guide.PAGE: standard.encode(),
             PAGE: page.encode()}
    return p, files


def publish(args):
    with exclusive():
        if args.from_unity == "-":
            record = inv.capture(json.load(sys.stdin), args.started)
        elif args.from_unity:
            path = Path(args.from_unity).resolve()
            require(path.parent == CACHE.resolve() and path.suffix == ".json", "Unity 临时文件位置不符")
            snapshot = json.loads(read(path))
            record = inv.capture(snapshot, args.started)
        else:
            record = inv.verify(refresh_sources=True)
        p, files = compose(record)
        with cleanup.workspace("stage") as folder:
            bundle = package_brief.build(folder, PAGE.name, files[PAGE], read(MANUAL))
            # Resource import, source saves and a running publisher may overlap. Never commit a mixed version.
            latest = inv.verify(record)
            require(files == compose(latest)[1], "生成期间规范或网页源码发生改变，等待下一次同步。")
            changed = install(folder, {**files, BUNDLE: bundle})
        summary = describe(p) + " · " + ("UPDATED " + ", ".join(changed) if changed else "已是最新")
        return summary


def describe(p):
    return f'规范 {p["stamp"]} · 清单 {p["inventory"]} · {len(p["roles"])} 个角色，' + \
           f'{len(p["templates"])} 个模板，{sum(len(r["actions"]) for r in p["roles"])} 个必需槽'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--write", action="store_true", help="用仍匹配的 Unity 记录更新离线交付")
    mode.add_argument("--from-unity", help="由 Unity 编辑器传入校验后的清单")
    mode.add_argument("--project-json", action="store_true", help="输出供测试使用的工程快照")
    mode.add_argument("--check-package", action="store_true", help="同时核对本地最新 ZIP 和示例")
    parser.add_argument("--started", type=int, default=0, help=argparse.SUPPRESS)
    args = parser.parse_args()
    if args.project_json:
        print(json.dumps(contract(), ensure_ascii=True))
    elif args.write or args.from_unity:
        try:
            summary = publish(args)
            print(summary)
        except (Exception, SystemExit) as error:
            summary = "FAILED " + str(error)
            raise SystemExit(summary) from None
        finally:
            if "summary" in locals() and CACHE.exists():
                (CACHE / "last-sync.txt").write_text(time.strftime("%Y-%m-%d %H:%M:%S ") + summary + "\n",
                                                      encoding="utf-8")
    else:
        p, files = compose(inv.verify())
        if args.check_package:
            with cleanup.workspace("package") as folder:
                files[BUNDLE] = package_brief.build(folder, PAGE.name, files[PAGE], read(MANUAL))
        stale = [path.name for path, data in files.items() if not unchanged(path, data)]
        require(not stale, "文件需要同步 " + "、".join(stale) + "。请执行 sync_brief.py --write")
        print("OK", describe(p), "· 清单、正文及离线页一致" + ("，离线包一致" if args.check_package else ""))


if __name__ == "__main__":
    try:
        main()
    finally:
        # --project-json is the private data pipe to the Node suite, which owns its finalizer.
        if "--project-json" not in sys.argv:
            cleanup.after_validation("unity" if "--from-unity" in sys.argv else "sync")
