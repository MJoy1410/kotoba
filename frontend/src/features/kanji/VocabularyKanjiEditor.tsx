import { useEffect, useState } from 'react'
import { authSession } from '../auth/auth-session'
import type { VocabularyEntry } from '../curriculum/content-types'
import { MutationDialog } from '../curriculum/MutationDialog'
import { Feedback, LoadingState } from '../../shared/ui/Feedback'
import { Button } from '../../shared/ui/Button'
import { KanjiPicker } from './KanjiPicker'
import { readWordKanji } from './types'
import type { Kanji, WordKanji } from './types'
import './kanji.css'

export function VocabularyKanjiEditor({ entry, onClose, onSaved, onUncertain }: { entry: VocabularyEntry; onClose: () => void; onSaved: () => void; onUncertain: () => void }) {
  const [result, setResult] = useState<{ data?: WordKanji; error?: string }>({})
  const [selected, setSelected] = useState<Kanji[]>([])
  const [retry, setRetry] = useState(0)
  useEffect(() => {
    let active = true
    void authSession.curriculumRequest(`admin/vocabulary/${entry.id}/kanji`).then(readWordKanji).then(data => { if (active) { setResult({ data }); setSelected(data.items) } })
      .catch(e => { if (active) setResult({ error: e instanceof Error ? e.message : 'Chưa tải được liên kết.' }) })
    return () => { active = false }
  }, [entry.id, retry])
  return <MutationDialog title={`Kanji trong ${entry.surface}`} onClose={onClose} onSaved={onSaved} onUncertain={onUncertain} onSave={() => {
    if (!result.data) throw new Error('Hãy tải được liên kết trước khi lưu.')
    return authSession.curriculumRequest(`admin/vocabulary/${entry.id}/kanji`, 'PUT', { version: result.data.version, kanjiIds: selected.map(k => k.id) })
  }}>
    {result.data ? <KanjiPicker selected={selected} onChange={setSelected} surface={entry.surface} /> : result.error ? <><Feedback kind="error">{result.error}</Feedback><Button onClick={() => { setResult({}); setRetry(x => x + 1) }}>Tải lại liên kết</Button></> : <LoadingState />}
  </MutationDialog>
}
