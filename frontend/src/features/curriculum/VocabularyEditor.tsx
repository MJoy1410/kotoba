import { useState } from 'react'
import { authSession } from '../auth/auth-session'
import { MutationDialog, EditorField } from './MutationDialog'
import { ExamplesEditor } from './ExamplesEditor'
import { exampleInput, assertExamples } from './content-types'
import type { VocabularyEntry } from './content-types'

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
    <EditorField label="Loại từ" name="partOfSpeech" value={entry?.partOfSpeech ?? 'Danh từ'} maxLength={40} />
    <div className="field"><label htmlFor="vocabulary-level">Trình độ</label><select id="vocabulary-level" name="jlptLevel" defaultValue={entry?.jlptLevel ?? 'N5'}><option>N5</option><option>N4</option></select></div>
    <EditorField label="Ghi chú cách dùng và nguồn (tùy chọn)" name="usageNote" value={entry?.usageNote ?? ''} maxLength={4000} multiline required={false} />
    <ExamplesEditor examples={examples} onChange={setExamples} vocabulary={vocabulary} />
  </MutationDialog>
}
