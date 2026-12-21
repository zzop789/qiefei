"""Offline file:// integration checks on an installed Chrome or Edge, using Python Playwright.

Real HTML/Markdown/JSON downloads, re-opened in fresh browser contexts. No Unity session or
user browser profile is accessed. Clipboard writes are captured in the isolated test page.
"""
import argparse
import json
from pathlib import Path
import re
import cleanup

from playwright.sync_api import expect, sync_playwright

DOCS = Path(__file__).resolve().parents[1]
PAGE = DOCS / "大飞企鹅-3D美术需求单.html"
PICTURE = DOCS / "actor-template/glide.png"
ROLES = ["HeroPenguin", "SnowBatter", "Elephant", "Giraffe", "Runner", "RelayPenguin"]


def isolated(browser, errors, width=1366, height=768, storage=True):
    ctx = browser.new_context(offline=True, accept_downloads=True, locale="zh-CN",
                              viewport={"width": width, "height": height})
    ctx.add_init_script("""
      if (location.protocol==="file:") {
        Object.defineProperty(navigator,"clipboard",{configurable:true,value:{writeText(s){window.copiedText=s;}}});
      }
    """)
    if not storage:
        ctx.add_init_script("Object.defineProperty(window,'indexedDB',{configurable:true,value:undefined});")
    ctx.set_default_timeout(5500)
    ctx.on("request", lambda request: errors.append("Unexpected request "+request.url[:120])
           if request.url.startswith(("http:", "https:")) else None)
    ctx.on("page", lambda page: page.on("pageerror", lambda e: errors.append(str(e))))
    return ctx


def open_editor(ctx):
    page = ctx.new_page()
    page.goto(PAGE.as_uri())
    page.locator("#workspace").wait_for()
    return page


def capture(page, destination, button):
    with page.expect_download() as event:
        page.locator(button).click()
    event.value.save_as(destination)
    assert destination.stat().st_size > 100
    return destination


def copied(page, button):
    page.evaluate("window.copiedText=null")
    page.locator(button).click()
    page.wait_for_function("!!window.copiedText")
    return page.evaluate("window.copiedText")


def no_overflow(page):
    assert page.evaluate("document.documentElement.scrollWidth<=window.innerWidth+1"), page.url


