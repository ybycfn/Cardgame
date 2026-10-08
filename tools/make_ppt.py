# -*- coding: utf-8 -*-
"""生成纯白简洁风开题答辩 PPT。

用法： python tools/make_ppt.py
输出： 开题答辩.pptx（工程根目录）
"""
import os

from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.oxml import parse_xml
from pptx.oxml.ns import nsdecls, qn
from pptx.util import Inches, Pt

FONT = "微软雅黑"

WHITE = RGBColor(0xFF, 0xFF, 0xFF)
TITLE = RGBColor(0x1A, 0x1A, 0x1A)
BODY = RGBColor(0x3A, 0x3A, 0x3A)
DIM = RGBColor(0x9A, 0x9A, 0x9A)
RULE = RGBColor(0xE2, 0xE2, 0xE2)

SLIDES = [
    ("选题背景与意义", [
        "定位：单机 PvE 肉鸽 + 卡牌构筑 + 随从养成",
        "赛道现状：肉鸽卡牌是独立游戏的高性价比赛道，但新作高度同质化",
        "痛点一：多数作品里随从是打出去就换掉的消耗品，玩家不产生情感投入",
        "痛点二：战场站位要么不存在，要么只是装饰，不构成真实决策",
        "核心切入：把「融合」做成养成与精简卡组合一的引擎，融合一次卡组净减一，产物永久入组",
        "项目意义：玩法层形成融合与站位的双重决策，情感层让随从成为养成对象，技术层做到配置驱动、逻辑与表现分离",
    ]),
    ("相关作品国内外现状", [
        "肉鸽卡牌构筑：杀戮尖塔、怪物列车、小丑牌，国内月圆之夜、弈仙牌",
        "空间站位战场：Artifact 三条线，符文之地传说攻防两排，Faeria 六边形地格",
        "随从合成与养成：邪恶铭刻的献祭与词条转印，炉石酒馆战棋的三连合成",
    ]),
    ("相关作品对比与创新点", [
        "杀戮尖塔：无站位，无融合",
        "怪物列车：多层站位，无融合",
        "邪恶铭刻：单线四格，献祭加单个词条转印，产物当回合消耗",
        "炉石酒馆战棋：自动战斗，三张同名合成金色，产物留场",
        "符文之地传说：攻防两排，无融合",
        "本项目：3 车道乘前后排，相邻随从融合，攻血相加、词条并集上限 3 条，产物永久入组、卡组净减一",
        "创新点：现有作品极少把空间站位、融合继承、随从养成三者合一，尤其缺少融合即精简卡组这一层",
    ]),
    ("设计方案 · 核心玩法", [
        "战场：双方各 3 车道乘前后排；部署即定位、不补位；前排优先；空车道直击英雄",
        "融合触发：选取两只正交相邻的我方随从",
        "融合产物属性：攻击与生命为双方相加",
        "融合产物词条：并集，上限 3 条，超出按稀有度从高到低保留",
        "融合产物费用：双方较高者加一",
        "融合产物去向：永久入组，卡组净减一，本局持续有效",
        "内容规模：10 张随从、5 张服务牌、8 个词条、3 种地形、58 张美术资产",
        "流程：战斗三场含一处二选一分支，然后营地，最后 BOSS；玩家固定先手，敌方带意图预告",
        "兜底机制：超过 12 回合进入决战期，双方英雄每回合末承受递增伤害",
    ]),
    ("设计方案 · 技术架构", [
        "引擎与形态：Unity 6、2D、单机 PvE、界面全代码构建",
        "逻辑层：Types、DB、Battle、Run",
        "表现层：BattleScreen、MapScreen、CampScreen、Overlays、CardView",
        "数据层：卡牌表、词条表、敌人波次表、地形表，配置驱动",
        "数值策略：粗档 1、2、3、5、8，规则优先于数字，便于平衡调整",
        "关键原则：逻辑与表现分离，改视觉不破坏玩法",
    ]),
    ("设计方案 · 分工", [
        "策划：规则设计、配置表、融合算法定义、验收标准",
        "程序：战斗核心、UI 与表现、地图与流程",
        "美术：58 张美术资产，AI 出图加统一风格前缀",
        "测试：验收线自测，跑通一局、自然发生 3 次以上融合、体验破阵",
    ]),
    ("进度安排", ["（待补充）"]),
    ("现场演示", ["（待补充）"]),
    ("结尾", [
        "小规模、高完成度，用融合把卡牌游戏做出养成感",
        "请各位老师批评指正",
    ]),
]


