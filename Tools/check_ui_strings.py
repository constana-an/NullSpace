#!/usr/bin/env python3
"""静态检查 UI 字符串表。用 --allow-unused-prefix 忽略指定前缀的未引用提示，可重复传入。"""

import argparse
from collections import Counter, defaultdict
import json
from pathlib import Path
import re
import unicodedata
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
PROJECT = Path("Assets/_Project")
TABLE = PROJECT / "Resources/UiStrings.json"
CORPUS = Path("Documentation/ThirdPartyLicenses/UI_Font_Corpus.txt")
KEY_STRING = r'@?"([A-Za-z0-9_.-]+)"'
KEY_FIELD = r"(?:Title|Subtitle|Name|Text|Label|Tooltip|Description|Note|Verb|Loc|Localization)Key"
UXML_KEYS = {
    "title-key", "subtitle-key", "name-key", "text-key", "label-key",
    "tooltip-key", "description-key", "note-key", "verb-key", "loc-key",
    "localization-key", "data-l10n-key",
}
STRING = r'(?:\$?@|@\$)"(?:[^"]|"")*"|\$?"(?:[^"\\\n]|\\.)*"'
COMMENTS = re.compile(rf'{STRING}|\x27(?:[^\x27\\]|\\.)\x27|//[^\n]*|/\*.*?\*/', re.S)
TOKENS = re.compile(rf'{STRING}|\x27(?:[^\x27\\]|\\.)\x27|\?\?|\?\.|[(){{}}\[\],?:;]')
CALL = re.compile(r"\bUiText\s*\.\s*(?:Get|Has)\s*\(")
FIELD = re.compile(rf"\b(?:m_)?{KEY_FIELD}\s*(?:\{{[^{{}}]*\}}\s*)?(?:=>|=(?!=)|:)\s*", re.I)
SET_TEXT_ARGS = {"SettingsView.cs": 1, "MainMenuView.cs": 2}


def top_level(source, start):
    """Yield punctuation only outside strings and nested groups."""
    closing = {"(": ")", "[": "]", "{": "}"}
    stack = []
    for match in TOKENS.finditer(source, start):
        token = match[0]
        if token in closing:
            stack.append(closing[token])
        elif stack and token == stack[-1]:
            stack.pop()
        elif not stack and token in (")", "]", "}", ",", "?", ":", ";"):
            yield match.start(), token


def argument(source, start):
    end = next((pos for pos, token in top_level(source, start) if token in (",", ")", ";", "}")), len(source))
    return source[start:end].strip(), end


def literal_keys(expression):
    """Return resolvable alternatives and whether any branch is dynamic.

    >>> literal_keys('(on ? "settings.on" : "settings." + suffix)')
    ({'settings.on'}, True)
    """
    expression = expression.strip()
    while expression.startswith("(") and next(top_level(expression, 0), None) is None:
        expression = expression[1:-1].strip()
    if match := re.fullmatch(KEY_STRING, expression):
        return {match[1]}, False
    question = None
    nested = 0
    for pos, token in top_level(expression, 0):
        if token == "?":
            if question is None:
                question = pos
            else:
                nested += 1
        elif token == ":" and question is not None:
            if nested:
                nested -= 1
                continue
            left, left_dynamic = literal_keys(expression[question + 1:pos])
            right, right_dynamic = literal_keys(expression[pos + 1:])
            return left | right, left_dynamic or right_dynamic
    return set(), True


def scan_sources(root):
    used = defaultdict(set)
    dynamic = set()

    for path in sorted((root / PROJECT / "Scripts").rglob("*.cs")):
        source = path.read_text(encoding="utf-8-sig")
        source = COMMENTS.sub(
            lambda m: re.sub(r"[^\n]", " ", m[0]) if m[0].startswith("/") else m[0],
            source,
        )

        def record(match, skip=0):
            start = match.end()
            for _ in range(skip):
                _, end = argument(source, start)
                if source[end:end + 1] != ",":
                    return
                start = end + 1
            expression, end = argument(source, start)
            if re.fullmatch(r"UiLanguage\.(?:English|Chinese)", expression) and source[end:end + 1] == ",":
                expression, _ = argument(source, end + 1)
            expression = re.sub(r"^key\s*:\s*", "", expression)
            keys, unresolved = literal_keys(expression)
            location = f"{path.relative_to(root)}:{source.count(chr(10), 0, match.start()) + 1}"
            for key in keys:
                used[key].add(location)
            if unresolved:
                dynamic.add((location, " ".join(expression.split())))

        # ponytail: recognize the project's explicit key sites, without tracing C# values across calls.
        for match in CALL.finditer(source):
            record(match)
        for match in FIELD.finditer(source):
            record(match)
        if path.name in SET_TEXT_ARGS:
            for match in re.finditer(r"\bSetText\s*\((?!\s*(?:string|VisualElement)\b)", source):
                # The earlier argument names the UXML element (settings-*), rather than the translation.
                record(match, SET_TEXT_ARGS[path.name])

    for path in sorted((root / PROJECT / "UI").rglob("*.uxml")):
        for element in ET.parse(path).iter():
            for attr, value in element.attrib.items():
                name = attr.rsplit("}", 1)[-1]
                if name in UXML_KEYS or re.fullmatch(KEY_FIELD, name, re.I):
                    if re.fullmatch(r"[A-Za-z0-9_.-]+", value):
                        used[value].add(str(path.relative_to(root)))
                    elif value:
                        dynamic.add((str(path.relative_to(root)), f"{attr}={value}"))
    return used, dynamic