def sample_roundtrip(browser, errors, folder):
    ctx = isolated(browser, errors)
    editor = open_editor(ctx)
    expect(editor.locator("#html")).to_be_disabled()
    editor.locator("#example").click()
    expect(editor.locator(".image-row")).to_have_count(1)
    editor.locator("[data-remove]").click()
    editor.locator("#color").fill("#ac2f28")
    editor.locator("#add-color").click()
    expect(editor.locator("#color-preview .swatch")).to_have_count(3)
    editor.locator("#pick-images").set_input_files(PICTURE)
    editor.locator("[data-note]").first.fill("参考朝向，围巾颜色以文字为准")
    hostile = '留白 & <img src="bad" onerror="window.changed=1"> </script><script>window.changed=2</script> ````'
    editor.locator("#preserve").fill(hostile)
    editor.locator("#tab-production").click()
    editor.locator("#budget").fill("本单贴图 1024 × 1024")
    editor.locator("#owner").fill("评审 · 示例")
    editor.locator("#slug").fill("../Existing")
    expect(editor.locator("#html")).to_be_disabled()
    editor.locator("#slug").fill("Blue-Test")
    expect(editor.locator("#html")).to_be_enabled()
    human = copied(editor, "#copy-human")
    ai = copied(editor, "#copy-ai")
    assert human in ai and hostile in human and "Blue-Test_v01.prefab" in ai
    assert "参考朝向" in human and "本单贴图 1024" in ai
    md = capture(editor, folder / "two.md", "#markdown").read_text(encoding="utf-8")
    assert ai in md and "data:image/png;base64," in md and "`````text" in md
    output = capture(editor, folder / "交付.html", "#html")
    backup = capture(editor, folder / "backup.json", "#backup")
    assert len(json.loads(backup.read_text(encoding="utf-8"))["images"]) == 1
    page_data = output.read_text(encoding="utf-8")
    assert "indexedDB" not in page_data and "qiefei-art-brief" not in page_data

    recipient_ctx = isolated(browser, errors, 390, 844)
    recipient = recipient_ctx.new_page()
    recipient.goto(output.as_uri())
    no_overflow(recipient)
    assert recipient.locator(".sheet-pics img").evaluate("e=>e.complete && e.naturalWidth===800")
    expect(recipient.locator("#human-sheet .swatch")).to_have_count(3)
    assert "#AC2F28" in ai
    recipient.locator(".sheet-pics img").click()
    recipient.locator("dialog.photo img").click()
    expect(recipient.locator("dialog.photo img")).to_have_class("actual-size")
    recipient.keyboard.press("Escape")
    recipient.locator(".paper-links a").last.click()
    assert 0 <= recipient.locator(".sheet-block.checks").bounding_box()["y"] < 110
    assert not recipient.evaluate("window.changed")
    assert recipient.locator(".prompt").text_content() == ai
    assert copied(recipient, '[data-sheet="human"]') == human
    assert copied(recipient, '[data-sheet="ai"]') == ai
    assert hostile in recipient.locator("#human-sheet").inner_text()
    form = json.loads(recipient.locator("#payload").text_content())["form"]
    recipient.locator('[data-r="by"]').fill("人工甲")
    recipient.locator('[data-r="evidence"]').fill("单独测试资料/参考.png")
    recipient.locator('[data-check="ACT-Glide"] select').select_option("fix")
    recipient.locator('[data-r="download"]').click()
    expect(recipient.locator('[data-r="error"]')).to_contain_text("ACT-Glide")
    recipient.locator('[data-check="ACT-Glide"] textarea').fill("平飞遮眼，围巾请往后移")
    recipient.locator('[data-check="MESH"] select').select_option("pass")
    receipt = capture(recipient, folder / "人工回执.json", '[data-r="download"]')
    review = json.loads(receipt.read_text(encoding="utf-8"))
    assert review["source"] == "human" and review["digest"] == form["digest"]
    recipient.emulate_media(media="print")
    assert recipient.locator(".prompt").evaluate("e => e.scrollHeight<=e.clientHeight+1")
    assert not recipient.locator("#feedback").is_visible()
    assert recipient.locator("#human-sheet").is_visible() and recipient.locator("#ai-sheet").is_visible()
    recipient_ctx.close()

    # Reload the editor profile, then bring a second, independent profile up to date by JSON alone.
    editor.reload()
    expect(editor.locator("#code")).to_contain_text(form["orderId"])
    assert copied(editor, "#copy-ai") == ai
    fresh = isolated(browser, errors)
    other = open_editor(fresh)
    other.locator("#pick-json").set_input_files(backup)
    expect(other.locator("#code")).to_contain_text(form["orderId"])
    assert copied(other, "#copy-ai") == ai
    other.locator("#goal").fill("编辑已交付单，旧单应保留")
    expect(other.locator("#code")).to_contain_text("v02")
    other.locator("#pick-json").set_input_files(receipt)
    expect(other.locator("#toast")).to_contain_text("版本")
    old=json.loads(backup.read_text(encoding="utf-8"))
    old["standard"]="test-older"
    old["versions"][0]["fields"]["target"]="trial"
    older=folder / "old-standard.json"
    older.write_text(json.dumps(old),encoding="utf-8")
    other.locator("#pick-json").set_input_files(older)
    other.locator("#reuse-fields").click()
    expect(other.locator("#code")).not_to_contain_text(form["orderId"])
    assert other.locator("#goal").input_value()==old["versions"][0]["fields"]["goal"]
    assert other.locator("#target").input_value()=="candidate"
    expect(other.locator(".image-row")).to_have_count(1)
    fresh.close()

    editor.locator("#pick-json").set_input_files(receipt)
    editor.locator("#commit-report").click()
    expect(editor.locator("#code")).to_contain_text("v02")
    expect(editor.locator(".issue").first).to_contain_text("平飞遮眼")
    form.update(by="桌面工具", evidence="示例证据", source="ai")
    next(r for r in form["results"] if r["id"] == "POSE").update(status="fix", note="围巾穿背")
    text = "这里是回执\n```json\n" + json.dumps(form, ensure_ascii=False) + "\n```\n"
    editor.locator("#review-json").fill(text)
    editor.locator("#read-receipt").click()
    expect(editor.locator("#commit-report")).to_contain_text("合并到 v02")
    editor.locator("#commit-report").click()
    assert editor.locator(".issue").count() == 2
    editor.locator('[data-inspect="1"]').click()
    assert editor.locator(".prompt").text_content() == ai
    editor.locator("#close").click()
    v2 = copied(editor, "#copy-human")
    assert "围巾穿背" in v2 and "平飞遮眼" in v2 and "Blue-Test_v02.prefab" in v2
    assert v2 in copied(editor, "#copy-ai")
    editor.reload()
    expect(editor.locator("#code")).to_contain_text("v02")
    editor.locator("#tab-revision").click()
    editor.locator("#manual-review summary").click()
    editor.locator('[data-r="by"]').fill("第二轮")
    editor.locator('[data-check="ACT-Glide"] select').select_option("fix")
    editor.locator('[data-check="ACT-Glide"] textarea').fill("依然遮眼，请改")
    editor.locator('[data-r="apply"]').click()
    expect(editor.locator("#code")).to_contain_text("v03")
    editor.locator("#manual-review summary").click()
    editor.locator('[data-r="by"]').fill("AI 检查")
    editor.locator('[data-r="source"]').select_option("ai")
    editor.locator('[data-r="all"]').click()
    editor.locator('[data-r="apply"]').click()
    expect(editor.locator('[data-r="error"]')).to_contain_text("证据")
    editor.locator('[data-r="evidence"]').fill("实机记录路径 · 测试用")
    editor.locator('[data-r="apply"]').click()
    expect(editor.locator("#status")).to_have_text("待人工复核")
    editor.locator("#manual-review summary").click()
    editor.locator('[data-r="by"]').fill("最终评审")
    editor.locator('[data-r="evidence"]').fill("仅供测试的记录")
    editor.locator('[data-r="all"]').click()
    editor.locator('[data-r="apply"]').click()
    expect(editor.locator("#status")).to_have_text("人工已验收")
    editor.reload()
    expect(editor.locator("#status")).to_have_text("人工已验收")
    editor.locator("#tab-revision").click()
    expect(editor.locator(".history-row")).to_have_count(3)
    editor.locator("#clone-current").click()
    editor.locator("#open-viewer").click()
    assert "历史易错项 ACT-Glide" in editor.locator(".prompt").text_content()
    assert "依然遮眼，请改" not in editor.locator(".prompt").text_content()
    editor.locator("#close").click()
    editor.locator("#tab-production").click()
    editor.locator("#learn").uncheck()
    editor.locator("#open-viewer").click()
    assert "历史易错项" not in editor.locator(".prompt").text_content()
    editor.locator("#close").click()
    editor.locator("#library").click()
    editor.locator('[data-id="'+form["orderId"]+'"] [data-lib="open"]').click()
    editor.locator("#tab-revision").click()
    editor.locator('[data-from="1"]').click()
    expect(editor.locator("#code")).to_contain_text("v04")
    assert "平飞遮眼" not in copied(editor, "#copy-human")
    ctx.close()
    print("PASS  file handoff, equal content, receipt merge, AI/human review, restore, learning, print")


