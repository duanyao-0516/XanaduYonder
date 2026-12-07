#!/usr/bin/env python3
"""Index the real frames seen by XANADU_DIALOG_AUDIT and identify missing settings paths."""
import argparse
from collections import defaultdict
from html import escape
from functools import lru_cache
import gzip
import hashlib
import json
import re
from pathlib import Path
from urllib.parse import quote

from PIL import Image


BOARD_SECTIONS = {"落子与显示", "声音与触感", "对局管理", "继续其他对局", "本局棋谱"}
BOARDS = {"Army", "Chess", "Xiangqi", "Checkers"}
BOARD_SIZES = {(360, 720), (320, 568)}
BASELINE = Path(__file__).with_name("dialog-audit-baseline.json")
INVENTORY = Path(__file__).resolve().parents[1] / "docs/dialog-inventory.md"
SHEEP_MENU = ("Sheep", "旸了个旸 · 选择模式")
SHEEP_SECTIONS = {"继续第二关", "继续无尽", "开始新的一局？", "选择第二关难度", "玩法设置"}
SHEEP_SIZES = {(720, 1320), (720, 1582)}
SHORT_READING_ROUTES = {("Dino", "Dino · 找到奔跑的节奏"), ("FlappyBird", "结束这一局？"), ("Bakery", "抓大鹅 · 玩法说明"), ("Snake", "贪吃蛇玩法"),
                        ("Minesweeper", "扫雷玩法"), ("Sokoban", "推箱子玩法"), ("Sokoban", "切换关卡？"),
                        ("Sokoban", "全部归位"), ("Sokoban", "重新开始这一关？"),
                        ("Sudoku", "先处理红色数字"), ("Sudoku", "一步解题提示 · 已揭晓"),
                        ("Sudoku", "一步解题提示 · 逻辑提示"), ("Sudoku", "一步解题提示 · 直接提示")}

# Migrated production routes are pinned by the same identities as the render inventory. A widget
# receives credit only if its actual text/hit target belongs to an instance of the shared component.
ACTION_ROUTES = {
    "AircraftFire": {"全部通关", "历史成绩", "游戏暂停", "游戏结束", "重新开始经典模式", "飞机大战 · 玩法说明"},
    "Bakery": {"抓大鹅 · 玩法说明", "抓大鹅 · 结算"},
    "Host": {"暂时无法打开", "退出应用？"},
    "2048": {"你好，2048！", "让相同的数字相遇", "这一局，很精彩。", "重新开始这一局？"},
    "Jump": {"下一次，再远一点。", "找到跳跃的节奏", "重新开始这一局？"},
    "FlappyBird": {"已暂停", "怎么飞？", "结束这一局？", "飞得不错"},
    "Sokoban": {"全部归位", "切换关卡？", "推箱子玩法", "重新开始这一关？"},
    "Sheep": {"卡槽满了，再想一想", "旸了个旸，过关！", "热身完成！", "重新开始无尽挑战？", "重新开始本关？",
              "选择第二关难度", "旸了个旸 · 选择模式"},
    "Tetris": {"俄罗斯方块", "存档暂不可用", "存档需要处理", "已暂停", "慢慢来，先放一块", "本局结束", "计分与续局", "重新开始？", "重置损坏存档？"},
    "Watermelon": {"大西瓜，合成了！", "第 11 级，达成！", "这一局，很丰盛。", "重新开始这一局？"},
    "Gomoku": {"五子棋玩法", "开始人机对战", "开始本地双人", "同意悔棋吗？", "你赢了！", "电脑获胜", "本地棋局胜负", "棋逢对手 · 和棋", "进度尚未保存", "存档无法恢复"},
    "HappyBall": {"准备好了", "已暂停", "本局成绩", "重新开始这一局？"},
    "Feihualing": {"结束这局学习？", "这一句接不上？", "结束整场竞速？", "开始新局？", "结束整场竞技？", "处理本地进度？", "诗句线索"},
    "Minesweeper": {"开始新的随机棋盘？", "排雷成功", "触雷了"},
    "LinkMatch": {"再选一些图案", "歇一会儿", "全部连起来了", "关卡完成", "时间到", "重新开始这一关？"},
    "Snake": {"准备开始", "关卡说明", "关卡通关", "关闭四边相通？", "开启四边相通？", "已暂停", "本局结束", "本章已完成", "满盘通关", "重新开始？"},
    "SlidingPuzzle": {"每一格，都刚刚好。", "重新开始", "重玩本关？"},
    "GoldMiner": {"关卡目标", "休息一下", "暂时无法继续", "返回大厅？", "再试一次吧", "顺利过关！", "返回模式选择？", "已达本轮关卡上限",
                  "合作过关！", "满载而归！", "开始新的挑战？", "进度文件无法读取", "重试本关？", "更多选项"},
    "Zuma": {"关卡完成", "已暂停", "本局结束", "继续上次的对局？", "开始新的一局？", "存档读取失败", "重建存档？"},
    "Dino": {"准备出发", "已暂停", "新纪录！", "这一局，很精彩", "等待恢复游戏窗口", "请调整游戏窗口", "Dino · 找到奔跑的节奏",
             "结束本局并更换方向？", "结束本局并返回大厅？", "结束本局并返回选择？", "重新开始这一局？", "离开前保存失败"},
    "Sudoku": {"已暂停", "恭喜通关", "本局操作", "本局结束", "一步解题提示 · 已揭晓", "一步解题提示 · 直接提示", "一步解题提示 · 逻辑提示",
               "先处理红色数字", "开启快速输入", "提示已用完", "数独玩法", "显示这一格的答案？", "暂时未能生成提示",
               "替换这个难度的对局？", "查看一步解题帮助", "正在推导下一步", "重新开始这一局？ · 可见盘面", "重新开始这一局？ · 遮挡盘面"},
    "Idiom": {"成语释义", "本轮回顾", "开始新的一局？", "恢复保存当前进度？", "保留旧档，重新开始？"},
    **{game: {"和棋", "棋局胜负", "开始新一局？", "棋局尚未保存"} for game in BOARDS},
}
ACTION_ROUTES["Chess"].add("选择升变棋子")
METRIC_ROUTES = {"HappyBall": {"本局成绩"}, "Tetris": {"本局结束"}, "FlappyBird": {"飞得不错"}, "Idiom": {"本轮回顾"}, "AircraftFire": {"历史成绩", "全部通关", "游戏结束"}, "GoldMiner": {"关卡目标"}, "Zuma": {"成绩明细"},
                 "Snake": {"准备开始", "已暂停", "满盘通关", "关卡通关", "本章已完成", "本局结束"}}

# These are real scope names in the rendered UGUI hierarchy. A missing sheet
# component alone cannot distinguish an arena cover, a reader, and a central card.
ARENA_SCOPES = {"Paused chessboard", "Paused board", "Board action overlay", "Pause cover",
                "Session cover", "Round result backdrop", "Tetris arena pause", "Tetris arena result", "Paused overlay"}
CENTRAL_SCOPES = {"Dialog overlay", "Board modal backdrop", "Aircraft Records overlay", "Aircraft Pause overlay",
                  "Aircraft Result overlay", "Aircraft Restart overlay", "Aircraft Help overlay", "Dino modal overlay",
                  "Flappy dialog overlay", "Gold Miner modal", "Gomoku dialog overlay", "LinkMatch dialog shade",
                  "Minesweeper dialog overlay", "SlidingPuzzle dialog overlay", "Snake dialog overlay",
                  "Sokoban dialog overlay", "Sudoku dialog overlay", "Tetris overlay", "Dialog input blocker", "Zuma help"}


