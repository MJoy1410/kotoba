import { useState } from 'react'
import { authSession } from '../auth/auth-session'
import { MutationDialog } from '../curriculum/MutationDialog'
import { KanjiPicker } from './KanjiPicker'
import type { Kanji, KanjiContent } from './types'

export function KanjiItemsEditor({ content, onClose, onSaved, onUncertain }: { content: KanjiContent; onClose: () => void; onSaved: () => void; onUncertain: () => void }) {
  const [selected, setSelected] = useState<Kanji[]>(() => content.items.map(i => i.entry))
  return <MutationDialog title={`Chữ trong ${content.lesson.title}`} onClose={onClose} onSaved={onSaved} onUncertain={onUncertain}
    onSave={() => authSession.curriculumRequest(`admin/kanji-lessons/${content.lesson.id}/items`, 'PUT', { version: content.lesson.version, items: selected.map((k, i) => ({ kanjiId: k.id, sortOrder: i })) })}>
    <KanjiPicker selected={selected} onChange={setSelected} />
  </MutationDialog>
}
