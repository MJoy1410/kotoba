import { readFile, writeFile } from 'node:fs/promises'
import { createHash } from 'node:crypto'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { existsSync } from 'node:fs'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const relativeSource = 'resource/knowledge/JLPT-N5/lessons/lesson-01.md'
const source = await readFile(path.join(root, relativeSource), 'utf8')
const lines = source.split(/\r?\n/)
const vocabulary = []
let category = ''
for (let at = 0; at < lines.length; at++) {
  const line = lines[at]
  if (line.startsWith('## 4.')) break
  if (line.startsWith('### 3.')) category = line.replace(/^### 3\.\d+\. /, '')
  if (!/^\|\s*\d+\s*\|/.test(line)) continue
  const [, , surface, reading, meaningVi] = line.split('|').map(s => s.trim())
  const partOfSpeech = surface.startsWith('～') ? 'Hậu tố' : ['私', 'あなた', 'あの人', 'あの方', '彼', '彼女', 'だれ', 'どなた'].includes(surface) ? 'Đại từ' : 'Danh từ'
  vocabulary.push({ key: `n5-l01-v-${vocabulary.length + 1}`, surface, reading, meaningVi, partOfSpeech, jlptLevel: 'N5', category, sourceLine: at + 1, examples: [] })
}
if (vocabulary.length !== 47) throw new Error('Expected exactly 47 source vocabulary rows; inspect Markdown before adapting the converter.')
const token = (text, reading = null, surface = null) => ({ text, reading, vocabularyKey: surface ? vocabulary.find(v => v.surface === surface)?.key : null })
const examples = [
  { sentenceJa: '私は会社員です。', reading: 'わたしはかいしゃいんです。', translationVi: 'Tôi là nhân viên công ty.', segments: [token('私', 'わたし', '私'), token('は'), token('会社員', 'かいしゃいん', '会社員'), token('です。')] },
  { sentenceJa: 'あの人はベトナムの歌手です。', reading: 'あのひとはベトナムのかしゅです。', translationVi: 'Người kia là ca sĩ của Việt Nam.', segments: [token('あの人', 'あのひと', 'あの人'), token('は'), token('ベトナム', null, 'ベトナム'), token('の'), token('歌手', 'かしゅ', '歌手'), token('です。')] },
  { sentenceJa: '私は教師じゃありません。会社員です。', reading: 'わたしはきょうしじゃありません。かいしゃいんです。', translationVi: 'Tôi không phải là giáo viên. Tôi là nhân viên công ty.', segments: [token('私', 'わたし', '私'), token('は'), token('教師', 'きょうし', '教師'), token('じゃありません。'), token('会社員', 'かいしゃいん', '会社員'), token('です。')] },
  { sentenceJa: 'あの人はだれですか。', reading: 'あのひとはだれですか。', translationVi: 'Người kia là ai vậy?', segments: [token('あの人', 'あのひと', 'あの人'), token('は'), token('だれ', null, 'だれ'), token('ですか。')] },
  { sentenceJa: '新一くんは学生です。ランさんも学生です。', reading: 'しんいちくんはがくせいです。ランさんもがくせいです。', translationVi: 'Bạn Shinichi là học sinh. Bạn Ran cũng là học sinh.', segments: [token('新一', 'しんいち'), token('くんは'), token('学生', 'がくせい', '学生'), token('です。ランさんも'), token('学生', 'がくせい', '学生'), token('です。')] },
]
for (const example of examples) {
  if (!source.includes(example.sentenceJa) || !source.includes(example.translationVi) || example.segments.map(s => s.text).join('') !== example.sentenceJa) throw new Error('Source example or translation changed; review manually.')
  for (const entry of vocabulary) if (example.segments.some(s => s.vocabularyKey === entry.key)) entry.examples.push({ ...example, sortOrder: entry.examples.length })
}
const grammar = [
  ['N1 は N2 です。 — N1 là N2', 'N1 は N2 です。', 'Giới thiệu tên, nghề nghiệp và quốc tịch. N1 là chủ đề; N2 là thông tin giới thiệu. は đọc là わ, です kết thúc câu khẳng định.\nHỏi tên: お名前は？; hỏi nghề nghiệp: お仕事は？. Có thể lược bỏ 私は khi đã rõ người nói. はじめまして dùng lần đầu gặp mặt; よろしくおねがいします là lời chào kết phần giới thiệu. Không thường giới thiệu tuổi khi mới gặp.'],
  ['N1 の N2 — N2 của / thuộc N1', 'N1 の N2', 'の nối hai danh từ, mang nghĩa của/thuộc. N1 đứng trước の; N2 là thành phần thuộc N1. Trong bài dùng để nói nơi làm việc hoặc quan hệ thuộc về.'],
  ['N1 は N2 じゃありません。 — Phủ định', 'N1 は N2 じゃありません。 / N1 は N2 ではありません。', 'Phủ nhận thông tin không chính xác. じゃありません là đuôi phủ định; ではありません lịch sự hơn. Có thể bổ sung thông tin đúng ở câu tiếp theo.'],
  ['N1 は ～ですか。 — Câu hỏi', 'N1 は N2 ですか。 / N1 は [Từ để hỏi] ですか。', 'か đặt cuối câu hỏi. Xác nhận: はい、そうです。; phủ nhận: いいえ、ちがいます。 Có thể nhắc lại thông tin hoặc đưa thông tin đúng.\nHỏi ai: だれ / lịch sự どなた. Hỏi tuổi: 何歳（なんさい）/ おいくつ. Không nên hỏi tuổi trong lần đầu gặp gỡ.'],
  ['N1 も ～です。 — N1 cũng là…', 'N1 も ～です。', 'Nói thông tin tương đồng. Thông tin sau も đã xuất hiện ở câu trước; thay は bằng も để diễn đạt cũng là.'],
].map(([title, pattern, explanationVi], i) => ({ key: `n5-l01-g-${i + 1}`, title, pattern, explanationVi, sortOrder: i, examples: [{ ...examples[i], sortOrder: 0 }] }))
const transcriptReferences = []
for (const track of ['cd1.1', 'cd1.2', 'cd1.3']) {
  const relative = `resource/knowledge/JLPT-N5/lessons/transcripts/lesson-01/${track}.context.json`
  const text = await readFile(path.join(root, relative), 'utf8')
  const { metadata } = JSON.parse(text)
  if (!metadata.canonical || metadata.status !== 'editorial-final') throw new Error('Canonical transcript metadata changed; review before use.')
  transcriptReferences.push({ path: relative, sha256: createHash('sha256').update(text).digest('hex'), track: metadata.track,
    status: metadata.status, audioVerified: metadata.audio_verified, humanVerified: metadata.human_verified })
}
const prepared = {
  formatVersion: 1, status: 'Draft', source: { path: relativeSource, sha256: createHash('sha256').update(source).digest('hex'), sourceStatus: 'draft-for-review',
    editorialNote: '47 rows from source tables; part of speech, whole-sentence readings and segment annotations are editorial additions. Five selected grammar examples/translations are checked verbatim against Markdown. Some entries intentionally have no example. Full PDF/content gate remains KOT-13.' },
  course: { slug: 'jlpt-n5', title: 'Tiếng Nhật N5', jlptLevel: 'N5', description: 'Khóa N5 — nội dung đang biên soạn từ học liệu được cung cấp.', sortOrder: 0 },
  lesson: { slug: 'bai-01-ten-cua-ban-la-gi', title: 'Bài 1: Tên của bạn là gì?', summary: 'Giới thiệu bản thân và chào hỏi cơ bản trong lần đầu gặp gỡ.', sortOrder: 1 },
  vocabulary, grammar, transcriptReferences,
}
const reviewPath = path.join(root, 'resource/knowledge/JLPT-N5/lessons/lesson-01.review.json')
if (existsSync(reviewPath)) {
  const review = JSON.parse(await readFile(reviewPath, 'utf8'))
  if (review.sourceSha256 !== prepared.source.sha256) throw new Error('Reviewed source changed; repeat editorial review before preparing content.')
  prepared.source.editorialReview = review
  prepared.source.editorialNote = 'KOT-13: selected vocabulary/grammar content visually compared with PDF pages 13–20; sentence readings and annotations reviewed editorially. See lesson-01.review.json. Audio and independent human verification remain false.'
  prepared.course.description = 'Tiếng Nhật N5: từ vựng và ngữ pháp, học tự do theo từng bài.'
  for (const word of vocabulary) word.usageNote = review.usageNotes[word.surface] ?? null
  const fallback = review.unannotatedExample
  if (!source.includes(fallback.sentenceJa) || !source.includes(fallback.translationVi)) throw new Error('Reviewed fallback no longer matches source.')
  grammar[0].examples.push({ ...fallback, sortOrder: 1, segments: [] })
  vocabulary.find(v => v.surface === '医者').examples.push({ ...fallback, sortOrder: 0, segments: [] })
}
const output = path.join(root, 'resource/knowledge/JLPT-N5/lessons/lesson-01.curriculum-draft.json')
await writeFile(output, JSON.stringify(prepared, null, 2) + '\n', 'utf8')
console.log(`Prepared ${vocabulary.length} vocabulary entries and ${grammar.length} grammar points as Draft; canonical transcript references retained. No database changes.`)