# Only decisions with an immediate consequence may interrupt the center of the game.
# Keep this list independent of the documented target and of the actual UGUI hierarchy:
# relabelling a reading window in the inventory cannot make the artwork pass.
CENTRAL_DECISIONS = {
    "Host": {"退出应用？"},
    "2048": {"重新开始这一局？"},
    "AircraftFire": {"重新开始经典模式"},
    **{game: {"开始新一局？", "棋局尚未保存"} for game in BOARDS},
    "Dino": {"请调整游戏窗口", "等待恢复游戏窗口", "结束本局并更换方向？", "结束本局并返回选择？",
             "结束本局并返回大厅？", "重新开始这一局？", "离开前保存失败"},
    "Feihualing": {"处理本地进度？", "开始新局？", "结束这局学习？", "这一句接不上？", "结束整场竞技？", "结束整场竞速？"},
    "FlappyBird": {"结束这一局？"},
    "GoldMiner": {"开始新的挑战？", "暂时无法继续", "返回大厅？", "返回模式选择？", "进度文件无法读取", "重试本关？"},
    "Gomoku": {"同意悔棋吗？", "存档无法恢复", "进度尚未保存"},
    "HappyBall": {"重新开始这一局？"},
    "Idiom": {"保留旧档，重新开始？", "开始新的一局？", "恢复保存当前进度？"},
    "Jump": {"重新开始这一局？"},
    "LinkMatch": {"重新开始这一关？"},
    "Minesweeper": {"开始新的随机棋盘？"},
    "Sheep": {"重新开始本关？", "重新开始无尽挑战？"},
    "SlidingPuzzle": {"重新开始", "重玩本关？"},
    "Snake": {"关闭四边相通？", "开启四边相通？", "重新开始？"},
    "Sokoban": {"切换关卡？", "重新开始这一关？"},
    "Sudoku": {"查看一步解题帮助", "显示这一格的答案？", "替换这个难度的对局？",
               "重新开始这一局？ · 可见盘面", "重新开始这一局？ · 遮挡盘面"},
    "Tetris": {"存档暂不可用", "存档需要处理", "重新开始？", "重置损坏存档？"},
    "Watermelon": {"重新开始这一局？"},
    "Zuma": {"存档读取失败", "开始新的一局？", "重建存档？"},
}
CENTRAL_DECISIONS["Chess"].add("选择升变棋子")


def presentation_inventory():
    layouts = {}
    for line in INVENTORY.read_text(encoding="utf-8").splitlines():
        if not line.startswith("|"):
            continue
        cells = line.strip("|").split("|")
        owner = re.search(r"`([A-Za-z0-9]+)`", cells[0])
        if owner is None:
            continue
        if len(cells) != 4:
            raise ValueError(f"Invalid dialog inventory row: {line}")
        kind = cells[1].strip()
        titles = re.findall(r"`([^`]+)`", cells[2])
        if kind not in {"中央卡", "底部面板", "全屏隐私页", "隐私中央卡", "隐私底部面板", "场内遮罩"} or not titles:
            raise ValueError(f"Invalid dialog inventory row: {line}")
        for title in titles:
            key = owner[1], title
            if key in layouts:
                raise ValueError(f"Repeated dialog inventory entry: {key}")
            layouts[key] = kind
    return layouts


def observed_presentation(entry):
    if entry["presentation"] == "sheet":
        if entry["game"] == "Sudoku" and entry["scrimAlpha"] > .99:
            return "隐私底部面板"
        return "底部面板"
    scope = entry["overlay"]
    if scope in ARENA_SCOPES:
        return "场内遮罩"
    if scope == "Army handoff opaque screen":
        return "全屏隐私页"
    if scope == "Sudoku dialog overlay" and entry["scrimAlpha"] > .99:
        return "隐私中央卡"
    if scope in CENTRAL_SCOPES:
        return "中央卡"
    return "未识别容器 " + scope


def presentation_issue(entry, inventory):
    key = semantic_key(entry)
    expected = inventory.get(key)
    if expected is None:
        return "清册未登记 " + " / ".join(key)
    actual = observed_presentation(entry)
    if actual in {"中央卡", "隐私中央卡"} and key[1] not in CENTRAL_DECISIONS.get(key[0], set()):
        return f"{key[0]} / {key[1]} 没有需要立即决策的事项，不能使用中央卡"
    if actual != expected:
        return f"{key[0]} / {key[1]} 应为{expected}，实帧为{actual}"
    return None


@lru_cache(maxsize=1)
def idiom_titles():
    path = Path(__file__).resolve().parents[1] / "Assets/Resources/Idioms/catalog.bytes"
    with gzip.open(path, "rt", encoding="utf-8") as catalog:
        return {row[1] for row in json.load(catalog)["entries"]}


def semantic_key(entry):
    """Use route/role names when the visible headline includes a score, level, topic or answer."""
    game, overlay, title = (entry[k] for k in ("game", "overlay", "window"))
    if game in ("Fixture canvas", "XanaduYonder UI"):
        game = "Host"
    elif game == "Bakery UI fixture" and overlay == "Dialog overlay" and title == "暂时无法打开":
        game = "Host"
    elif game == "2048 host":
        game = "2048"
    if game == "Sheep" and overlay in ("新局道具次数", "旸了个旸 · 设置", "第二关难度", "选择第二关难度"):
        title = overlay
    elif game == "Idiom":
        if "次提示" in title:
            title = "提示线索"
        elif entry.get("role") == "成语释义" or title in idiom_titles():
            title = "成语释义"
    elif game == "Army" and overlay == "Army handoff opaque screen" and entry.get("role") == "同机交接":
        title = entry["role"]
    elif game in BOARDS and overlay == "Board modal backdrop" and title.endswith("获胜"):
        title = "棋局胜负"
    elif game == "Sudoku" and entry.get("role"):
        title = entry["role"]
    elif game == "Snake" and re.match(r"^\d+\s", title):
        title = "关卡说明"
    elif game == "Tetris" and overlay == "Tetris arena result":
        title = "本局结束"
    elif game == "HappyBall" and re.fullmatch(r"本局\s*\d+", title):
        title = "本局成绩"
    elif game == "LinkMatch":
        title = re.sub(r"第\s*\d+\s*关", "关卡", title)
    elif game == "GoldMiner" and re.fullmatch(r"第\s*\d+\s*关", title):
        title = "关卡目标"
    elif game == "Gomoku":
        title = re.sub(r"玩家\s*\d+\s*获胜", "本地棋局胜负", title)
    return game, title



RUNTIME = Path(__file__).resolve().parents[1] / "Assets/Scripts/Runtime"
DIALOG_METHODS = (r"(?:CreateModal|CreateReadingModal|CreateSheet|Dialog|ShowDialog|ShowInformation|showInformation|OpenPanel|OpenDialog|"
                  r"BeginDialog|ShowMessageDialog|OpenSheet|OpenModal|OpenSheetPage|Confirm)")
SOURCE_CALLS = re.compile(
    rf'\b{DIALOG_METHODS}\s*\(\s*"([^"\n]+)"\s*[,)]|'
    r'\bDialogTitle\s*\(\s*sheet\s*,\s*width\s*,\s*"([^"\n]+)"\s*[,)]', re.IGNORECASE)
