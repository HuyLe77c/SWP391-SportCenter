"""Read-only DOCX extraction with stable source locators for the specification audit."""
from pathlib import Path
from zipfile import ZipFile
from collections import Counter
import hashlib
import json
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path(r'C:\Users\cubin\Downloads\Sports_Center_Management_Spec_v1.1_No_Refund.docx')
OUT = ROOT / 'reports/spec-audit/source'
NS = {'w': 'http://schemas.openxmlformats.org/wordprocessingml/2006/main',
      'm': 'http://schemas.openxmlformats.org/officeDocument/2006/math',
      'a': 'http://schemas.openxmlformats.org/drawingml/2006/main',
      'r': 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'}

def txt(el):
    return ''.join(n.text or '' for n in el.iter()
                   if n.tag in {f'{{{NS["w"]}}}t', f'{{{NS["m"]}}}t'}).strip()

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    blocks, chapter, section = [], 0, 'front-matter'
    with ZipFile(SOURCE) as z:
        doc = ET.fromstring(z.read('word/document.xml'))
        rels = ET.fromstring(z.read('word/_rels/document.xml.rels'))
        targets = {r.attrib['Id']: r.attrib['Target'] for r in rels}
        body = doc.find('w:body', NS)
        for child_index, el in enumerate(body, 1):
            kind = el.tag.rsplit('}', 1)[-1]
            if kind not in {'p', 'tbl'}:
                continue
            if kind == 'p':
                content = txt(el)
                style_el = el.find('w:pPr/w:pStyle', NS)
                style = style_el.get(f'{{{NS["w"]}}}val', '') if style_el is not None else ''
                heading_text = re.sub(r'^[\ue000-\uf8ff\s]+', '', content)
                match = re.match(r'^CHƯƠNG (\d+)\.', heading_text)
                if match:
                    chapter, section = int(match[1]), match[1]
                elif style.lower().startswith('heading'):
                    match = re.match(r'^(\d+(?:\.\d+)+)\.', heading_text)
                    if match:
                        section = match[1]
                        chapter = int(section.split('.')[0])
                images = [targets[n.get(f'{{{NS["r"]}}}embed')] for n in el.findall('.//a:blip', NS)
                          if n.get(f'{{{NS["r"]}}}embed') in targets]
                if content or images:
                    blocks.append(dict(id=f'S{len(blocks)+1:05}', chapter=chapter, section=section,
                                       kind='heading' if style.lower().startswith(('heading', 'title')) else 'paragraph',
                                       location=f'word/document.xml/body[{child_index}]', text=content, images=images))
            else:
                for row_index, row in enumerate(el.findall('w:tr', NS), 1):
                    cells = [txt(c) for c in row.findall('w:tc', NS)]
                    blocks.append(dict(id=f'S{len(blocks)+1:05}', chapter=chapter, section=section,
                                       kind='table_row', location=f'word/document.xml/body[{child_index}]/row[{row_index}]',
                                       text=' | '.join(cells), cells=cells, images=[]))
        for name in z.namelist():
            if re.match(r'word/(footnotes|endnotes|comments|header\d*|footer\d*)\.xml$', name):
                for index, para in enumerate(ET.fromstring(z.read(name)).findall('.//w:p', NS), 1):
                    if txt(para):
                        blocks.append(dict(id=f'S{len(blocks)+1:05}', chapter=0, section='auxiliary', kind='paragraph',
                                           location=f'{name}/p[{index}]', text=txt(para), images=[]))
            if name.startswith('word/media/'):
                images_dir = OUT / 'images'
                images_dir.mkdir(exist_ok=True)
                (images_dir/Path(name).name).write_bytes(z.read(name))
        manifest = dict(source=str(SOURCE), sha256=hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
                        blockCount=len(blocks), byChapter=dict(Counter(b['chapter'] for b in blocks)),
                        tables=len(body.findall('w:tbl', NS)), images=len(list((OUT/'images').glob('*'))),
                        trackedInsertions=len(doc.findall('.//w:ins', NS)), trackedDeletions=len(doc.findall('.//w:del', NS)))
    (OUT/'blocks.json').write_text(json.dumps(blocks, ensure_ascii=False, indent=2), encoding='utf-8')
    (OUT/'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
    for ch in sorted({b['chapter'] for b in blocks}):
        (OUT/f'chapter-{ch:02}.txt').write_text('\n'.join(f'{b["id"]} [§{b["section"]}; {b["kind"]}] {b["text"]}'
            + (f' [IMAGES: {b["images"]}]' if b['images'] else '') for b in blocks if b['chapter']==ch), encoding='utf-8')
    print(json.dumps(manifest, ensure_ascii=False))

if __name__ == '__main__':
    main()