def role_and_layout_checks(browser, errors):
    ctx = isolated(browser, errors)
    editor = open_editor(ctx)
    for i, role in enumerate(ROLES):
        editor.locator('[data-role="'+role+'"]').click()
        editor.locator("#example").click()
        for mode in ("Static", "Clips", "Controller"):
            if mode=="Static" and editor.locator("#kind").input_value()=="motion":
                editor.locator("#kind").select_option("look")
            editor.locator("#mode").select_option(mode)
            editor.locator("#open-viewer").click()
            content = editor.locator(".prompt").text_content()
            assert role in content and mode in content
            count = editor.locator("#human-sheet .moves .fact").count()
            assert count == (0 if mode=="Static" else 6 if i==0 else 5)
            assert editor.locator("#human-sheet .focus").count()==0
            editor.locator("#close").click()
    for width in (320,390,600,800,1001,1200,1366,1440,1920):
        editor.set_viewport_size({"width":width,"height":800})
        for section in ("creative","production","revision"):
            editor.locator("#tab-"+section).click()
            if section=="production":
                editor.locator("#motion-fold").evaluate("e=>e.open=true")
                editor.locator("#socket-fold").evaluate("e=>e.open=true")
            if section=="revision":
                editor.locator("#manual-review").evaluate("e=>e.open=true")
            no_overflow(editor)
        editor.locator("#open-viewer").click()
        assert editor.locator("#modal-body").evaluate("e=>e.scrollWidth<=e.clientWidth+1")
        editor.locator("#close").click()
    editor.locator("#tab-creative").click()
    editor.locator("#new").click()
    editor.locator("#goal").fill("交付灰模")
    editor.locator("#mode").select_option("Static")
    editor.locator("#suggest").click()
    editor.locator("#tab-production").click()
    editor.locator("#target").select_option("source")
    expect(editor.locator("#route")).to_be_disabled()
    assert "从模型创建角色模板" not in copied(editor, "#copy-ai")
    editor.locator("#tab-creative").click()
    editor.locator("#choose-asset").click()
    expect(editor.locator("#roles")).to_be_hidden()
    expect(editor.locator("#mode")).to_be_hidden()
    editor.locator("#example").click()
    for kind in ("prop","accessory","scenery"):
        editor.locator("#assetType").select_option(kind)
        editor.locator("#open-viewer").click()
        content = editor.locator(".prompt").text_content()
        assert "雪地路标" in content and "角色动画" not in content and "ActorArtTemplate" not in content
        editor.locator("#close").click()
    editor.locator("#choose-actor").click()
    expect(editor.locator("#roles")).to_be_visible()
    editor.locator("#help").click()
    expect(editor.locator(".manual")).to_contain_text("回执")
    ctx.close()
    print("PASS  18 role/mode previews, 9 viewport widths, 3 standalone categories, source-only mode and embedded help")