CONDITIONAL_CALLS = re.compile(
    rf'\b(?:{DIALOG_METHODS}|SetOverlay|Overlay)\s*\(\s*[^,;"\n]+?\?\s*"([^"\n]+)"\s*:\s*"([^"\n]+)"\s*[,)]',
    re.IGNORECASE)

# Report source locations for the rendered component evidence. Source references alone confer no credit.
COMPONENT_SOURCE = re.compile(
    r'//[^\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|'
    r'\bnew\s+(DialogActionGroup|DialogMetricTable)\s*\(', re.DOTALL)


def component_sources():
    result = defaultdict(list)
    for file in sorted(RUNTIME.rglob("*.cs")):
        source = file.read_text(encoding="utf-8")
        for match in COMPONENT_SOURCE.finditer(source):
            if match[1]:
                line = source.count("\n", 0, match.start()) + 1
                result[match[1]].append(str(file.relative_to(RUNTIME)) + ":" + str(line))
    return result


def source_windows(rendered):
    """Find literal headings and both outcomes of a conditional heading. Composed text uses the role inventory."""
    locations = defaultdict(list)
    for file in sorted(RUNTIME.rglob("*.cs")):
        source = file.read_text(encoding="utf-8")
        relative = file.relative_to(RUNTIME)
        for pattern in (SOURCE_CALLS, CONDITIONAL_CALLS):
            for match in pattern.finditer(source):
                line = source.count("\n", 0, match.start()) + 1
                for title in filter(None, match.groups()):
                    if not re.search(r"[\u3400-\u9fff]", title):
                        continue  # Internal route identifiers such as LinkMatch's "restart" are not headings.
                    game = relative.parts[0]
                    if file.name == "AppController.cs":
                        game = "Host" if title == "退出应用？" else "2048"
                    elif game == "App":
                        game = "Bakery" if file.name == "AppController.BakeryBasket.cs" else "Host"
                    locations[game, title].append(f"{relative}:{line}")
    declarations = []
    for (game, window), where in sorted(locations.items()):
        owners = {game}
        if game == "BoardGames":
            owners = {"Chess"} if window == "选择升变棋子" else BOARDS
        missing = sorted(owner for owner in owners if (owner, window) not in rendered)
        declarations.append({"game": game, "window": window, "locations": where, "missing_games": missing,
                             "verified": not missing})
    return declarations


def metric_panel_edges(title, labels):
    if (not title or not title["direct"] or not title["alignment"].endswith("Left") or
            not title.get("parentId")):
        return []
    rows = defaultdict(dict)
    for item in labels:
        part = item.get("metricPart")
        if item.get("sharedMetric") and item.get("familyId") == title["parentId"] and part in ("name", "value"):
            rows[item["parentId"]][part] = item
    # A key and its value can share a line or stack vertically. Their outer edges describe
    # the table track in both layouts. Children of inset cards have a different familyId.
    tracks = []
    for row in rows.values():
        if len(row) == 2:
            key, value = row["name"], row["value"]
            tracks.append((key["left"], value["left"] + value["width"], min(key["top"], value["top"]),
                           max(item["top"] + item.get("height", 0) for item in row.values())))

    # Two tables may also be drawn side by side directly on the same panel. Recognize their
    # non-overlapping tracks on the same line, including the taller column's remaining rows.
    columns = set()
    for index, (left, right, top, bottom) in enumerate(tracks):
        for x1, x2, y1, y2 in tracks[index + 1:]:
            if (right <= x1 + 2 or x2 <= left + 2) and min(bottom, y2) - max(top, y1) > 2:
                columns.update(((left, right), (x1, x2)))
    full = [(left, right) for left, right, _, _ in tracks
            if not any(abs(left - a) <= 2 and abs(right - b) <= 2 for a, b in columns)]
    errors = []
    for index, expected, edge in ((0, title["left"], "项目列左边线"), (1, title["left"] + title["width"], "数值列右边线")):
        actual = max((track[index] for track in full), key=lambda x: abs(x - expected), default=expected)
        if abs(actual - expected) > 2:
            errors.append(f"直属成绩表的{edge} {actual:.1f} 与标题栏 {expected:.1f} 不齐")
    return errors