def set_run(run, size, color, bold=False):
    """统一字体：中文走 a:ea，西文走 a:latin，避免中文回退成宋体。"""
    f = run.font
    f.size = Pt(size)
    f.bold = bold
    f.color.rgb = color
    f.name = FONT
    rPr = run._r.get_or_add_rPr()
    for tag in ("a:ea", "a:cs"):
        el = rPr.find(qn(tag))
        if el is None:
            el = parse_xml('<%s %s typeface="%s"/>' % (tag, nsdecls("a"), FONT))
            rPr.append(el)
        else:
            el.set("typeface", FONT)


def add_textbox(slide, left, top, width, height):
    box = slide.shapes.add_textbox(Inches(left), Inches(top), Inches(width), Inches(height))
    tf = box.text_frame
    tf.word_wrap = True
    return tf


def add_title(slide, text):
    tf = add_textbox(slide, 0.9, 0.55, 11.6, 0.9)
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    p = tf.paragraphs[0]
    run = p.add_run()
    run.text = text
    set_run(run, 26, TITLE, bold=True)

    rule = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, Inches(0.9), Inches(1.48), Inches(11.6), Pt(1.2))
    rule.fill.solid()
    rule.fill.fore_color.rgb = RULE
    rule.line.fill.background()
    rule.shadow.inherit = False


def add_bullets(slide, items, dim=False):
    tf = add_textbox(slide, 0.9, 1.85, 11.6, 5.0)
    for i, text in enumerate(items):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.line_spacing = 1.35
        p.space_after = Pt(8)
        run = p.add_run()
        run.text = text
        set_run(run, 15, DIM if dim else BODY)
        if not dim:
            pPr = p._p.get_or_add_pPr()
            pPr.set("marL", "285750")
            pPr.set("indent", "-285750")
            pPr.append(parse_xml('<a:buFont %s typeface="Arial"/>' % nsdecls("a")))
            pPr.append(parse_xml('<a:buChar %s char="•"/>' % nsdecls("a")))


def add_cover(slide, title, subtitle):
    tf = add_textbox(slide, 1.2, 2.35, 10.93, 1.2)
    p = tf.paragraphs[0]
    p.alignment = PP_ALIGN.CENTER
    run = p.add_run()
    run.text = title
    set_run(run, 34, TITLE, bold=True)

    line = slide.shapes.add_shape(MSO_SHAPE.RECTANGLE, Inches(5.87), Inches(3.72), Inches(1.6), Pt(1.5))
    line.fill.solid()
    line.fill.fore_color.rgb = RULE
    line.line.fill.background()
    line.shadow.inherit = False

    tf2 = add_textbox(slide, 1.2, 3.95, 10.93, 1.6)
    for i, text in enumerate(subtitle):
        p2 = tf2.paragraphs[0] if i == 0 else tf2.add_paragraph()
        p2.alignment = PP_ALIGN.CENTER
        p2.space_after = Pt(6)
        run2 = p2.add_run()
        run2.text = text
        set_run(run2, 16, DIM)


def build(path):
    prs = Presentation()
    prs.slide_width = Inches(13.333)
    prs.slide_height = Inches(7.5)
    blank = prs.slide_layouts[6]

    # 封面
    cover = prs.slides.add_slide(blank)
    cover.background.fill.solid()
    cover.background.fill.fore_color.rgb = WHITE
    add_cover(cover, "卡牌肉鸽 Demo", [
        "以「融合」为核心的随从养成卡牌游戏",
        "开题答辩",
        "汇报人 / 学号 / 专业 / 指导教师 / 日期",
    ])

    # 内容页
    for title, items in SLIDES:
        slide = prs.slides.add_slide(blank)
        slide.background.fill.solid()
        slide.background.fill.fore_color.rgb = WHITE
        add_title(slide, title)
        add_bullets(slide, items, dim=(items == ["（待补充）"]))

    prs.save(path)
    print("saved:", path, "slides:", len(prs.slides._sldIdLst))


if __name__ == "__main__":
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    build(os.path.join(root, "开题答辩.pptx"))
