"""Validate the release text and render links for the exact packaged revision."""

import argparse
import json
import os
import re
from pathlib import Path
from xml.etree import ElementTree


def release_notes(tag):
    path = Path(f"readme/releases/{tag}.md")
    if not path.is_file():
        raise SystemExit(f"Add {path} with ## English and ## 简体中文 before merging.")
    text = path.read_text(encoding="utf-8").strip()
    sections = re.split(r"^## +(.+)$", text, flags=re.MULTILINE)
    if sections[0].strip() or sections[1::2] != ["English", "简体中文"]:
        raise SystemExit(f"{path} must contain ## English followed by ## 简体中文.")
    english, chinese = sections[2].strip(), sections[4].strip()
    if not re.search(r"[A-Za-z]{2,}\s+[A-Za-z]{2,}", english) or not re.search(r"[\u4e00-\u9fff]", chinese):
        raise SystemExit(f"Missing English or Simplified Chinese text in {path}.")
    return english, chinese


def activation_label(language):
    path = Path("VolFix/src/VolFix/Resources") / f"Strings{language}.resx"
    label = ElementTree.parse(path).findtext("data[@name='ActivateCurrent']/value")
    if not label:
        raise SystemExit(f"Missing ActivateCurrent in {path}.")
    return label


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tag")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    manifest = Path(".github/release/manifest.json")
    version = json.loads(manifest.read_text(encoding="utf-8"))["."]
    project = ElementTree.parse("VolFix/src/VolFix/VolFix.csproj")
    project_version = project.findtext("PropertyGroup/Version")
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or project_version != version:
        raise SystemExit("The manifest and VolFix.csproj must agree on a three-part version.")
    tag = f"v{version}"
    if args.tag is not None and args.tag != tag:
        raise SystemExit(f"Expected {tag}, got {args.tag}.")
    english, chinese = release_notes(tag)
    activate_en = activation_label("")
    activate_zh = activation_label(".zh-Hans")
    if not args.output:
        print(f"{tag} has English and Simplified Chinese release notes.")
        return

    repo = f"{os.environ['GITHUB_SERVER_URL']}/{os.environ['GITHUB_REPOSITORY']}"
    docs = f"{repo}/blob/{os.environ['GITHUB_SHA']}"
    zip_url = f"{repo}/releases/download/{tag}/VolFix-{version}-win-x64-portable.zip"
    body = f"""**Windows x64** · [Download portable ZIP / 下载便携版]({zip_url}) · [SHA-256]({zip_url}.sha256)

## English

{english}

Extract the ZIP, run **VolFix.exe**, then choose **{activate_en}** in the tray menu.

[Quick start]({docs}/README.md#quick-start) · [How it works]({docs}/readme/architecture.md)

## 简体中文

{chinese}

解压后运行 **VolFix.exe**，在托盘菜单中选择 **{activate_zh}**。

[快速上手]({docs}/readme/README.zh-CN.md#快速上手) · [工作原理]({docs}/readme/architecture.zh-CN.md)
"""
    args.output.write_text(body, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