def alignment_issues(entry):
    """Compare the text column inside one rendered surface, normalized to a width of 360."""
    labels = entry.get("alignmentLabels")
    if not labels:
        return ["缺少本帧的文字布局测量"]
    title = next((label for label in labels if label["role"] == "heading"), None)
    errors = metric_panel_edges(title, labels)
    sections = [label for label in labels if label["role"] == "section"]
    sheet = entry["presentation"] == "sheet"
    rows = [label for label in labels if label["role"] in ("disclosure", "switch") and not label["compact"]]
    navigation = [label for label in rows if label["role"] == "disclosure"]
    prose = [label for label in labels if label["role"] == "label" and label["width"] >= 215
             and any(char.isalpha() for char in label["text"])]
    # Map paragraphs, full-width control captions, and section headers to separate columns.
    # A compact two-column choice, numeric stepper or confirmation button has its own internal alignment.
    def left(label):
        return label["alignment"].endswith("Left")

    def snippet(label):
        return repr(label["text"].splitlines()[0][:16])

    def need_left(label, category):
        if not left(label):
            errors.append(f"{category} {snippet(label)} 使用 {label['alignment']}")

    def same_column(category, items):
        if len(items) < 2:
            return
        lo, hi = min(items, key=lambda item: item["left"]), max(items, key=lambda item: item["left"])
        # Approximately one pixel on a 320-wide capture with an inset rounded independently at both ends.
        if hi["left"] - lo["left"] > 2:
            errors.append(f"{category} {snippet(lo)} 和 {snippet(hi)} 的左边线为 {lo['left']:.1f} 和 {hi['left']:.1f}")

    # A numbered directory is identifiable even if every item was built as a plain action button.
    numbered_rows = [label for label in labels if label["role"] in ("control", "disclosure") and
                     not label["compact"] and re.match(r"^\s*\d+(?:[.．、]\s*|\s+)\D", label["text"])]
    if len(numbered_rows) >= 2:
        for row in numbered_rows:
            need_left(row, "编号目录项")
        same_column("编号目录项", numbered_rows)

    controls = defaultdict(list)
    for label in labels:
        if label["role"] == "control" and not label["compact"] and label["width"] >= 215 and label.get("control"):
            controls[label.get("controlId") or label["control"]].append(label)
    descriptions = []
    for group in controls.values():
        # Two stacked captions of similar width are a row title and description, including
        # custom navigation/choice rows implemented without the shared Disclosure component.
        if len(group) == 2 and 2 < abs(group[0]["top"] - group[1]["top"]) <= 40 and abs(group[0]["width"] - group[1]["width"]) < 8:
            for label in group:
                need_left(label, "菜单项标题和说明")
            descriptions.extend(group)
    same_column("菜单项标题和说明", descriptions)

    for row in rows:
        need_left(row, "通栏设置/菜单项")
    same_column("同列菜单标签", navigation)
    same_column("同列开关标签", [label for label in rows if label["role"] == "switch"])
    nav_groups = defaultdict(list)
    for row in navigation:
        nav_groups[row.get("group")].append(row)
    for group, siblings in nav_groups.items():
        if len(siblings) < 2:
            continue
        top, bottom = min(row["top"] for row in siblings), max(row["top"] for row in siblings)
        for label in labels:
            if (label["role"] == "control" and label.get("group") == group and not label["compact"] and top < label["top"] < bottom
                    and any(abs(label["controlLeft"] - row["controlLeft"]) < 2 and
                            abs(label["controlWidth"] - row["controlWidth"]) < 2 for row in siblings)):
                need_left(label, "同一组菜单项")

    if title is None:
        return errors  # Label-only HUD covers still have an inventory of every rendered text/control.
    if entry.get("overlay") in CENTRAL_SCOPES and not sheet:
        decision_body = [item for item in prose if item.get("lines", 0) >= 2 and not item.get("sharedMetric") and
                         not item.get("metricPart") and not item.get("readingArt") and
                         (any(char in item["text"] for char in "。！？；，.!?;") or
                          re.search(r"[^\W\d_]{6,}", item["text"]))]
        if decision_body:
            for item in (title, *decision_body):
                need_left(item, "中央确认多行说明")
            same_column("中央确认标题与多行说明", [title, *decision_body])
    # Numbered instructions use hanging indents. Match each leading number against
    # the adjacent paragraph in its row and validate both columns independently.
    markers = [label for label in labels if label["role"] == "label" and label["text"].isdigit() and label["width"] <= 45]
    numbered = [(marker, body) for body in prose for marker in markers
                if abs(body["top"] - marker["top"]) <= 3 and
                0 <= body["left"] - marker["left"] - marker["width"] <= 32]
    if len({marker["text"] for marker, _ in numbered}) < 2:
        numbered = []
    numbered_bodies = [body for _, body in numbered]
    numbered_markers = [marker for marker, _ in numbered]
    for body in numbered_bodies:
        need_left(body, "编号条目正文")
    same_column("编号条目正文", numbered_bodies)
    same_column("编号列", numbered_markers)
    read = []
    for label in prose:
        if label in numbered_bodies:
            continue
        paragraph = label["text"]
        detailed = len(paragraph) >= 55 and (paragraph.count("。") >= 2 or
                    ("\n\n" in paragraph and any(sum(c.isalpha() for c in line) >= 28 for line in paragraph.splitlines())))
        sentence = any(char in paragraph for char in "。！？")
        if ((label["reading"] and (left(label) or detailed or left(title))) or
                (label["direct"] and (detailed or (left(title) and sentence)))):
            read.append(label)
    # Only actual reading groups (including compact informational cards with a left-aligned message)
    # bind the heading to the paragraph. A centered score and its short centered status remain a valid result card.
    plain = [label for label in prose if label["direct"] and left(label) and label not in numbered_bodies]
    if sheet or read or plain or numbered or descriptions or len(navigation) >= 2 or len(numbered_rows) >= 2:
        need_left(title, "阅读/设置标题")
        for label in sections + read:
            need_left(label, "分组或正文")
        peers = [*sections, *numbered_markers]
        if not sheet and len(navigation) >= 2:
            peers.extend(navigation)
        cards = defaultdict(list)
        for label in read:
            if label.get("card"):
                cards[label["card"]].append(label)
            else:
                peers.append(label)
        for card in cards.values():
            same_column("卡片内正文", card)
        if sheet:
            for label in prose:
                if label["direct"] and label not in peers and label not in numbered_bodies:
                    need_left(label, "设置说明")
                    peers.append(label)
        else:
            peers.extend(label for label in plain if label not in peers)
        same_column("标题与正文", [title, *peers])
    return errors


# Historic score screens encoded multiple label/value rows in one Text. Layout must not depend on spaces.
SPACED_STAT = re.compile(r"^\s*[^\s\d][^\n]{0,24}?\S[ \t\u3000]{2,}(?:第\s*)?[+−-]?[\d,]+(?:\s*[分关层枚个次秒%])?\s*$")


def current_layout(entry):
    labels = entry.get("alignmentLabels") or []
    fields = {"parentId", "familyId", "font", "fontStyle", "ink", "renderedFontSize", "height",
              "controlTop", "controlHeight", "horizontalScroll", "glyphMeasured", "glyphTop", "glyphBottom",
              "plainReadingViewport", "readingOverflows", "readingArt", "viewportTop", "viewportHeight"}
    return entry.get("layoutAuditVersion") == 4 and bool(labels) and all(
        fields <= item.keys() and "actionGroupId" in item and bool(item["actionGroupId"]) == bool(item.get("sharedAction"))
        for item in labels)


def reading_spacing(entry):
    """Measure visible title-to-text and text-to-action gaps on an unillustrated, fully fitted ScrollText card."""
    labels = entry.get("alignmentLabels") or []
    heading = next((item for item in labels if item["role"] == "heading" and item["direct"]), None)
    texts = [item for item in labels if item["role"] in ("label", "section")]
    if not heading or len(texts) != 1:
        return False, []
    body = texts[0]
    if (not body.get("plainReadingViewport") or body["familyId"] != heading["parentId"] or
            body.get("readingOverflows") or body.get("readingArt")):
        return False, []
    actions = [item for item in labels if item["role"] == "control" and item["group"] == heading["parentId"] and
               item["controlTop"] >= body["viewportTop"]]
    if not actions:
        return False, []
    if not heading["glyphMeasured"] or not body["glyphMeasured"]:
        return True, ["短正文未采到标题或正文的实际字形边界"]
    if body["glyphTop"] < body["viewportTop"] - 2 or body["glyphBottom"] > body["viewportTop"] + body["viewportHeight"] + 2:
        return True, ["短正文的实际字形超出阅读视口"]
    top_gap = body["glyphTop"] - heading["glyphBottom"]
    bottom_gap = min(item["controlTop"] for item in actions) - body["glyphBottom"]
    # Surface width is 360. Allow generous line-relative padding for the accessibility font setting.
    limits = (max(36, 2 * body["renderedFontSize"]), max(32, 1.8 * body["renderedFontSize"]))
    errors = []
    for name, gap, limit in zip(("标题末字形至正文首行", "正文末行至首个操作"), (top_gap, bottom_gap), limits):
        if gap < -2 or gap > limit:
            errors.append(f"短正文{name}的实际间距 {gap:.1f}，允许 0 至 {limit:.1f}")
    return True, errors


