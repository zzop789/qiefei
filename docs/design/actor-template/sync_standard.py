"""Verify the current Unity inventory and the offline role guide without mutating Unity assets."""
import argparse
import base64
from html import escape, unescape
import re
import sys
from urllib.parse import quote, unquote

sys.dont_write_bytecode = True
import markdown
from inventory import CURRENT, DOCS, ROOT, project, read, require, verify

SOURCE = DOCS / "actor-template-standard.md"
PAGE = DOCS / "大飞企鹅-角色模板规范与替换清单.html"
BEGIN, END = "<!-- BEGIN UNITY INVENTORY -->", "<!-- END UNITY INVENTORY -->"


def manual_parts(source):
    require(source.count(BEGIN) == source.count(END) == 1 and source.index(BEGIN) < source.index(END),
            "请保留唯一的 Unity 清单起止标记。")
    return source.split(BEGIN)[0], source.split(END)[1]


def cell(text):
    # Filenames, object names and diagnostic strings are data, never Markdown or HTML.
    return "".join(ch if ch.isalnum() or ch in " .-/_、·，。" else "&#" + str(ord(ch)) + ";" for ch in text)


def link(path):
    return "[" + cell(path.split("/")[-1]) + "](../../" + quote(path, safe="/._-") + ")"


def generated(source, p):
    first, last = manual_parts(source)
    others = [t for t in p["templates"] if not t["bound"]]
    issues = sum(bool(t["error"]) for t in others)
    total = sum(len(r["actions"]) for r in p["roles"])
    lines = [f'**Unity {cell(p["unity"])} · 清单 `{p["inventory"]}`**　{len(p["roles"])} 个正式角色，'
             f'{total} 个必需动作槽，{len(p["templates"])} 个模板。未绑定 {len(others)} 个，其中待修 {issues} 个。',
             "", "| 角色与 ID | 当前绑定 | 动画模式需要的动作 | 当前模式、控制及已设挂点 |",
             "| --- | --- | --- | --- |"]
    for role in p["roles"]:
        title = cell(role["name"]) + " `" + role["id"] + "`"
        keys = "、".join("`" + a["key"] + "`" for a in role["actions"])
        config = " · ".join(cell(v) for v in (role["mode"], role["driver"],
                            "、".join(s["key"] for s in role["sockets"]) or "未设挂点") if v)
        lines.append(f'| {title} | {link(role["path"])} | {keys} | {config} |')
    if others:
        lines.extend(["", "**未绑定模板**　以下资源不改变游戏里的角色。校验只覆盖模板技术条件，视觉效果需另行验收。", ""])
        for item in others:
            label = "样例" if item["sample"] else "候选"
            status = "待修 · " + item["error"] if item["error"] else "模板校验通过"
            lines.append("- " + link(item["path"]) + "　" + cell(" · ".join(
                (item["role"] or "未选角色", label, item["mode"], status))))
    return first + BEGIN + "\n\n" + "\n".join(lines) + "\n\n" + END + last


def embed(path):
    """Store local attachments in the page so the reviewer can use them offline."""
    return base64.b64encode(path.read_bytes()).decode("ascii")


def render(source, inventory_text):
    """Jump: keep the page shell, styles and handover form outside the content markers."""
    body = markdown.markdown(source, extensions=["tables"])
    for link in re.findall(r'(?:href|src)="([^"]+)"', body):
        path = (DOCS / unquote(unescape(link))).resolve()
        if path == CURRENT:
            data = base64.b64encode(inventory_text.encode("utf-8")).decode("ascii")
            body = body.replace(f'href="{link}"', f'download="{CURRENT.name}" href="data:application/json;base64,{data}"')
            continue
        if path == DOCS / "大飞企鹅-3D美术需求单.html":
            continue  # Compiled and checked in the same publication.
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


def page_for(source, inventory_text):
    require(PAGE.is_file(), "找不到离线 HTML 外壳，请先从仓库还原 HTML 文件。")
    page = read(PAGE)
    start, end = "<!-- BEGIN STANDARD -->", "<!-- END STANDARD -->"
    require(page.count(start) == page.count(end) == 1 and page.index(start) < page.index(end),
            "找不到唯一的 HTML 正文区域。")
    return page.split(start)[0] + start + "\n" + render(source, inventory_text) + "\n" + end + page.split(end)[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="联合更新角色规范、需求单与离线包")
    args = parser.parse_args()
    if args.write:
        from subprocess import run
        raise SystemExit(run([sys.executable, "-B", str(DOCS / "art-brief/sync_brief.py"), "--write"]).returncode)
    p = project(verify())
    source = read(SOURCE)
    require(generated(source, p) == source, "角色清单已变化，请执行同步。")
    require(page_for(source, read(CURRENT)) == read(PAGE), "离线规范正文或附件与清单不一致。")
    print(f'OK {p["inventory"]} · {len(p["roles"])} roles, {len(p["templates"])} templates; guide matches.')


if __name__ == "__main__":
    sys.path.insert(0, str(DOCS / "art-brief"))
    import cleanup
    try:
        main()
    finally:
        if "--write" not in sys.argv:  # --write delegates to sync_brief.py.
            cleanup.after_validation("standard")
