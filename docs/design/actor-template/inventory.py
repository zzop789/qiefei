"""Read Unity's imported-object inventory. The dated review CSV is evidence, never a live input."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
DOCS = HERE.parent
ROOT = DOCS.parents[1]
CURRENT = HERE / "current-inventory.json"
CATALOG = "Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset"
GATE = "Assets/Qiefei/Editor/ActorAssetBuilder.cs"
EDITOR = "Assets/Qiefei/Editor/ActorTemplateEditor.cs"
TEMPLATE = "Assets/Qiefei/Runtime/Content/ActorArtTemplate.cs"
DRIVER = "Assets/Qiefei/View/ActorReachDriver.cs"
CONTRACT = [CATALOG, GATE, EDITOR, TEMPLATE, DRIVER, "Assets/Qiefei/Runtime/Content/ActorPrefabCatalog.cs",
            "Assets/Qiefei/Editor/ArtBriefCatalog.cs", "ProjectSettings/ProjectVersion.txt"]
RELOAD = "请等待 Unity 导入完成，或在 Qiefei → 角色动画 → 同步美术需求单 重新扫描。"
SAMPLE_GUID = "50770980ac389ab4085c1ae55e3e2cfe"
SAMPLE_SOURCE = "ArtSource/Penguin/Penguin.blend"


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig")


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def encoded(value) -> str:
    return json.dumps(value, ensure_ascii=False, indent=2, sort_keys=True) + "\n"


def signature(value) -> str:
    return hashlib.sha256(encoded(value).encode("utf-8")).hexdigest()[:12]


def digest(path: Path) -> str:
    # Git checkouts with different core.autocrlf settings must produce the same revision.
    if path.suffix.lower() in {".cs", ".shader", ".prefab", ".meta", ".controller", ".txt", ".anim", ".mat", ".asset"}:
        with path.open("rb") as stream:
            if path.suffix != ".asset" or stream.read(5) == b"%YAML":
                return hashlib.sha256(path.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
    with path.open("rb") as stream:
        result = hashlib.sha256()
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(chunk)
        return result.hexdigest()


def relative_files(folder: str, extensions: set[str]) -> list[str]:
    root = ROOT / folder
    return sorted(p.relative_to(ROOT).as_posix() for p in root.rglob("*") if p.suffix.lower() in extensions
                  and p.is_file() and not any(part.startswith(".") or part.endswith("~")
                                              for part in p.relative_to(root).parts))


def validate(snapshot: dict):
    require(snapshot.get("format") == 1 and snapshot["catalog"] == CATALOG, "无法识别清单。" + RELOAD)
    version = re.search(r"^m_EditorVersion: (.+)", read(ROOT / "ProjectSettings/ProjectVersion.txt"), re.M)
    require(version and version[1] == snapshot["unity"], "生成清单的 Unity 与工程版本不同。" + RELOAD)
    roles, items = snapshot["roles"], snapshot["templates"]
    by_path = {item["path"]: item for item in items}
    require(len(by_path) == len(items) == len({t["guid"] for t in items}), "模板路径或 GUID 重复")
    expected = re.findall(r"id: (\w+)\s+prefab: [^\n]*?guid: (\w+),", read(ROOT / CATALOG))
    require(len(roles) == len(expected) == len({r["id"] for r in roles}) == 6, "请核对六个角色与预设")
    for role in roles:
        current = by_path.get(role["path"])
        require(current and (role["id"], current["guid"]) in expected and current["role"] == role["id"]
                and not current["error"], "绑定与 Unity 清单不同 " + role["id"] + "。" + RELOAD)
        require(re.fullmatch(r"\w+", role["id"]) and role["required"] and
                len(role["required"]) == len(set(role["required"])) and
                all(re.fullmatch(r"\w+", key) for key in role["required"]), "动作定义异常 " + role["id"])
    needed = {r["id"]: set(r["required"]) for r in roles}
    for item in items:
        path = item["path"]
        require(path in snapshot["prefabs"] and path in item["dependencies"], "模板未导入 " + path)
        require(re.search(r"^guid: " + re.escape(item["guid"]) + r"$", read(ROOT / (path + ".meta")), re.M),
                "模板 GUID 已改变 " + path + "。" + RELOAD)
        if item["error"]:
            continue
        require(item["role"] in needed and item["mode"] in ("Static", "Controller", "Clips"),
                "模板角色或模式异常 " + path)
        if item["mode"] != "Static":
            actions = {a["key"] for a in item["actions"]}
            require(needed[item["role"]] <= actions and len(actions) == len(item["actions"]), "动作缺失或重复 " + path)
            for a in item["actions"]:
                require((a["state"] and a["layer"] >= 0) if item["mode"] == "Controller" else a["clip"],
                        "动作映射缺失 " + path + " " + a["key"])


def inputs(snapshot: dict, started=0) -> dict:
    actual = relative_files("Assets", {".prefab"})
    expected = sorted(snapshot["prefabs"])
    added = sorted(set(actual) ^ set(expected))
    require(not added, "Prefab 增减或移动 " + "、".join(added[:4]) + "。" + RELOAD)
    paths = set(CONTRACT + actual)
    for item in snapshot["templates"]:
        paths.update(item["dependencies"])
    paths.update(p + ".meta" for p in list(paths) if p.startswith("Assets/"))
    hashes = {}
    for key in sorted(paths):
        path = ROOT / key
        require((key.startswith("Assets/") or key in CONTRACT) and ROOT in path.resolve().parents and path.is_file(),
                "缺少工程文件 " + key + "。" + RELOAD)
        if started:
            ticks = path.stat().st_mtime_ns // 100 + 621355968000000000
            require(ticks <= started, "读取期间资源发生变化 " + key + "。" + RELOAD)
        hashes[key] = digest(path)
    return hashes


def sources(snapshot: dict) -> list[dict]:
    # List actual files. Matching a basename is a navigation aid, never evidence of a binding.
    paths = relative_files("ArtSource", {".blend", ".fbx"})
    for folder in ("Assets/Qiefei/Actors", "Assets/ArtCandidates"):
        paths.extend(relative_files(folder, {".fbx", ".obj", ".blend", ".glb", ".gltf"}))
    wrappers = {t["path"] for t in snapshot["templates"]}
    paths.extend(p for p in snapshot["prefabs"] if p.startswith("Assets/ArtCandidates/") and p not in wrappers)
    roles = {r["id"] for r in snapshot["roles"]}
    result = []
    for path in sorted(set(paths)):
        parts = Path(path).parts
        role = next((k for k in parts if k in roles), "")
        if path == SAMPLE_SOURCE:
            role = "HeroPenguin"
        meta = ROOT / (path + ".meta")
        result.append(dict(path=path, role=role, revision=signature([digest(ROOT / path),
                           digest(meta) if path.startswith("Assets/") and meta.is_file() else ""])))
    return result


def capture(snapshot: dict, started=0) -> dict:
    hashes = inputs(snapshot, started)
    validate(snapshot)
    return dict(snapshot=snapshot, files=hashes, sources=sources(snapshot))


def verify(record=None, refresh_sources=False) -> dict:
    if record is None:
        require(CURRENT.exists(), "尚无 Unity 资源清单。" + RELOAD)
        record = json.loads(read(CURRENT))
    result = capture(record["snapshot"])
    changed = sorted(k for k in set(result["files"]) | set(record["files"])
                     if result["files"].get(k) != record["files"].get(k))
    require(not changed, "Unity 上次校验后文件已改变 " + "、".join(changed[:4]) + "。" + RELOAD)
    require(refresh_sources or record["sources"] == result["sources"], "源文件已改变。" + RELOAD)
    return result


def project(record: dict) -> dict:
    snapshot, files = record["snapshot"], record["files"]
    roles = snapshot["roles"]
    bound = {r["path"] for r in roles}
    sockets = dict(re.findall(r'Map\(nameof\(template\.(\w+)\),\s*"(\w+)"\)', read(ROOT / EDITOR)))
    require(set(sockets) == {"bodyOrigin", "grip", "trail", "beak", "back", "foot"},
            "挂点约定已变化，请同步填写说明和空值行为")
    templates = []
    for item in snapshot["templates"]:
        refs = {k: [files[k], files[k + ".meta"]] for k in item["dependencies"]}
        row = {k: v for k, v in item.items() if k != "dependencies"}
        row.update(bound=item["path"] in bound, sample=item["guid"] == SAMPLE_GUID, revision=signature([row, refs]))
        templates.append(row)
    current = []
    for role in roles:
        item = next(t for t in templates if t["path"] == role["path"])
        actions = {a["key"]: a for a in item["actions"]}
        rows = [actions.get(key, dict(key=key, state="", layer=0, clip="")) for key in role["required"]]
        current.append(dict(item, id=role["id"], name=role["name"], actions=rows))
    demo = next((t for t in templates if t["sample"] and not t["error"] and t["mode"] == "Clips"), None)
    available = bool(demo and any(s["path"] == SAMPLE_SOURCE for s in record["sources"]))
    sample = dict(prefab=demo["path"] if demo else "", source=SAMPLE_SOURCE, available=available,
                  clips={a["key"]: a["clip"] for a in demo["actions"]} if demo else {})
    result = dict(unity=snapshot["unity"], catalog=CATALOG, roles=current, templates=templates,
                  sources=record["sources"], sockets=sockets, sample=sample)
    result["inventory"] = signature(result)
    return result