def statistic_issues(labels):
    errors = []
    containers = defaultdict(lambda: defaultdict(list))
    reading_groups = defaultdict(list)
    def same_type(a, b):
        return (all(a.get(key) == b.get(key) for key in ("font", "fontStyle", "ink")) and
                abs(a.get("renderedFontSize", 0) - b.get("renderedFontSize", 0)) <= .75)

    for label in labels:
        if label.get("parentId") and not label.get("controlId"):
            reading_groups[label["parentId"]].append(label)
        if label["role"] != "label":
            continue
        lines = label["text"].splitlines()
        if sum(bool(SPACED_STAT.fullmatch(line)) for line in lines) >= 2:
            errors.append("多行成绩使用空白拼列：" + lines[0].strip())
        if label.get("familyId") and label.get("parentId"):
            containers[label["familyId"]][label["parentId"]].append(label)

    # Compare consecutive paragraphs inside the same reading container. A heading, caption,
    # attributed quote or other type of content starts another group.
    for items in reading_groups.values():
        previous = None
        for item in sorted(items, key=lambda label: label["top"]):
            paragraph = item["text"].strip()
            if (item["role"] != "label" or not item["reading"] or item["width"] < 180 or
                    len(paragraph) < 10 or paragraph[-1:] not in ("。", "！", "？", ".", "!", "?") or
                    " · " in paragraph.splitlines()[0][:18]):
                previous = None
                continue
            if (previous and abs(item["left"] - previous["left"]) <= 2 and abs(item["width"] - previous["width"]) <= 2
                    and not same_type(item, previous)):
                errors.append("相邻同级阅读正文样式不一致：" + previous["text"][:12] + " / " + paragraph[:12])
            previous = item

    # Compare repeated read-only data rows. Each row has a name and a numeric result.
    # Decorative dashboard numbers, explanatory paragraphs and standalone hero scores form no such group.
    for siblings in containers.values():
        rows = []
        for children in siblings.values():
            metric = {child.get("metricPart"): child for child in children if child.get("metricPart")}
            if metric:
                if set(metric) != {"name", "value"} or len(children) != 2:
                    errors.append("成绩行缺少独立的名称或数值：" + children[0]["text"])
                    continue
                key, value = metric["name"], metric["value"]
                if (not same_type(key, value) or not key["alignment"].endswith("Left") or
                        not value["alignment"].endswith("Right")):
                    errors.append("成绩行的名称与数值未使用统一正文字体和左右列：" + key["text"])
                rows.append((key, value))
                continue
            if len(children) != 2:
                continue
            values = [item for item in children if re.fullmatch(r"(?:第\s*)?[+−-]?[\d,.]+(?:\s*[分关层枚个次秒%])?", item["text"].strip())]
            if len(values) == 1:
                key = next(item for item in children if item is not values[0])
                if any(c.isalpha() for c in key["text"]):
                    rows.append((key, values[0]))
        if len(rows) < 2:
            continue
        # Two adjacent summary tiles can have different themes. A single vertical table has common column tracks.
        rows.sort(key=lambda row: row[0]["top"])
        columns = []
        for row in rows:
            previous = next((column for column in columns if
                             (column[0][0].get("metricPart") and row[0].get("metricPart")) or
                             abs(column[0][0]["left"] - row[0]["left"]) < 24), None)
            if previous is None:
                columns.append([row])
            else:
                previous.append(row)
        for column in columns:
            if len(column) < 2:
                continue
            for index in (0, 1):
                peers = [row[index] for row in column]
                ref = peers[0]
                if any(item["alignment"] != ref["alignment"] or not same_type(item, ref) for item in peers[1:]):
                    errors.append("同列成绩文字样式不一致：" + "、".join(item["text"] for item in peers))
                def edge(item):
                    if item["alignment"].endswith("Right"):
                        return item["left"] + item["width"]
                    if item["alignment"].endswith("Center"):
                        return item["left"] + item["width"] / 2
                    return item["left"]
                if max(map(edge, peers)) - min(map(edge, peers)) > 2:
                    errors.append("同列成绩文字边线不齐：" + "、".join(item["text"] for item in peers))
    return errors


def shared_group_issues(labels):
    owners = defaultdict(dict)
    for label in labels:
        if label.get("actionGroupId") and label.get("controlId"):
            owners[label["actionGroupId"]].setdefault(label["controlId"], label)
    errors = []
    for controls in owners.values():
        peers = sorted(controls.values(), key=lambda item: item["controlTop"])
        if len(peers) < 2:
            continue
        if len({(p.get("font"), p.get("fontStyle")) for p in peers}) > 1:
            errors.append("同一公共操作组的按钮文字字体或字重不一致：" + "、".join(p["text"] for p in peers))
        if max(p["renderedFontSize"] for p in peers) - min(p["renderedFontSize"] for p in peers) > .75:
            errors.append("同一公共操作组的按钮标题实际字号不一致：" + "、".join(p["text"] for p in peers))
        rows = []
        for peer in peers:
            top = peer["controlTop"]
            bottom = top + peer["controlHeight"]
            if rows and abs(top - rows[-1][0]) <= 2:
                rows[-1][1] = max(rows[-1][1], bottom)
            else:
                rows.append([top, bottom])
        gaps = [b[0] - a[1] for a, b in zip(rows, rows[1:])]
        if len(gaps) >= 2 and max(gaps) - min(gaps) > 2:
            errors.append("同一公共操作组的纵向间距不一致：" + "、".join(p["text"] for p in peers))
    return errors


def action_issues(entry, measured_groups=None):
    """Compare actual hit rectangles and caption positions in a common action area, on the same 360-unit scale."""
    labels = entry.get("alignmentLabels") or []
    groups = defaultdict(lambda: defaultdict(list))
    heading = next((item for item in labels if item["role"] == "heading"), {})
    for item in labels:
        if item["role"] in ("control", "disclosure", "switch", "field") and item.get("controlId"):
            groups[item["group"]][item["controlId"]].append(item)
    errors = shared_group_issues(labels)
    stacks = 0
    for controls in groups.values():
        rows = []
        by_control_y = sorted(controls.values(), key=lambda captions: captions[0].get("controlTop", captions[0]["top"]))
        for captions in by_control_y:
            item = captions[0]
            y = item.get("controlTop", item["top"])
            # A compact control sharing the title band belongs to the window chrome.
            if (heading and item["controlWidth"] < 72 and item["controlLeft"] >= 260 and
                    (abs(y - heading["top"]) < max(28, heading.get("height", 0)) or
                     (item["text"].strip() in ("×", "✕") and y < heading["top"]))):
                continue
            if not rows or abs(y - rows[-1][0][0].get("controlTop", rows[-1][0][0]["top"])) > 2:
                rows.append([])
            rows[-1].append(captions)
        disclosure_count = sum(captions[0]["role"] == "disclosure" for row in rows for captions in row)
        has_fields = any(captions[0]["role"] in ("field", "switch") for row in rows for captions in row)
        stack = []
        for row in rows:
            primary = [captions[0] for captions in row]
            # Form fields, book/catalog items with subtitles and horizontal-scrolling chip strips have
            # content-sized cells. Keep them out of the sibling command group, including their accessory buttons.
            if any(len(captions) > 1 for captions in row) or any(
                    item["role"] in ("switch", "field") or item.get("horizontalScroll") for item in primary):
                continue
            if entry["presentation"] == "sheet" and any(
                    (has_fields and item["role"] == "disclosure") or
                    re.match(r"^\s*\d+(?:[.．、]\s*|\s+)\D", item["text"]) for item in primary):
                continue
            if all(item["role"] == "disclosure" for item in primary) and disclosure_count >= 2:
                continue
            # Horizontal scrolling metadata was not included in old captures.
            if entry["presentation"] == "sheet" and any("horizontalScroll" not in item and
                    item["controlLeft"] + item["controlWidth"] > 362 for item in primary):
                continue
            stack.append(sorted(primary, key=lambda item: item["controlLeft"]))
        if not stack:
            continue
        stacks += 1
        if measured_groups is not None:
            measured_groups.append(stack)
        buttons = [item for row in stack for item in row if "controlHeight" in item and "controlTop" in item]
        for index, first in enumerate(buttons):
            for second in buttons[index + 1:]:
                overlap_x = (min(first["controlLeft"] + first["controlWidth"], second["controlLeft"] + second["controlWidth"])
                             - max(first["controlLeft"], second["controlLeft"]))
                overlap_y = (min(first["controlTop"] + first["controlHeight"], second["controlTop"] + second["controlHeight"])
                             - max(first["controlTop"], second["controlTop"]))
                if min(overlap_x, overlap_y) > 2:
                    errors.append("操作按钮热区互相覆盖：" + first["text"] + " / " + second["text"])
        for row in stack:
            for item in row:
                mid = item["left"] + item["width"] / 2
                control_mid = item["controlLeft"] + item["controlWidth"] / 2
                vertical_offset = (item["top"] + item["height"] / 2 - item["controlTop"] - item["controlHeight"] / 2
                                   if "height" in item and "controlTop" in item else 0)
                if item["alignment"] != "MiddleCenter" or abs(mid - control_mid) > 2 or abs(vertical_offset) > 2:
                    errors.append("操作按钮文字未居中：" + item["text"])
            if max(i["controlWidth"] for i in row) - min(i["controlWidth"] for i in row) > 2:
                errors.append("同排操作按钮不等宽：" + "、".join(i["text"] for i in row))
            if max(i.get("controlHeight", 0) for i in row) - min(i.get("controlHeight", 0) for i in row) > 2:
                errors.append("同排操作按钮不等高：" + "、".join(i["text"] for i in row))
            gaps = [b["controlLeft"] - a["controlLeft"] - a["controlWidth"] for a, b in zip(row, row[1:])]
            if gaps and max(gaps) - min(gaps) > 2:
                errors.append("并排操作间距不一致：" + "、".join(i["text"] for i in row))
        # Footer buttons must align to one track. Combining a full-width action with an equal pair
        # below is valid; compare the outer edges of both rows instead of comparing individual widths.
        # A sheet can also contain compact option/stepper groups with their own tracks.
        form = entry["presentation"] == "sheet" and has_fields
        tracks = [row for row in stack if not form or (len(row) == 1 and row[0]["controlWidth"] >= 150)]
        for a, b in zip(tracks, tracks[1:]):
            if len(a) == len(b) and abs(a[0].get("controlHeight", 0) - b[0].get("controlHeight", 0)) > 2:
                errors.append("同列操作按钮不等高：" + a[0]["text"] + " / " + b[0]["text"])
            if (abs(a[0]["controlLeft"] - b[0]["controlLeft"]) > 2 or
                abs(a[-1]["controlLeft"] + a[-1]["controlWidth"] - b[-1]["controlLeft"] - b[-1]["controlWidth"]) > 2):
                errors.append("上下操作行左右边线不齐：" + a[0]["text"] + " / " + b[0]["text"])
    return errors, stacks


