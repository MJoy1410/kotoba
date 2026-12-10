// Decorative scenery: real HTML controls and learning content stay outside the SVG.
export function StudyScene() {
  return <svg className="study-scenery" viewBox="0 0 420 190" fill="none" aria-hidden="true">
    <path d="M0 166c45-54 68-15 95-41 34-35 69 4 94-9 42-31 89 12 110 4 41-23 71-5 121 25v45H0Z" fill="#d3eae0" />
    <path d="m60 177 82-119 82 119" fill="#8ccbc2" /><path d="m116 96 26-38 26 38-16-6-10 9-10-9Z" fill="#fffdf7" />
    <path d="M253 118h109M265 104v75m85-75v75m-100-77h114m-119-15q61 14 125 0" stroke="#e96c56" strokeWidth="10" />
    <path d="M241 82q66 14 133 0" stroke="#6b5952" strokeWidth="7" strokeLinecap="round" />
    <path d="M293 42c17-17 30-7 41-18 16-16 36 5 43-11l43-8" stroke="#906b58" strokeWidth="5" />
    {[['318','34'],['351','19'],['386','18']].map(([cx, cy]) => <g key={cx} transform={`translate(${cx} ${cy})`} fill="#f6aaa4"><ellipse rx="6" ry="13" /><ellipse rx="6" ry="13" transform="rotate(60)" /><ellipse rx="6" ry="13" transform="rotate(120)" /><circle r="3" fill="#ffd470" /></g>)}
    <path d="M15 65h52a14 14 0 0 0-25-9 13 13 0 0 0-24 1A7 7 0 0 0 15 65Zm192-20h43a12 12 0 0 0-22-8c-7-9-17-4-17 2-6-1-9 6-4 6Z" fill="#fffdf7" />
  </svg>
}
