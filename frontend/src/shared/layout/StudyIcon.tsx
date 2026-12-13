const paths = {
  home: 'm3 10 9-7 9 7M5 9v12h5v-7h4v7h5V9',
  book: 'M12 5C8 2 4 3 2 4v15c3-2 7-1 10 1 3-2 7-3 10-1V4c-2-1-6-2-10 1Zm0 0v15',
  kanji: 'M4 5h16M12 2v3M5 10h14l-7 5v7M7 18h10',
  review: 'M4 10a8 8 0 1 1 1 8M4 4v6h6',
  exam: 'M9 3h6v4H9ZM9 5H5v16h14V5h-4M8.5 14l2.5 2.5 5-5',
  listen: 'M4 14v-3a8 8 0 0 1 16 0v3M4 13H2v7h4v-7H4Zm16 0h2v7h-4v-7h2Z',
  spark: 'm12 2 3 7 7 3-7 3-3 7-3-7-7-3 7-3 3-7Z',
  user: 'M16 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM4 22v-3a8 8 0 0 1 16 0v3',
  edit: 'm15 4 5 5M3 21l5-1L21 7l-5-5L3 15v6Z',
  logout: 'M9 4H3v16h6m7-13 5 5-5 5M8 12h13',
} as const
export function StudyIcon({ name }: { name: keyof typeof paths }) {
  return <svg viewBox="0 0 24 24" width="23" height="23" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={paths[name]} /></svg>
}