def component_adoption(role, entry, groups):
    game, window = role
    required_actions = window in ACTION_ROUTES.get(game, ())
    required_metrics = window in METRIC_ROUTES.get(game, ())
    has_actions = any(item.get("sharedAction") for group in groups for row in group for item in row)
    labels = entry.get("alignmentLabels") or []
    metrics = [item for item in labels if item.get("metricPart")]
    has_metrics = any(item.get("sharedMetric") for item in metrics)
    errors = []
    if required_actions and not has_actions:
        errors.append("已登记的操作组未采到公共组件创建的实际按钮")
    if (required_metrics and not has_metrics) or (has_metrics and not all(item.get("sharedMetric") for item in metrics)):
        errors.append("已登记的成绩表缺少公共组件创建的名称或数值")
    if has_metrics:
        pairs = defaultdict(list)
        for item in metrics:
            pairs[item.get("parentId")].append(item["metricPart"])
        if any(sorted(parts) != ["name", "value"] for parts in pairs.values()):
            errors.append("成绩表的每行须同时呈现一个名称和一个数值")
    families = {item.get("familyId") for item in metrics if item.get("sharedMetric") and item.get("familyId")}
    other_rows = defaultdict(list)
    for item in labels:
        if item.get("role") == "label" and item.get("familyId") in families and not item.get("sharedMetric"):
            other_rows[item.get("parentId")].append(item)
    for pair in other_rows.values():
        if len(pair) == 2 and any(re.fullmatch(r"[+−-]?[\d,.]+", label["text"].strip()) for label in pair):
            errors.append("同表出现手工排版的成绩行：" + " / ".join(label["text"] for label in pair))
    for group in groups:
        for group_index, row in enumerate(group):
            # A four-piece selector and its independent cancellation footer are separate areas.
            # Adjacent rows of the same arrangement on the same parent form one command group.
            peers = row[:]
            if group_index and len(row) == len(group[group_index - 1]):
                peers.extend(group[group_index - 1])
            if len(peers) < 2:
                continue
            marked = [item.get("sharedAction", False) for item in peers]
            compact_choices = entry["presentation"] == "sheet" and len(row) >= 2 and all(item["compact"] for item in peers)
            if not all(marked) and (any(marked) or (required_actions and not compact_choices)):
                errors.append("同组出现手工排版的操作：" + "、".join(item["text"] for item in peers if not item.get("sharedAction")))
    return has_actions, has_metrics, list(dict.fromkeys(errors))


def image_issues(path, entry, root, pixel_owners):
    errors = []
    with Image.open(path) as image:
        if image.size != (entry["width"], entry["height"]):
            errors.append("Unexpected dimensions in " + str(path))
        pixels = image.convert("RGB")
        if all(low == high for low, high in pixels.getextrema()):
            errors.append("Empty frame " + str(path))
        digest = (image.size, hashlib.sha256(pixels.tobytes()).digest())
        owner, first_path = pixel_owners.setdefault(digest, (entry["window"], path))
        if owner != entry["window"]:
            errors.append(f"不同标题共享完全相同的实帧：{first_path.relative_to(root)} / {path.relative_to(root)}")
    return errors


def interaction_fixture(entry):
    suite, game, overlay, title = (entry[k] for k in ("suite", "game", "overlay", "window"))
    if suite == "host-save-isolation":
        return True  # This store-isolation suite creates inactive pages inside a synthetic host.
    if suite in {"classic-boards-ui", "navigation-targets"}:
        # A synthetic closing button is destroyed to exercise Unity's retired keyboard selection.
        return (game, overlay, title) == ("BoardGame", "Host settings focus return", "完成")
    if suite == "minigame-ui":
        if (game, overlay, title) in {("Outside tap fixture", "Check shade", "Check shade"),
                                     ("Lobby", "Late-bound scrim", "点击范围检查")}:
            return True
        return game == "Fixture canvas" and overlay == "Dialog overlay" and title in {
            "提示", "说明", "确认操作？", "普通确认", "点击范围检查"}
    if suite == "idiom-ui" and overlay == "Dialog overlay":
        return ((game == "UI fixture canvas" and title in {"点击范围检查", "普通确认"}) or
                (game == "Idiom" and title in {"真实外侧点击", "真实成语弹窗"}))
    return False


