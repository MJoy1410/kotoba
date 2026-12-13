"""Extract lesson 1: Japanese pages 12–24, or Kanji pages 1–5 with --kanji."""
import sys
import hashlib
import json
from pathlib import Path
from pypdf import PdfReader, PdfWriter

root = Path(__file__).resolve().parents[1]
kanji = "--kanji" in sys.argv
start, end = (1, 5) if kanji else (12, 24)
sources = list((root / "resource/JLPT-N5/reading").glob("EBOOK KANJI*.pdf" if kanji else "N5*.pdf"))
assert len(sources) == 1, "Expected exactly one N5 source book"
source = sources[0]
output = root / ("output/kanji-one-pdf" if kanji else "output/lesson-one-pdf")
output.mkdir(parents=True, exist_ok=True)
target = output / ("N5-kanji-bai-01-so-dem.pdf" if kanji else "N5-bai-01-ten-cua-ban-la-gi.pdf")
reader = PdfReader(source)
assert len(reader.pages) >= end and not reader.is_encrypted
writer = PdfWriter()
for page in range(start - 1, end):
    writer.add_page(reader.pages[page])
writer.add_metadata({"/Title": "N5 Kanji - Bai 1: So dem" if kanji else "N5 - Bai 1: Ten cua ban la gi?", "/Subject": f"Source physical pages {start}-{end}; extracted pages 1-{end-start+1}"})
with target.open("wb") as stream:
    writer.write(stream)
assert len(PdfReader(target).pages) == end-start+1
assert target.stat().st_size <= 50 * 1024 * 1024
def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()
report = {"source": source.relative_to(root).as_posix(), "sourceSha256": digest(source), "sourcePages": [start, end], "pdfPath": target.relative_to(root).as_posix(), "sha256": digest(target), "pageCount": end-start+1, "byteSize": target.stat().st_size}
(output / "prepared.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"sourcePages": [start, end], "extractedPages": end-start+1, "byteSize": report["byteSize"]}))
