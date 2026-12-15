"""Flow: saved Unity catalog + audit CSV -> check the inventory -> render the offline guide.

Run with Python 3 and Python-Markdown 3.7. This tool never writes to Assets.
"""
import argparse
import base64
import csv
from html import escape
from pathlib import Path
import re

try:
    import markdown
except ImportError:
    raise SystemExit("请先安装 Python-Markdown 3.7，例如 py -3 -m pip install Markdown==3.7")


EVIDENCE = Path(__file__).resolve().parent
DOCS = EVIDENCE.parent
ROOT = DOCS.parents[1]
SOURCE = DOCS / "actor-template-standard.md"
PAGE = DOCS / "大飞企鹅-角色模板规范与替换清单.html"
CATALOG = ROOT / "Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset"


def read(path):
    return path.read_text(encoding="utf-8-sig")


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def check_inventory(source):
    """Report drift from the dated Unity audit. Only Unity can verify imported clips and rigs."""
    entries = re.findall(r"id: (\w+)\s+prefab: [^\n]*?guid: (\w+),", read(CATALOG))
    with (EVIDENCE / "role-audit.csv").open(encoding="utf-8-sig", newline="") as handle:
        audit = list(csv.DictReader(handle))
    expected = [(r["Role"], r["GUID"]) for r in audit if r["IsCatalogDefault"] == "True"]
    require(entries and sorted(entries) == sorted(expected), "正式绑定与记录不同，请核对试装或更新清单。")

    # Check only ActorArtTemplate roots and their documented role bindings, not ordinary prop prefabs.
    actors = ROOT / "Assets/Qiefei/Actors"
    wrappers = {p.relative_to(ROOT).as_posix() for p in actors.rglob("*.prefab")
                if "Qiefei.ActorArtTemplate" in read(p)}
    require(wrappers == {r["Prefab"] for r in audit}, "模板清单和当前角色 Prefab 列表不同。")
    for row in audit:
        path = row["Prefab"]
        prefab = read(ROOT / path)
        require("guid: " + row["GUID"] in read(ROOT / (path + ".meta")), "GUID 不符 " + path)
        require("  role: " + row["Role"] + "\n" in prefab, "模板角色不符 " + path)
        require("](../../" + path + ")" in source, "缺少模板链接 " + path)
        if row["IsCatalogDefault"] == "True":
            line = next((s for s in source.splitlines() if "](../../" + path + ")" in s), "")
            cells = line.strip("|").split("|")
            require(len(cells) == 4 and row["Role"] in cells[0], "角色表格与路径不符 " + path)
            actions = [pair.split("=")[0] for pair in row["SemanticMapping"].split(",") if pair]
            require(sorted(re.findall(r"`(\w+)`", cells[2])) == sorted(actions),
                    "请核对动作表 " + row["Role"])
    print(f"Catalog: {len(entries)} roles, {len(wrappers)} templates")


def embed(path):
    """Store local attachments in the page so the reviewer can use them offline."""
    return base64.b64encode(path.read_bytes()).decode("ascii")


def render(source):
    """Jump: keep the page shell, styles and handover form outside the content markers."""
    body = markdown.markdown(source, extensions=["tables"])
    for link in re.findall(r'(?:href|src)="([^"]+)"', body):
        path = (DOCS / link).resolve()
        require(ROOT in path.parents and path.is_file(), "找不到项目文件 " + link)
        if path.suffix == ".png" and f'src="{link}"' in body:
            body = body.replace(f'src="{link}"', 'src="data:image/png;base64,' + embed(path) + '"')
        if path.name in {"StandardPenguin.unitypackage", "role-audit.csv", "test-report-20261215.csv"}:
            target = 'download="' + escape(path.name) + '" href="data:application/octet-stream;base64,'
            body = body.replace(f'href="{link}"', target + embed(path) + '"')

    # The saved checklist stays useful without JavaScript. Scripts only add filtering and export.
    sections = re.split(r"<h2>([1-6])\. ([^<]+)</h2>", body)
    require(len(sections) == 19, "请确认六个章节及页内导航一致。")
    intro = sections[0].strip().splitlines()
    require(len(intro) == 5, "请确认标题、版本、简介、现状与样例图。")
    intro[0] = intro[0].replace("大飞企鹅 · ", '<span class="project">大飞企鹅 · </span>')
    output = ['<header class="intro"><div>' + ''.join(intro[:4]) +
              '</div><figure>' + intro[4] + '</figure></header>']
    for index in range(1, len(sections), 3):
        number, title, content = sections[index:index + 3]
        content = re.sub(r"<li>\[ \] (.*?)</li>",
                         r'<li><label><input type="checkbox"><span>\1</span></label></li>', content)
        output.append(f'<section id="s{number}"><h2><span>0{number}</span>{title}</h2>'
                      + content.strip() + "</section>")
    output.append('<a class="download" download="actor-template-standard.md" '
                  'href="data:text/markdown;charset=utf-8;base64,'
                  + base64.b64encode(source.encode("utf-8")).decode("ascii")
                  + '">下载本页 Markdown</a>')
    return "\n".join(output)


def main():
    """Default to checking only. A write replaces just the generated body after all checks pass."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="更新同版 HTML 正文")
    args = parser.parse_args()
    source = read(SOURCE)
    check_inventory(source)
    require(PAGE.is_file(), "找不到离线 HTML 外壳，请先从仓库还原 HTML 文件。")
    page = read(PAGE)
    start, end = "<!-- BEGIN STANDARD -->", "<!-- END STANDARD -->"
    require(page.count(start) == page.count(end) == 1 and page.index(start) < page.index(end),
            "找不到唯一的 HTML 正文区域。")
    updated = page.split(start)[0] + start + "\n" + render(source) + "\n" + end + page.split(end)[1]
    if updated != page and args.write:
        with PAGE.open("w", encoding="utf-8", newline="\n") as handle:
            handle.write(updated)
        print("Updated", PAGE.name)
    else:
        require(updated == page, "HTML 正文或内嵌资料已过期，请用 --write 同步。")
        print("All links and the offline body match.")


if __name__ == "__main__":
    main()