def review(root):
    pictures = {}
    backdrop_returns = defaultdict(set)
    for manifest in sorted(root.glob("*/outside.jsonl")):
        for line in manifest.read_text(encoding="utf-8").splitlines():
            event = json.loads(line)
            if interaction_fixture(event):
                continue
            if not event.get("section"):
                raise ValueError(f"Backdrop return without a destination in {manifest}")
            backdrop_returns[semantic_key(event)].add(event["section"])
    observed = set()
    observed_roles = set()
    diagnostics = set()
    unpresented = set()
    for manifest in sorted(root.glob("*/windows.jsonl")):
        for line in manifest.read_text(encoding="utf-8").splitlines():
            entry = json.loads(line)
            key = tuple(entry[k] for k in ("suite", "game", "overlay", "window", "presentation"))
            # SetOverlay clears its reusable heading before deactivation. At that instant
            # the old best-score field is the observer's only nonempty label.
            empty_tetris = (entry["game"] == "Tetris" and entry["overlay"] == "Tetris overlay" and
                            re.fullmatch(r"最高纪录(?:\s*\d+|暂不可读)", entry["window"]))
            empty_sheep = entry["game"] == "Sheep" and entry["overlay"] == "Round result backdrop" and entry["window"] == "重新开始"
            if not entry.get("png") and (empty_tetris or empty_sheep):
                unpresented.add(key)
                continue
            if interaction_fixture(entry):
                diagnostics.add(key)
                continue
            observed.add(key)
            observed_roles.add(semantic_key(entry))
            if entry.get("png"):
                path = manifest.parent / entry["png"]
                pictures[(key, path)] = entry
    if not observed:
        raise SystemExit("No dialog manifests in " + str(root))

    confirmed = set()
    roles = set()
    raw_windows = set()
    evidence = defaultdict(list)
    problems = []
    alignment_frames = 0
    alignment_failures = []
    action_groups = 0
    action_frames = 0
    action_failures = []
    body_failures = []
    measurement_failures = []
    reader_frames = 0
    reader_failures = []
    reader_roles = set()
    component_failures = []
    component_roles = {"actions": defaultdict(set), "metrics": defaultdict(set)}
    pixel_owners = {}
    inventory = presentation_inventory()
    layout_errors = []
    sheep_sections = set()
    observed_layouts = defaultdict(set)
    for (key, path), entry in sorted(pictures.items()):
        if not path.is_file():
            problems.append("Missing PNG " + str(path))
            continue
        problems.extend(image_issues(path, entry, root, pixel_owners))
        suite, game, overlay, window, kind = key
        issues = alignment_issues(entry)
        prefix = str(path.relative_to(root)) + " · "
        alignment_failures.extend(prefix + issue for issue in issues)
        measured_groups = []
        actions, groups = action_issues(entry, measured_groups)
        body = statistic_issues(entry.get("alignmentLabels") or [])
        reader, reading_errors = reading_spacing(entry)
        reader_frames += int(reader)
        if reader:
            reader_roles.add(semantic_key(entry))
        reader_failures.extend(prefix + issue for issue in reading_errors)
        current = current_layout(entry)
        if not current:
            measurement_failures.append(prefix + "缺少当前版本的按钮、字形或阅读视口测量，需重新采图")
        action_groups += groups
        action_frames += int(bool(groups))
        action_failures.extend(prefix + issue for issue in actions)
        body_failures.extend(prefix + issue for issue in body)
        if current and not (issues or actions or body or reading_errors):
            alignment_frames += 1
        role = semantic_key(entry)
        shared_actions, shared_metrics, component_errors = component_adoption(role, entry, measured_groups)
        component_failures.extend(prefix + issue for issue in component_errors)
        for component, used in (("actions", shared_actions), ("metrics", shared_metrics)):
            if used:
                component_roles[component][role[0]].add(role[1])
        roles.add(role)
        owner, _ = role
        raw_windows.add((owner, window))
        observed_layouts[observed_presentation(entry)].add(role)
        issue = presentation_issue(entry, inventory)
        if issue:
            layout_errors.append(str(path.relative_to(root)) + " · " + issue)
        if kind == "sheet":
            if not entry["bottomAligned"]:
                problems.append(f"{suite} / {game} / {window} has a gap at the canvas edge")
            if entry["scrimAlpha"] <= 0:
                problems.append(f"{suite} / {game} / {window} has no dimming")
            if suite == "classic-boards-ui" and window == "对局设置" and entry.get("section"):
                confirmed.add((game, entry["section"], entry["width"], entry["height"]))
            if role == SHEEP_MENU and entry.get("section"):
                sheep_sections.add((entry["section"], entry["width"], entry["height"]))
        evidence[(suite, game)].append((entry, path.relative_to(root).as_posix()))
    required_sections = len(BOARDS) * len(BOARD_SECTIONS) * len(BOARD_SIZES)
    missing_board = sorted(f"{game} / {window} / {w}x{h}"
                           for game in BOARDS for window in BOARD_SECTIONS for w, h in BOARD_SIZES
                           if (game, window, w, h) not in confirmed)
    required_sheep = {(section, w, h) for section in SHEEP_SECTIONS for w, h in SHEEP_SIZES}
    missing_sheep = sorted(f"{section} / {w}x{h}" for section, w, h in required_sheep - sheep_sections)
    missing_inventory = [" / ".join(key) for key in sorted(inventory.keys() - roles)]
    unlisted = [" / ".join(key) for key in sorted(roles - inventory.keys())]
    # The same production screen is often opened by both a state-only and a visual suite.
    unrendered = [" / ".join(key) for key in sorted(observed_roles - roles)]
    baseline = json.loads(BASELINE.read_text(encoding="utf-8"))
    known = {(game, window) for game, windows in baseline.items() for window in windows}
    missing_known = [" / ".join(key) for key in sorted(known - roles)]
    adoption_gaps = []
    for kind, required in (("actions", ACTION_ROUTES), ("metrics", METRIC_ROUTES)):
        for game, windows in required.items():
            for window in sorted(windows - component_roles[kind][game]):
                adoption_gaps.append(f"{kind} / {game} / {window}")
        if len([game for game, windows in component_roles[kind].items() if windows]) < 2:
            adoption_gaps.append(f"{kind} 至少需要两个游戏的公共组件实帧")
    declared = source_windows(raw_windows)
    missing_declared = [row["game"] + " / " + row["window"] + " (" + ", ".join(row["locations"]) + ")"
                        for row in declared if not row["verified"]]
    (root / "source-declarations.json").write_text(json.dumps(declared, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    required_backdrops = {key for key, kind in inventory.items() if kind != "全屏隐私页"}
    missing_backdrops = sorted(required_backdrops - backdrop_returns.keys())
    sheep_destinations = {"入场选择保持打开，未发牌", "入场展开设置保持打开，未发牌", "返回大厅且未开启任何牌局"}
    missing_sheep_destinations = sorted(sheep_destinations - backdrop_returns.get(SHEEP_MENU, set()))
    summary = {"missing_sheep_backdrop_states": missing_sheep_destinations, "backdrop_states_checked": len(required_backdrops & backdrop_returns.keys()),
               "backdrop_states_required": len(required_backdrops),
               "backdrop_states": {" / ".join(key): sorted(destinations) for key, destinations in sorted(backdrop_returns.items())},
               "missing_backdrop_state_evidence": [" / ".join(key) for key in missing_backdrops],
               "source_windows_required": len(declared), "source_windows_verified": len(declared) - len(missing_declared),
               "inventory_windows_required": len(inventory), "inventory_windows_verified": len(inventory.keys() & roles),
               "presentation_role_counts": {kind: len(keys) for kind, keys in sorted(observed_layouts.items())},
               "missing_inventory_windows": missing_inventory, "unlisted_windows": unlisted, "presentation_errors": layout_errors,
               "sheep_menu_sections_required": len(required_sheep), "sheep_menu_sections_verified": len(required_sheep & sheep_sections),
               "missing_sheep_menu_sections": missing_sheep,
               "missing_source_windows": missing_declared, "unpresented_templates": [" / ".join(key) for key in sorted(unpresented)], "interaction_fixture_windows": len(diagnostics), "observed_windows": len(observed_roles), "rendered_windows": len(roles),
               "known_windows_required": len(known), "known_windows_verified": len(known & roles),
               "missing_known_windows": missing_known,
               "alignment_verified_frames": alignment_frames, "alignment_errors": alignment_failures,
               "action_groups_checked": action_groups, "frames_with_action_groups": action_frames,
               "action_geometry_errors": action_failures, "body_style_errors": body_failures,
               "short_reading_frames_checked": reader_frames, "short_reading_spacing_errors": reader_failures,
               "short_reading_windows": [" / ".join(role) for role in sorted(reader_roles)],
               "missing_short_reading_windows": [" / ".join(role) for role in sorted(SHORT_READING_ROUTES - reader_roles)],
               "component_adoption": {kind: {game: sorted(windows) for game, windows in sorted(owners.items()) if windows}
                                      for kind, owners in component_roles.items()},
               "component_constructor_locations": component_sources(),
               "component_adoption_errors": component_failures, "missing_component_windows": adoption_gaps,
               "missing_layout_measurements": measurement_failures,
               "screenshots": sum(map(len, evidence.values())), "board_settings_required": required_sections,
               "board_settings_verified": required_sections - len(missing_board), "missing_board_settings": missing_board,
               "observed_without_frame": unrendered, "style_or_image_errors": sorted(set(problems))}
    (root / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    cards = ["<!doctype html><html lang='zh'><meta charset='utf-8'><title>弹窗画面核验</title>"
             "<style>body{font:16px system-ui;margin:24px;background:#fafaf7;color:#202b23}"
             "section{display:grid;grid-template-columns:repeat(auto-fill,minmax(215px,1fr));gap:16px}"
             "figure{margin:0;padding:12px;border:1px solid #d8ddd8;border-radius:12px;background:white}"
             "img{width:100%;height:310px;object-fit:contain}small{color:#506055}summary{cursor:pointer}</style>",
             f"<h1>弹窗画面核验</h1><p>记录 {len(observed_roles)} 类窗口，{len(roles)} 类有实帧，共 {summary['screenshots']} 张。"
             f"文字与按钮布局通过 {alignment_frames}/{summary['screenshots']} 帧，其中 {action_frames} 帧含 {action_groups} 组操作按钮。"
             f"四棋设置分组已核验 {summary['board_settings_verified']}/{required_sections}，源码标题已核验 {len(declared) - len(missing_declared)}/{len(declared)}。</p>"]
    layout_totals = " · ".join(f"{escape(kind)} {len(keys)}" for kind, keys in sorted(observed_layouts.items()))
    cards.append(f"<p>{layout_totals}。羊模式面板内的分组及尺寸已核验 {len(required_sheep & sheep_sections)}/{len(required_sheep)}。</p>")
    cards.append(f"<p>已测量 {reader_frames} 张纯文字阅读卡的标题与首行、末行与首个操作之间的实际留白。</p>")
    if reader_failures or summary["missing_short_reading_windows"]:
        cards.append("<details><summary>短正文留白异常</summary><ul>")
        cards.extend("<li>" + escape(row) + "</li>" for row in reader_failures)
        cards.extend("<li>缺少完整可见的测量：" + escape(row) + "</li>" for row in summary["missing_short_reading_windows"])
        cards.append("</ul></details>")
    for kind, title in (("actions", "公共操作组"), ("metrics", "公共成绩表")):
        owners = summary["component_adoption"][kind]
        cards.append(f"<details><summary>{title}已用于 {len(owners)} 款游戏的实帧窗口</summary><ul>")
        cards.extend("<li>" + escape(game + " · " + "、".join(windows)) + "</li>" for game, windows in owners.items())
        cards.append("</ul></details>")
    cards.append("<p>组件统计采自截图时最前窗口内已激活的控件。滚动面板的统计包含当前视口以外的行，分组在屏幕内的位置由对应实帧核对。</p>")
    for title, rows in (("源码声明缺少的窗口", missing_declared), ("基线缺少的窗口", missing_known), ("未采到实帧", unrendered), ("四棋缺少的实帧", missing_board), ("羊模式面板缺少的分组", missing_sheep), ("羊模式面板缺少的外点状态", missing_sheep_destinations), ("清册缺少实帧", missing_inventory), ("已出现但未登记的窗口", unlisted), ("窗口形态不符", layout_errors), ("样式或文件异常", problems), ("文字对齐异常", alignment_failures), ("操作按钮布局异常", action_failures), ("正文排版异常", body_failures), ("采证缺少布局字段", measurement_failures), ("公共组件使用异常", component_failures), ("公共组件缺少实帧", adoption_gaps)):
        if rows:
            cards.append(f"<details><summary>{title} · {len(rows)}</summary><ul>")
            cards.extend("<li>" + escape(row) + "</li>" for row in rows)
            cards.append("</ul></details>")
    cards.append(f"<details><summary>实测蒙层点按与关闭后状态 · {summary['backdrop_states_checked']} / {len(required_backdrops)}</summary><ul>")
    cards.extend("<li>" + escape(game + " / " + role + " → " + "、".join(sorted(destinations))) + "</li>"
                 for (game, role), destinations in sorted(backdrop_returns.items()))
    cards.append("</ul></details>")
    if missing_backdrops:
        cards.append("<details><summary>缺少逐窗点按后状态记录</summary><ul>")
        cards.extend("<li>" + escape(" / ".join(key)) + "</li>" for key in missing_backdrops)
        cards.append("</ul></details>")
    for (suite, game), entries in sorted(evidence.items()):
        cards.append(f"<h2>{escape(game)} <small>{escape(suite)}</small></h2><section>")
        for entry, path in entries:
            url = quote(path, safe="/")
            cards.append(f"<figure><a href='{url}'><img loading='lazy' src='{url}'></a>"
                         f"<figcaption>{escape(entry['window'] + (' · ' + entry['section'] if entry.get('section') else ''))}<br><small>{entry['width']} × {entry['height']} · "
                         f"{escape(observed_presentation(entry))}</small></figcaption></figure>")
        cards.append("</section>")
    (root / "index.html").write_text("\n".join(cards), encoding="utf-8")
    print(json.dumps({k: v for k, v in summary.items() if not isinstance(v, (list, dict)) or k == "presentation_role_counts"}, ensure_ascii=False))
    print("Open", root / "index.html")
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--require-complete", action="store_true", help="also require a real frame for every observed window and board setting")
    parser.add_argument("--require-backdrop-states", action="store_true",
                        help="require an actual scrim press/release and a verified destination for each dismissible role")
    args = parser.parse_args()
    result = review(args.directory.resolve())
    return bool((args.require_backdrop_states and (result["missing_backdrop_state_evidence"] or result["missing_sheep_backdrop_states"])) or
                result["unlisted_windows"] or result["alignment_errors"] or result["action_geometry_errors"] or
                result["body_style_errors"] or result["short_reading_spacing_errors"] or result["component_adoption_errors"] or result["missing_layout_measurements"] or result["presentation_errors"] or result["style_or_image_errors"] or
                result["missing_known_windows"] or (args.require_complete and
                (result["missing_board_settings"] or result["missing_sheep_menu_sections"] or result["missing_inventory_windows"] or result["missing_component_windows"] or result["missing_short_reading_windows"] or
                 result["observed_without_frame"] or result["missing_source_windows"])))


if __name__ == "__main__":
    raise SystemExit(main())