def memory_fallback(browser, errors, folder):
    ctx = isolated(browser, errors, storage=False)
    page = open_editor(ctx)
    expect(page.locator("#storage")).to_contain_text("不可用")
    page.locator("#example").click()
    page.evaluate("""() => {
      navigator.clipboard.writeText=()=>Promise.reject(new Error("not available"));
      document.execCommand=()=>false;
    }""")
    page.locator("#copy-ai").click()
    assert "电脑操作" in page.locator(".manual-copy").input_value()
    page.locator(".manual-copy").blur()
    capture(page, folder / "no-db.json", "#backup")
    capture(page, folder / "no-db.html", "#html")
    ctx.close()
    print("PASS  storage and clipboard denied, manual copy and file exports available")


def protect_pending_work(browser, errors, folder):
    ctx=isolated(browser,errors,1280,720)
    page=open_editor(ctx)
    page.locator("#example").click()
    page.locator("#open-viewer").click()
    prompt=copied(page,'[data-sheet="ai"]')
    page.locator("#close").click()
    expect(page.locator("#status")).to_have_text("待回执")
    page.locator("#tab-revision").click()
    page.locator("#manual-review summary").click()
    page.locator('[data-r="by"]').fill("示例返修")
    page.locator('[data-check="ACT-Impact"] select').select_option("fix")
    page.locator('[data-check="ACT-Impact"] textarea').fill("回弹后尚未复原")
    page.locator('[data-r="apply"]').click()
    original=page.locator("#code").inner_text().split("/")[0].strip()
    page.locator("#tab-creative").click()
    page.locator("#mode").select_option("Static")
    expect(page.locator("#code")).not_to_contain_text(original)
    assert "ACT-Impact" not in copied(page,"#copy-ai")
    page.locator("#library").click()
    page.locator('[data-id="'+original+'"] [data-lib="open"]').click()
    expect(page.locator("#code")).to_contain_text("v02")
    page.locator("#tab-revision").click()
    page.locator('[data-inspect="1"]').click()
    assert prompt==page.locator(".prompt").text_content()
    page.locator("#close").click()
    assert "回弹后尚未复原" in copied(page,"#copy-human")
    data=capture(page,folder/"two-versions.json","#backup")
    page.locator("#pick-json").set_input_files(data)
    page.locator("#import-copy").click()
    expect(page.locator("#code")).not_to_contain_text(original)
    expect(page.locator("#code")).to_contain_text("v01")
    ctx.close()
    print("PASS  copy locks delivered version, incompatible mode preserves repairs, JSON collision handling")


