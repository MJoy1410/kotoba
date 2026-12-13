import { useState } from 'react'
import { authSession } from '../auth/auth-session'
import { MutationDialog, EditorField } from './MutationDialog'
import { ExamplesEditor } from './ExamplesEditor'
import { exampleInput, assertExamples } from './content-types'
import type { VocabularyEntry } from './content-types'
import { vocabularyTypeSuggestions } from './vocabulary-filters'
import { JLPT_LEVELS } from './jlpt-levels'

export function VocabularyEditor({ entry, vocabulary, onClose, onSaved, onUncertain }: { entry: VocabularyEntry | null; vocabulary: VocabularyEntry[]; onClose: () => void; onSaved: () => void; onUncertain: () => void }) {
  const [examples, setExamples] = useState(() => entry?.examples ?? [])
  return <MutationDialog title={entry ? `Sửa từ: ${entry.surface}` : 'Thêm từ vựng'} onClose={onClose} onSaved={onSaved} onUncertain={onUncertain}
    onSave={async data => {
      assertExamples(examples)
      return authSession.curriculumRequest(`admin/vocabulary${entry ? `/${entry.id}` : ''}`, entry ? 'PUT' : 'POST', {
        surface: data.get('surface'), reading: data.get('reading'), meaningVi: data.get('meaningVi'), partOfSpeech: data.get('partOfSpeech'),
        jlptLevel: data.get('jlptLevel'), usageNote: data.get('usageNote'), examples: exampleInput(examples), version: entry?.version,
      })
    }}>
    <EditorField label="Cách viết" name="surface" value={entry?.surface} maxLength={120} />
    <EditorField label="Kana" name="reading" value={entry?.reading} maxLength={200} />
    <EditorField label="Nghĩa tiếng Việt" name="meaningVi" value={entry?.meaningVi} maxLength={4000} multiline />
    <div className="field"><label htmlFor="vocabulary-part-of-speech">Loại từ</label><input id="vocabulary-part-of-speech" name="partOfSpeech" defaultValue={entry?.partOfSpeech ?? 'Danh từ'} required maxLength={40} list="vocabulary-type-suggestions" aria-describedby="vocabulary-type-hint" autoComplete="off" /><datalist id="vocabulary-type-suggestions">{vocabularyTypeSuggestions.map(type => <option key={type} value={type} />)}</datalist><p id="vocabulary-type-hint" className="field-hint">Ghi rõ nhóm 1/2/3 cho động từ hoặc đuôi い/な cho tính từ để lọc chính xác.</p></div>
    <div className="field"><label htmlFor="vocabulary-level">Trình độ</label><select id="vocabulary-level" name="jlptLevel" defaultValue={entry?.jlptLevel ?? 'N5'}>{JLPT_LEVELS.map(level => <option key={level}>{level}</option>)}</select></div>
    <EditorField label="Ghi chú cách dùng và nguồn (tùy chọn)" name="usageNote" value={entry?.usageNote ?? ''} maxLength={4000} multiline required={false} />
    <ExamplesEditor examples={examples} onChange={setExamples} vocabulary={vocabulary} />
  </MutationDialog>
}
