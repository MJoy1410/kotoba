export type WordType = 'all' | 'noun' | 'verb' | 'adjective' | 'other'

// Use authored labels only: the spelling of a Japanese word cannot determine its type.
export function vocabularyType(label: string): { type: Exclude<WordType, 'all'>; subtype: string } {
  const text = label.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replace(/đ/g, 'd').trim()
  if (/^danh tu(?:$|\W)/.test(text)) return { type: 'noun', subtype: '' }
  if (/^dong tu(?:$|\W)/.test(text)) {
    const group = text.match(/(?:nhom|loai)\s*([123]|iii|ii|i)(?=$|\W)/)?.[1]
    return { type: 'verb', subtype: group ? ({ i: '1', ii: '2', iii: '3' }[group] ?? group) : 'unspecified' }
  }
  if (/^tinh tu(?:$|\W)/.test(text)) {
    const ending = text.replace(/^tinh tu\s*(?:duoi\s*)?/, '').replace(/[()[\]]/g, '').trim()
    return { type: 'adjective', subtype: /^(na|な)(?=$|\W)/.test(ending) ? 'na' : /^(i|い)(?=$|\W)/.test(ending) ? 'i' : 'unspecified' }
  }
  return { type: 'other', subtype: '' }
}

export const vocabularyTypeSuggestions = ['Danh từ', 'Đại từ', 'Động từ nhóm 1', 'Động từ nhóm 2', 'Động từ nhóm 3', 'Tính từ đuôi い', 'Tính từ đuôi な', 'Trạng từ', 'Trợ từ', 'Hậu tố', 'Biểu thức']
