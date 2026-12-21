"""A deterministic, checked zip. The publisher installs only one archive and no extracted copies."""
from pathlib import Path
from shutil import which
from subprocess import run
import sys
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

HERE = Path(__file__).resolve().parent
BUNDLE = HERE.parents[2] / "Builds/大飞企鹅-3D美术需求单-离线包.zip"
INTRO = """大飞企鹅 · 3D 美术需求单

日常使用
双击“大飞企鹅-3D美术需求单.html”，选择角色模板或独立资产。
用“工程清单”查看当前绑定、候选及输入文件。此包保留打包时的快照。
工程内的需求单随 Unity 导入更新。要换用新版，请向项目维护人员索取最新包。
填好目标和验收标准，核对制作设置，导出一份含美术需求和电脑操作 AI 提示词的 HTML。
需求原件和各版回执由发起人保留。换电脑或清理浏览器前请备份 JSON。
把交付 HTML 和约定的实际资源交给制作者。网页不联网，不会替你操作 Blender 或 Unity。

体验一次返修
打开“返修示例”中的 01，查看美术需求、提示词和可填写的回执。
在主工具点“导入”，依次选择示例 02 的需求备份和示例 03 的模拟回执。
核对后点“导入并生成 v02”。用“两份全文”查看变化，与示例 04 对照。
01 和 04 均附有相同内容的 Markdown，可按需使用。
模拟意见只用于演示，不代表已建模、已测试游戏或已完成人工验收。
"""


def build(folder: Path, page_name: str, page: bytes, manual: str) -> bytes:
    node = which("node")
    if not node:
        raise SystemExit("未找到 Node.js 18+。请安装后重启 Unity Hub 并重试。")
    (folder / "先读我.txt").write_text(INTRO, encoding="utf-8-sig", newline="\n")
    (folder / page_name).write_bytes(page)
    (folder / "填写说明与空白模板.md").write_text(manual, encoding="utf-8", newline="\n")
    examples = folder / "返修示例"
    examples.mkdir()
    process = run([node, str(HERE / "build_samples.cjs"), str(folder / page_name), str(examples)],
                  capture_output=True, encoding="utf-8", errors="replace", timeout=40)
    if process.returncode:
        raise SystemExit("示例或交付校验失败，保留上一版。\n" + process.stderr[-2000:])
    files = sorted(f for f in folder.rglob("*") if f.is_file())
    archive = folder / BUNDLE.name
    with ZipFile(archive, "w") as output:
        for file in files:
            info = ZipInfo(file.relative_to(folder).as_posix())
            output.writestr(info, file.read_bytes(), compress_type=ZIP_DEFLATED, compresslevel=6)
    with ZipFile(archive) as result:
        if result.testzip() or len(result.namelist()) != 9 or result.read(page_name) != page:
            raise SystemExit("离线包内容与当前需求单不一致。")
    return archive.read_bytes()


if __name__ == "__main__":
    raise SystemExit(run([sys.executable, "-B", str(HERE / "sync_brief.py"), "--write"]).returncode)