def inventory_and_old_orders(browser, errors, folder):
    """Mutate only an isolated HTML copy. Keep the browser profile open across file changes."""
    source = PAGE.read_text(encoding="utf-8")
    local = folder / "同步检查.html"
    local.write_text(source, encoding="utf-8")
    ctx = isolated(browser, errors)
    page = ctx.new_page()
    page.goto(local.as_uri())
    page.locator("#workspace").wait_for()
    project = json.loads(page.locator("#project").text_content())
    page.locator("#catalog-open").click()
    expect(page.locator("#catalog-list")).to_contain_text("当前绑定")
    expect(page.locator("#catalog-list")).to_contain_text("未绑定样例")
    page.locator("#catalog-filter").select_option("*")
    expect(page.locator(".catalog-item")).to_have_count(len(project["sources"])+len(project["templates"]))
    for width in (320,390,1001,1366):
        page.set_viewport_size({"width":width,"height":780})
        no_overflow(page)
        assert page.locator("#modal-body").evaluate("e=>e.scrollWidth<=e.clientWidth+1")
    page.locator("#catalog-filter").select_option("HeroPenguin")
    chosen = next((t for t in project["templates"] if t["role"]=="HeroPenguin" and
                   not t["bound"] and not t["error"] and not t["sample"]), None)
    chosen = chosen or next(t for t in project["templates"] if t["sample"])
    row = page.locator(".catalog-item").filter(has_text=chosen["path"])
    row.locator("summary").click()
    expect(row).to_contain_text(chosen["guid"])
    row.locator("button").click()
    expect(page.locator("#source")).to_have_value(chosen["path"])
    expect(page.locator("#mode")).to_have_value(chosen["mode"])
    page.locator("#tab-creative").click()
    page.locator("#goal").fill("从工程用候选")
    page.locator("#accept").fill("保持原有轮廓")
    human = copied(page,"#copy-human")
    assert chosen["path"] in human and chosen["revision"] in human and human in copied(page,"#copy-ai")
    for action in chosen["actions"]:
        assert (action["state"] or action["clip"]) in human
    original = capture(page,folder/"v1-original.json","#backup")
    data = json.loads(original.read_text(encoding="utf-8"))
    page.locator('[data-role="Elephant"]').click()
    page.locator("#goal").fill("未受影响的大象")
    page.locator("#accept").fill("象鼻贴合")
    unaffected = copied(page, "#copy-ai")
    expect(page.locator("#storage")).to_contain_text("已保存")
    # A change only to the referenced candidate should archive just that order.
    chosen["revision"]="000000000001"
    project["release"]="123456abcdef"
    match = re.search(r'<script id="project" type="application/json">(.+?)</script>', source, re.S)
    local.write_text(source[:match.start(1)] + json.dumps(project,ensure_ascii=False).replace("<",r"\u003c") +
                     source[match.end(1):],encoding="utf-8")
    page.evaluate("window.dispatchEvent(new Event('focus'))")
    expect(page.locator("#new-build")).to_be_visible()
    assert copied(page,"#copy-ai")==unaffected
    page.locator("#load-build").click()
    expect(page.locator("#affected")).to_be_visible()
    expect(page.locator("#affected-text")).to_contain_text("1 份")
    assert copied(page, "#copy-ai")==unaffected
    page.locator("#check-affected").click()
    expect(page.locator("[data-archive]")).to_have_count(1)
    saved = capture(page,folder/"archived.json","[data-archive-save]")
    assert data==json.loads(saved.read_text(encoding="utf-8"))
    page.locator("[data-archive-copy]").click()
    expect(page.locator(".review-reasons")).to_contain_text("输入资源版本已变化")
    page.locator("#acknowledge").click()
    page.reload()
    expect(page.locator("#workspace")).to_be_visible()
    expect(page.locator("#affected")).to_be_hidden()
    page.locator("#library").click()
    expect(page.locator("[data-archive]")).to_contain_text("已知悉")
    page.locator("[data-archive-copy]").click()
    page.locator("#reuse-fields").click()
    expect(page.locator("#goal")).to_have_value("从工程用候选")
    expect(page.locator("#code")).not_to_contain_text(data["id"])
    assert "000000000001" in copied(page,"#copy-human")
    ctx.close()
    print("PASS  real project picker, local release alert, selective review, original JSON and unmodified peer order")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--browser", choices=["chrome","msedge","chromium"], default="chrome")
    args = parser.parse_args()
    errors = []
    with cleanup.workspace("browser") as temp, sync_playwright() as p:
        browser=p.chromium.launch(channel=args.browser,headless=True)
        print(args.browser, browser.version)
        sample_roundtrip(browser, errors, Path(temp))
        role_and_layout_checks(browser, errors)
        protect_pending_work(browser, errors, Path(temp))
        memory_fallback(browser, errors, Path(temp))
        inventory_and_old_orders(browser, errors, Path(temp))
        browser.close()
    assert not errors, errors
    print("PASS  no external requests, no unhandled page errors")


if __name__=="__main__":
    try:
        main()
    finally:
        cleanup.after_validation("browser")