def placeholder_indices(value):
    """Read .NET format indices, skipping escaped braces.

    >>> sorted(placeholder_indices('{{9}} {{{0}}} {1,-5:N2} {01}'))
    [0, 1]
    """
    return {
        int(match[1])
        for match in re.finditer(r"\{\{|\}\}|\{\s*([0-9]+)\s*(?=[}:,])", value)
        if match[1] is not None
    }


def check(root, allowed):
    duplicate_members = []

    def read_object(pairs):
        obj = dict(pairs)
        for name, count in Counter(name for name, _ in pairs).items():
            if count > 1:
                duplicate_members.append(f"{obj.get('key', 'JSON 对象')}：字段 {name} 出现 {count} 次")
        return obj

    with (root / TABLE).open(encoding="utf-8-sig") as stream:
        entries = json.load(stream, object_pairs_hook=read_object)["entries"]
    corpus = set((root / CORPUS).read_text(encoding="utf-8"))
    key_counts = Counter()
    missing_languages = []
    mismatched = []
    missing_chars = defaultdict(set)

    for entry in entries:
        key = entry["key"]
        key_counts[key] += 1
        en, zh = entry.get("en"), entry.get("zh")
        missing = [field for field, value in (("en", en), ("zh", zh)) if not isinstance(value, str) or not value.strip()]
        if missing:
            missing_languages.append(f"{key}：缺少或为空 {', '.join(missing)}")
        elif placeholder_indices(en) != placeholder_indices(zh):
            mismatched.append(f"{key}：en {sorted(placeholder_indices(en))}，zh {sorted(placeholder_indices(zh))}")
        # The subset builder includes every non-whitespace character in zh, including punctuation.
        for char in set(zh if isinstance(zh, str) else "") - corpus:
            if not char.isspace():
                missing_chars[char].add(key)
        for char in set(en if isinstance(en, str) else "") - corpus:
            if unicodedata.name(char, "").startswith(("CJK UNIFIED IDEOGRAPH", "CJK COMPATIBILITY IDEOGRAPH", "IDEOGRAPHIC NUMBER ZERO")):
                missing_chars[char].add(key)

    used, dynamic = scan_sources(root)
    table_keys = key_counts.keys()
    duplicate_rows = [f"{key}：{count} 次" for key, count in sorted(key_counts.items()) if count > 1]
    groups = (
        ("重复键", duplicate_rows + sorted(duplicate_members)),
        ("缺语言", sorted(missing_languages)),
        ("占位符不一致", sorted(mismatched)),
        ("代码使用但表中缺少", [f"{key}：{', '.join(sorted(used[key]))}" for key in sorted(used.keys() - table_keys)]),
        ("字体语料缺字符", [f"{char}（U+{ord(char):04X}）：{', '.join(sorted(keys))}" for char, keys in sorted(missing_chars.items())]),
        ("表中存在但未找到静态引用（提示）", [key for key in sorted(table_keys - used.keys()) if not key.startswith(allowed)]),
        ("无法静态判断（提示）", [f"{location}：{expression}" for location, expression in sorted(dynamic)]),
    )
    for label, items in groups:
        print(f"{label}：{len(items)}")
        for item in items:
            print(f"  {item}")
    return int(any(items for _, items in groups[:5]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--allow-unused-prefix", action="append", default=[], metavar="PREFIX")
    args = parser.parse_args()
    return check(ROOT, tuple(args.allow_unused_prefix))


if __name__ == "__main__":
    raise SystemExit(main())
