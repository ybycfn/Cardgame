# -*- coding: utf-8 -*-
"""打开生成的 pptx 做一次完整性 + 结构自检。"""
import os
import zipfile

from pptx import Presentation
from lxml import etree

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
path = os.path.join(root, "开题答辩.pptx")

prs = Presentation(path)
print("pages:", len(prs.slides._sldIdLst))
print("size:", prs.slide_width, "x", prs.slide_height)

for i, slide in enumerate(prs.slides, 1):
    texts = []
    for shape in slide.shapes:
        if shape.has_text_frame and shape.text_frame.text.strip():
            texts.append(shape.text_frame.text.strip().replace("\n", " | "))
    print("%2d  %s" % (i, "  ||  ".join(texts))[:200])

print("--- zip entries ---")
with zipfile.ZipFile(path) as z:
    bad = z.testzip()
    print("testzip:", "OK" if bad is None else bad)
    print("entries:", len(z.namelist()))
    xml = z.read("ppt/slides/slide4.xml")
etree.fromstring(xml)
print("slide4 xml well-formed: OK")
print("--- slide4 first paragraph pPr ---")
ns = {
    "a": "http://schemas.openxmlformats.org/drawingml/2006/main",
    "p": "http://schemas.openxmlformats.org/presentationml/2006/main",
}
tree = etree.fromstring(xml)
paras = tree.findall(".//p:sp/p:txBody/a:p", ns)
print("paragraphs on slide4:", len(paras))
for i, p in enumerate(paras):
    pPr = p.find("a:pPr", ns)
    rPr = p.find("a:r/a:rPr", ns)
    txt = "".join(t.text or "" for t in p.findall(".//a:t", ns))[:14]
    print("%d [%s] pPr=%s rPr=%s" % (
        i, txt,
        [etree.QName(c).localname for c in pPr] if pPr is not None else None,
        [etree.QName(c).localname for c in rPr] if rPr is not None else None,
    ))
