#!/usr/bin/env python3
"""Exercise the dialog report rules, including the mixed menu regression."""
import runpy
import json
import tempfile
import unittest
from pathlib import Path

from PIL import Image

report = runpy.run_path(str(Path(__file__).with_name("dialog-audit-report.py")))
check = report["alignment_issues"]


def label(role, text, left=20, alignment="MiddleLeft", top=0, width=320, **overrides):
    return dict(dict(role=role, text=text, left=left, alignment=alignment, top=top, width=width,
                     compact=False, controlLeft=10, controlWidth=340, direct=role in ("heading", "label", "section"),
                     reading=False), **overrides)


def command(caption, x, y, w, role="control", **overrides):
    return label(role, caption, x, "MiddleCenter", y, w, **dict(dict(
        controlId=caption, group=1, controlLeft=x, controlTop=y, controlWidth=w, controlHeight=40),
        **overrides))


def actions(*items, kind="dialog"):
    return report["action_issues"](dict(presentation=kind, alignmentLabels=items))[0]


class AlignmentChecks(unittest.TestCase):
    def test_central_confirmation_uses_rendered_lines_for_reading_alignment(self):
        title = label("heading", "开始新的一局？", 59, "MiddleCenter")
        body = label("label", "当前这一局将结束，最佳纪录和生词本会保留。", 24, "MiddleCenter", lines=2)
        def issues(heading, *labels):
            return check(dict(presentation="dialog", overlay="Dialog overlay", game="Idiom",
                              window="开始新的一局？", alignmentLabels=[heading, *labels]))
        self.assertTrue(issues(title, body))
        left_title = dict(title, alignment="MiddleLeft")
        left_body = dict(body, alignment="MiddleLeft")
        self.assertTrue(issues(left_title, left_body))
        self.assertFalse(issues(dict(left_title, left=24), left_body))
        self.assertFalse(issues(title, dict(body, lines=1)))
        self.assertFalse(issues(title, dict(body, text="1234\n5678")))
        self.assertFalse(issues(title, dict(body, sharedMetric=True)))
        self.assertFalse(issues(title, dict(body, role="control")))

    def test_component_credit_requires_rendered_owners_and_fails_manual_peers(self):
        a = command("继续游戏", 20, 20, 320, sharedAction=True)
        b = command("返回", 20, 70, 320, sharedAction=True)
        entry = dict(presentation="dialog", alignmentLabels=[a, b])
        role = ("AircraftFire", "游戏暂停")
        adoption = report["component_adoption"]
        def check(a, b):
            return adoption(role, entry, [[[a], [b]]])
        self.assertEqual((True, False, []), check(a, b))
        manual = dict(b, sharedAction=False)
        self.assertTrue(check(a, manual)[2])
        self.assertTrue(check(dict(a, sharedAction=False), manual)[2])
        # Valid geometry alone does not prove adoption. A separate selector and footer can coexist.
        selector = [dict(a, text=t) for t in ("后", "车", "象", "马")]
        self.assertEqual((True, False, []), adoption(("Chess", "选择升变棋子"), entry, [[selector, [manual]]]))
        name = dict(metricPart="name", sharedMetric=True)
        value = dict(metricPart="value", sharedMetric=True)
        self.assertEqual((True, True, []), adoption(("AircraftFire", "历史成绩"),
                         dict(entry, alignmentLabels=[name, value]), [[[a]]]))
        self.assertTrue(adoption(("AircraftFire", "历史成绩"), dict(entry, alignmentLabels=[name, dict(value, sharedMetric=False)]), [[[a]]])[2])
        split = [dict(name, parentId=1), dict(value, parentId=2)]
        for partial in ([name], [value], [name, value, value], split):
            self.assertTrue(adoption(("AircraftFire", "历史成绩"), dict(entry, alignmentLabels=partial), [[[a]]])[2])
        code = '// new DialogActionGroup(x)\nconst string s = "new DialogActionGroup(x)";\nvar t = new DialogMetricTable(panel);'
        self.assertEqual(["DialogMetricTable"], [match[1] for match in report["COMPONENT_SOURCE"].finditer(code) if match[1]])

    def test_buttons_have_independent_hit_areas(self):
        a = command("取消", 20, 100, 160)
        self.assertTrue(any("覆盖" in text for text in actions(a, command("确定", 170, 100, 160))))
        self.assertTrue(any("覆盖" in text for text in actions(a, command("确定", 20, 132, 160))))
        self.assertFalse(actions(a, command("确定", 185, 100, 160)))
        self.assertFalse(actions(a, command("确定", 20, 145, 160)))

    def test_archive_and_incomplete_measurements_cannot_pass_the_current_gate(self):
        valid = dict(parentId=1, familyId=2, font="Regular", fontStyle="Normal", ink="334455FF", renderedFontSize=16,
                     height=40, controlTop=90, controlHeight=40, horizontalScroll=False, actionGroupId=0,
                     glyphTop=4, glyphBottom=16, glyphMeasured=True, viewportTop=0, viewportHeight=40,
                     plainReadingViewport=False, readingOverflows=False, readingArt=False)
        check_capture = report["current_layout"]
        self.assertTrue(check_capture(dict(layoutAuditVersion=4, alignmentLabels=[valid])))
        self.assertFalse(check_capture(dict(layoutAuditVersion=3, alignmentLabels=[valid])))
        self.assertFalse(check_capture(dict(alignmentLabels=[valid])))
        self.assertFalse(check_capture(dict(layoutAuditVersion=4, alignmentLabels=[])))
        self.assertFalse(check_capture(dict(layoutAuditVersion=4, alignmentLabels=[valid, {"height": 40}])))
        self.assertFalse(check_capture(dict(layoutAuditVersion=4, alignmentLabels=[dict(valid, sharedAction=True)])))

    def test_short_reader_measures_drawn_lines_and_skips_other_layouts(self):
        title = label("heading", "切换关卡？", parentId=7, glyphTop=10, glyphBottom=24, glyphMeasured=True)
        body = label("label", "确认后将切换关卡。", direct=False, familyId=7, plainReadingViewport=True, reading=True,
                     glyphMeasured=True, glyphTop=48, glyphBottom=75, viewportTop=42, viewportHeight=44, renderedFontSize=14)
        action = command("取消", 20, 93, 320, group=7)
        def check(content, button=action, extra=(), kind="dialog"):
            return report["reading_spacing"](dict(presentation=kind, alignmentLabels=[title, content, button, *extra]))
        self.assertEqual((True, []), check(body))
        # The authored rectangle can be unchanged while short text is centered in a tall viewport.
        padded = dict(body, glyphTop=90, glyphBottom=117, viewportHeight=120)
        selected, issues = check(padded, dict(action, controlTop=166))
        self.assertTrue(selected)
        self.assertEqual(2, len(issues))
        self.assertTrue(check(body, dict(action, controlTop=125))[1])
        self.assertTrue(check(body, dict(action, controlTop=66))[1])
        self.assertTrue(check(dict(body, glyphBottom=92))[1])
        self.assertTrue(check(dict(body, glyphMeasured=False))[1])
        for changes in ({"readingOverflows": True}, {"readingArt": True}, {"familyId": 9}, {"plainReadingViewport": False}):
            self.assertEqual((False, []), check(dict(padded, **changes)))
        self.assertEqual((False, []), check(padded, extra=[label("section", "另一段")]))
        self.assertEqual(check(padded), check(padded, kind="sheet"))

    def test_shared_stack_actual_gaps_and_font_sizes(self):
        def member(text, y, owner=1, size=16):
            return command(text, 20, y, 320, sharedAction=True, actionGroupId=owner, renderedFontSize=size)
        a, b, c = member("继续", 100), member("重开", 150), member("退出", 200)
        self.assertEqual([], actions(a, b, c))
        self.assertTrue(any("字重" in err for err in actions(a, dict(b, fontStyle="Bold"), c)))
        self.assertTrue(any("纵向间距" in error for error in actions(a, member("重开", 154), c)))
        self.assertTrue(any("实际字号" in error for error in actions(a, member("重开", 150, size=13), c)))
        self.assertEqual([], actions(a, b, member("完成", 230, owner=2, size=13)))
        self.assertEqual([], actions(a, b, dict(member("返回", 150), controlId="重开"), c))

    def test_aircraft_result_and_pause_regressions(self):
        old = [command("继续挑战", 53.25, 100, 253.5), command("再来一局", 84.95, 150, 190.1),
               command("返回菜单", 84.95, 200, 190.1)]
        self.assertTrue(any("边线" in issue for issue in actions(*old)))
        resume = command("继续飞行", 20, 80, 320)
        restart = command("重开选项", 20, 130, 320, role="disclosure")
        restart["alignment"] = "MiddleLeft"
        end = command("返回菜单", 20, 180, 320)
        for kind in ("dialog", "sheet"):
            self.assertTrue(any("重开选项" in issue for issue in actions(resume, restart, end, kind=kind)))
            self.assertEqual([], actions(resume, command("重开选项", 20, 130, 320), end, kind=kind))
        restart = command("重开选项", 20, 130, 320)
        restart["left"] += 9
        self.assertTrue(actions(resume, restart, end))
        self.assertTrue(actions(resume, dict(restart, left=20, height=20, top=130), end))
        self.assertTrue(actions(resume, dict(restart, left=20, controlHeight=33), end))

    def test_error_retry_pair_and_full_row_over_split_row(self):
        back = command("返回大厅", 20, 100, 96)
        retry = command("重试", 124, 100, 216)
        self.assertTrue(any("同排" in issue for issue in actions(back, retry)))
        # A different text inset must not move two actual controls into different rows.
        retry["top"] += 6
        self.assertTrue(any("同排" in issue for issue in actions(back, retry)))
        top = command("继续", 20, 50, 320)
        self.assertEqual([], actions(top, command("重试", 20, 105, 156), command("返回", 184, 105, 156)))
        self.assertTrue(actions(top, command("重试", 22, 105, 150), command("返回", 182, 105, 150)))
        self.assertTrue(actions(command("上一个", 20, 105, 80), command("重试", 108, 105, 80),
                                command("下一个", 215, 105, 80)))
        self.assertTrue(actions(back, dict(retry, controlHeight=30)))

    def test_directory_form_and_inline_accessory_do_not_resize_the_footer(self):
        chapter = command("第一章", 10, 50, 340, role="disclosure")
        chapter["alignment"] = "MiddleLeft"
        next_chapter = dict(chapter, controlId="第二章", text="第二章", top=100, controlTop=100)
        field = command("声音", 10, 150, 165, role="switch")
        field["alignment"] = "MiddleLeft"
        footer = command("关闭", 35, 220, 290)
        self.assertEqual([], actions(chapter, next_chapter, field, footer, kind="sheet"))
        term = command("意气风发", 10, 70, 245)
        term["alignment"] = "MiddleLeft"
        pinyin = dict(term, text="yì qì fēng fā", top=92)
        self.assertEqual([], actions(term, pinyin, command("释义", 255, 70, 75), footer))

    def test_record_table_spaces_style_and_column_alignment(self):
        check_table = report["statistic_issues"]
        self.assertTrue(check_table([label("label", "经典模式    999\n闯关模式    800")]))
        self.assertEqual([], check_table([label("label", "本局得到 999 分，历史最高分为 1000 分。")]))

        def metric(row_id, part, text):
            value = part == "value"
            return label("label", text, left=180 if value else 20, width=160,
                         alignment="MiddleRight" if value else "MiddleLeft", metricPart=part,
                         familyId=1, parentId=row_id, font="Regular", fontStyle="Normal",
                         ink="334455FF", renderedFontSize=16, top=row_id * 32)
        table = [metric(1, "name", "经典模式"), metric(1, "value", "999"),
                 metric(2, "name", "闯关模式"), metric(2, "value", "888")]
        self.assertEqual([], check_table(table))
        for change in ({"fontStyle": "Bold"}, {"renderedFontSize": 20}, {"ink": "FF00AAFF"}, {"font": "Other"}):
            self.assertTrue(check_table([table[0], dict(table[1], **change), *table[2:]]), change)
            self.assertTrue(check_table([table[0], table[1], dict(table[2], **change), dict(table[3], **change)]), change)
        self.assertTrue(check_table([*table[:2], dict(table[2], left=80), table[3]]))
        self.assertTrue(check_table([*table[:3], dict(table[3], width=135)]))

    def test_direct_metric_table_uses_both_heading_edges(self):
        title = label("heading", "已暂停", 24.2, width=311.6, parentId=3)
        def row(row_id, x1, x2, y, parent=3):
            common = dict(sharedMetric=True, parentId=row_id, familyId=parent, direct=False, height=20)
            return [label("label", "本局得分", x1, top=y, width=50, metricPart="name", **common),
                    label("label", "100", x1 + 60, "MiddleRight", top=y, width=x2 - x1 - 60, metricPart="value", **common)]
        def check(heading, *rows):
            return report["metric_panel_edges"](heading, [item for pair in rows for item in pair])
        self.assertEqual([], check(title, row(5, 24.2, 335.8, 50)))
        self.assertEqual(2, len(check(title, row(5, 19.3, 340.7, 50))))
        self.assertIn("左边线", check(title, row(5, 19.3, 335.8, 50))[0])
        self.assertIn("右边线", check(title, row(5, 24.2, 340.7, 50))[0])
        stacked = row(5, 24.2, 335.8, 50)
        stacked[1]["top"] = 76
        self.assertEqual([], check(title, stacked))
        self.assertEqual([], check(dict(title, alignment="MiddleCenter"), row(5, 30, 300, 50)))
        self.assertEqual([], check(title, row(5, 30, 300, 50, parent=4)))
        pair = [row(5, 30, 165, 50), row(6, 181, 320, 50), row(7, 181, 320, 78)]
        self.assertEqual([], check(title, *pair))
        self.assertEqual(2, len(check(title, *pair, row(8, 19.3, 340.7, 125))))

    def test_peer_reading_paragraphs_preserve_type_and_hierarchy(self):
        body = label("label", "按下棋子，然后点选落点。", reading=True, parentId=2, top=50,
                     font="Regular", fontStyle="Normal", renderedFontSize=16, ink="334455FF")
        second = dict(body, text="再次点选落点即可确认着法。", top=100)
        heading = dict(body, role="section", text="操作步骤", top=0, fontStyle="Bold", renderedFontSize=23)
        check_body = report["statistic_issues"]
        self.assertEqual([], check_body([heading, body, second]))
        smaller = dict(second, renderedFontSize=12)
        self.assertTrue(check_body([heading, body, smaller]))
        self.assertEqual([], check_body([body, dict(heading, top=88), smaller]))

    def test_conditional_dialog_heading_requires_both_real_states(self):
        matcher = report["CONDITIONAL_CALLS"]
        heading = 'OpenDialog(free ? "重新开始" : "重玩本关？", free ? 304 : 250)'
        self.assertEqual(("重新开始", "重玩本关？"), matcher.search(heading).groups())
        self.assertIsNone(matcher.search('ShowDialog("提示", message, retry ? "重试" : "关闭", action)'))

    def test_generic_production_titles_are_not_discarded_as_interaction_fixtures(self):
        item = dict(suite="minigame-ui", game="Fixture canvas", overlay="Dialog overlay", window="确认操作？")
        self.assertTrue(report["interaction_fixture"](item))
        self.assertFalse(report["interaction_fixture"](dict(item, game="Sudoku")))
        self.assertFalse(report["interaction_fixture"](dict(item, overlay="New unregistered overlay")))

    def test_documented_presentations_match_observed_scope(self):
        inventory = report["presentation_inventory"]()
        baseline = json.loads(report["BASELINE"].read_text(encoding="utf-8"))
        self.assertEqual(set(inventory), {(game, title) for game, titles in baseline.items() for title in titles})

        def issues(game, title, overlay, kind, alpha=.4):
            return report["presentation_issue"](
                dict(game=game, window=title, overlay=overlay, presentation=kind, scrimAlpha=alpha), inventory)
        for game in ("Army", "Chess", "Checkers", "Xiangqi"):
            self.assertTrue(issues(game, "教程目录", "Board modal backdrop", "dialog"))
            self.assertFalse(issues(game, "教程目录", "Board modal backdrop", "sheet"))
            self.assertFalse(issues(game, "对局已暂停", "Paused chessboard", "dialog"))
        self.assertTrue(issues("Sheep", "旸了个旸 · 选择模式", "Dialog overlay", "dialog"))
        self.assertFalse(issues("Sheep", "旸了个旸 · 设置", "Dialog overlay", "sheet"))
        self.assertTrue(issues("FlappyBird", "设置", "Dialog overlay", "dialog"))
        self.assertTrue(issues("Feihualing", "原诗", "Feihualing full poem", "dialog"))
        self.assertFalse(issues("Feihualing", "原诗", "Dialog overlay", "sheet"))
        self.assertTrue(issues("Feihualing", "原诗", "Dialog overlay", "dialog"))
        self.assertTrue(issues("Host", "退出应用？", "Unknown scope", "dialog"))
        self.assertTrue(issues("Host", "新增入口", "Dialog overlay", "dialog"))
        self.assertTrue(issues("Sudoku", "已暂停", "Sudoku dialog overlay", "dialog", alpha=1))
        self.assertFalse(issues("Sudoku", "已暂停", "Sudoku dialog overlay", "sheet", alpha=1))
        self.assertTrue(issues("Sudoku", "已暂停", "Sudoku dialog overlay", "sheet", alpha=.4))
        for title in ("历史成绩", "飞机大战 · 玩法说明", "游戏结束", "游戏暂停"):
            self.assertTrue(issues("AircraftFire", title, "Aircraft Help overlay", "dialog"))
            self.assertFalse(issues("AircraftFire", title, "Aircraft Help overlay", "sheet"))
        # A reading route remains invalid even if the inventory itself is changed to permit the wrong form.
        key = ("AircraftFire", "历史成绩")
        self.assertTrue(report["presentation_issue"](dict(game=key[0], window=key[1], overlay="Aircraft Records overlay",
            presentation="dialog", scrimAlpha=.4), {key: "中央卡"}))
        self.assertFalse(issues("Chess", "选择升变棋子", "Board modal backdrop", "dialog"))
        self.assertTrue(issues("Sudoku", "已暂停", "Sudoku dialog overlay", "dialog", alpha=.4))

    def check_card(self, *labels, sheet=False):
        return check({"presentation": "sheet" if sheet else "dialog", "alignmentLabels": labels})

    def test_board_source_title_accepts_optional_layout_arguments(self):
        calls = report["SOURCE_CALLS"]
        source = ('DialogTitle(sheet, width, "玩法说明");\n'
                  'DialogTitle(sheet, width, "教程目录", margin + DialogUi.DisclosureInset(listWidth, labelSize));')
        self.assertEqual(["玩法说明", "教程目录"], [match.group(2) for match in calls.finditer(source)])

    def test_centered_option_among_navigation_rows_fails(self):
        rows = [label("heading", "模式"), label("disclosure", "挑战", top=54),
                label("control", "热身", alignment="MiddleCenter", top=112),
                label("disclosure", "玩法设置", top=174), label("control", "返回", alignment="MiddleCenter", top=235)]
        self.assertTrue(any("热身" in error for error in self.check_card(*rows)))
        rows[2]["role"] = "disclosure"
        rows[2]["alignment"] = "MiddleLeft"
        self.assertEqual([], self.check_card(*rows))
        for row in rows[1:4]:
            row["group"] = 91
        rows[-1].update(group=92, top=125)
        self.assertEqual([], self.check_card(*rows))

    def test_heading_and_reading_paragraphs_measure_the_same_column(self):
        title = label("heading", "玩法", alignment="MiddleCenter")
        body = label("label", "局面的操作说明。", reading=True, direct=False)
        self.assertTrue(self.check_card(title, body))
        title["alignment"] = "UpperLeft"
        title["left"] += 6
        self.assertTrue(self.check_card(title, body))
        title["left"] = body["left"]
        self.assertEqual([], self.check_card(title, body))
        body["alignment"] = "UpperCenter"
        self.assertTrue(self.check_card(title, body))

    def test_all_centered_numbered_directory_fails_even_with_no_disclosures(self):
        title = label("heading", "教程目录")
        items = [label("control", f"{i}. 课程", alignment="MiddleCenter", top=i*48) for i in range(1, 4)]
        footer = label("control", "返回", alignment="MiddleCenter", top=250)
        self.assertEqual(3, len(self.check_card(title, *items, footer)))
        for item in items:
            item["alignment"] = "MiddleLeft"
        self.assertEqual([], self.check_card(title, *items, footer))

    def test_custom_navigation_caption_and_description_are_checked_together(self):
        title = label("heading", "展示方式")
        row = label("control", "双列卡片", top=62, control="layout")
        description = label("control", "图标与名称同行", alignment="MiddleCenter", top=87, control="layout")
        self.assertTrue(self.check_card(title, row, description))
        description["alignment"] = "MiddleLeft"
        self.assertEqual([], self.check_card(title, row, description))

    def test_sheet_field_and_section_alignment(self):
        rows = [label("heading", "设置"), label("section", "难度"), label("section", "显示", left=14),
                label("switch", "显示坐标"), label("switch", "显示棋子", left=30)]
        self.assertEqual(2, len(self.check_card(*rows, sheet=True)))
        rows[2]["left"] = 20
        rows[4]["left"] = 20
        self.assertEqual([], self.check_card(*rows, sheet=True))

    def test_nested_reading_cards_and_numbered_instructions_keep_their_own_columns(self):
        title = label("heading", "操作")
        first = label("label", "第一句。", left=40, card="child", reading=True, direct=False)
        second = label("label", "第二句。", left=40, card="child", reading=True, direct=False)
        self.assertEqual([], self.check_card(title, first, second))
        second["left"] += 8
        self.assertTrue(self.check_card(title, first, second))
        numbered = [label("label", str(i), width=20, top=i*60, alignment="MiddleCenter") for i in (1, 2)]
        instructions = [label("label", "轻点屏幕。", width=260, left=52, top=i*60) for i in (1, 2)]
        self.assertEqual([], self.check_card(title, *numbered, *instructions))
        instructions[1]["left"] += 5
        self.assertTrue(self.check_card(title, *numbered, *instructions))

    def test_numeric_choice_and_footer_keep_their_own_alignment(self):
        rows = [label("heading", "设置"), label("section", "难度"),
                label("control", "困难", width=60, alignment="MiddleCenter", compact=True),
                label("label", "3", width=42, alignment="MiddleCenter"),
                label("control", "完成", alignment="MiddleCenter")]
        self.assertEqual([], self.check_card(*rows, sheet=True))
        self.assertEqual([], self.check_card(label("heading", "退出应用？", alignment="MiddleCenter"),
                                           label("control", "取消", alignment="MiddleCenter")))
        self.assertEqual([], self.check_card(label("heading", "成绩", alignment="MiddleCenter"),
                                           label("label", "100%\n480 / 480 可行走格\n\n得分 4760    果实 476\n用时 02:00\n\n标准 · 四边相通", alignment="MiddleCenter")))
        self.assertTrue(self.check_card())

    def test_different_headings_cannot_claim_one_rendered_image(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            image = Image.new("RGB", (3, 3))
            image.putpixel((1, 1), (18, 30, 48))
            original, duplicate = root / "original.png", root / "duplicate.png"
            image.save(original, compress_level=0)
            image.save(duplicate, compress_level=9)
            owners = {}
            entry = dict(width=3, height=3, window="玩法")
            self.assertEqual([], report["image_issues"](original, entry, root, owners))
            self.assertEqual([], report["image_issues"](duplicate, entry, root, owners))
            self.assertTrue(report["image_issues"](duplicate, dict(entry, window="暂停"), root, owners))
            image.putpixel((2, 1), (0, 34, 0))
            image.save(duplicate)
            self.assertEqual([], report["image_issues"](duplicate, dict(entry, window="暂停"), root, owners))


if __name__ == "__main__":
    unittest.main()
