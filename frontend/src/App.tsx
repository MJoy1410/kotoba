import { lazy, Suspense } from 'react'
import { Navigate, Outlet, Route, Routes, useOutletContext } from 'react-router-dom'
import {
  AuthPage,
  GoogleCallbackPage,
  RequireAuth,
  SessionWait,
} from './features/auth/AuthPages'
import {
  AccountPage,
  MemberLayout,
} from './features/auth/MemberPages'
import { useAuth } from './features/auth/use-auth'
import './App.css'
import './features/auth/study-scene.css'
import { AdminUsersPage } from './features/admin/AdminUsersPage'
import { CurriculumAdminPage } from './features/curriculum/CurriculumAdminPage'
import { VocabularyAdminPage } from './features/curriculum/VocabularyAdminPage'
import { LessonContentAdminPage } from './features/curriculum/LessonContentAdminPage'
import { Brand } from './shared/ui/Brand'
import './shared/styles/components.css'
import './shared/layout/member-shell.css'
import { RouteFocus } from './shared/layout/RouteFocus'
import { LoadingState } from './shared/ui/Feedback'

const CoursesPage = lazy(() => import('./features/lessons/CoursesPage').then(m => ({ default: m.CoursesPage })))
const CourseLessonsPage = lazy(() => import('./features/lessons/CourseLessonsPage').then(m => ({ default: m.CourseLessonsPage })))
const LessonPage = lazy(() => import('./features/lessons/LessonPage').then(m => ({ default: m.LessonPage })))
const JlptPage = lazy(() => import('./features/jlpt/JlptPage').then(m => ({ default: m.JlptPage })))

const AiTutorPage = lazy(() => import('./features/ai/AiTutorPage').then(m => ({ default: m.AiTutorPage })))
const KaiwaPage = lazy(() => import('./features/ai/KaiwaPage').then(m => ({ default: m.KaiwaPage })))
const AiKeysPage = lazy(() => import('./features/ai/AiKeysPage').then(m => ({ default: m.AiKeysPage })))
const AiKnowledgeAdminPage = lazy(() => import('./features/ai/AiKnowledgeAdminPage').then(m => ({ default: m.AiKnowledgeAdminPage })))

const MediaAdminPage = lazy(() => import('./features/media/MediaAdminPage').then(m => ({ default: m.MediaAdminPage })))
const KanjiContentAdminPage = lazy(() => import('./features/kanji/KanjiContentAdminPage').then(m => ({ default: m.KanjiContentAdminPage })))
const KanjiAdminPage = lazy(() => import('./features/kanji/KanjiAdminPage').then(m => ({ default: m.KanjiAdminPage })))
const KanjiLessonsAdminPage = lazy(() => import('./features/kanji/KanjiLessonsAdminPage').then(m => ({ default: m.KanjiLessonsAdminPage })))
const KanjiCoursesPage = lazy(() => import('./features/kanji/KanjiLearningPages').then(m => ({ default: m.KanjiCoursesPage })))
const KanjiCoursePage = lazy(() => import('./features/kanji/KanjiLearningPages').then(m => ({ default: m.KanjiCoursePage })))
const KanjiLessonPage = lazy(() => import('./features/kanji/KanjiLearningPages').then(m => ({ default: m.KanjiLessonPage })))
const KanjiDetailPage = lazy(() => import('./features/kanji/KanjiLearningPages').then(m => ({ default: m.KanjiDetailPage })))

function LearningBoundary() {
  const context = useOutletContext()
  return <Suspense fallback={<LoadingState>Đang mở góc học tập…</LoadingState>}><Outlet context={context} /></Suspense>
}

function Home() {
  const auth = useAuth()
  if (auth.status === 'checking') return <SessionWait />
  return (
    <Navigate
      replace
      to={auth.status === 'authenticated' ? '/learn' : '/login'}
    />
  )
}

export default function App() {
  return (
    <>
      <RouteFocus />
      <a className="skip-link" href="#main">
        Đến nội dung chính
      </a>
      <Routes>
        <Route path="/" element={<Home />} />
        <Route path="/login" element={<AuthPage key="login" mode="login" />} />
        <Route
          path="/register"
          element={<AuthPage key="register" mode="register" />}
        />
        <Route path="/auth/callback" element={<GoogleCallbackPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<MemberLayout />}>
            <Route element={<LearningBoundary />}>
              <Route path="/learn" element={<CoursesPage />} />
              <Route path="/learn/kanji" element={<KanjiCoursesPage />} />
              <Route path="/learn/jlpt" element={<JlptPage />} />
              <Route path="/ai" element={<AiTutorPage />} />
              <Route path="/ai/kaiwa" element={<KaiwaPage />} />
              <Route path="/ai/keys" element={<AiKeysPage />} />
              <Route path="/admin/ai/knowledge" element={<AiKnowledgeAdminPage />} />
              <Route path="/learn/kanji/courses/:courseId" element={<KanjiCoursePage />} />
              <Route path="/learn/kanji/lessons/:lessonId" element={<KanjiLessonPage />} />
              <Route path="/learn/kanji/:kanjiId" element={<KanjiDetailPage />} />
              <Route path="/admin/lessons/:lessonId/media" element={<MediaAdminPage />} />
              <Route path="/admin/kanji-lessons/:lessonId/media" element={<MediaAdminPage kanji />} />
              <Route path="/admin/kanji" element={<KanjiAdminPage />} />
              <Route path="/admin/kanji-lessons/:lessonId/content" element={<KanjiContentAdminPage />} />
              <Route path="/admin/courses/:courseId/kanji-lessons" element={<KanjiLessonsAdminPage />} />
              <Route path="/learn/courses/:courseId" element={<CourseLessonsPage />} />
              <Route path="/learn/lessons/:lessonId" element={<LessonPage />} />
            </Route>
            <Route path="/account" element={<AccountPage />} />
            <Route path="/admin/users" element={<AdminUsersPage />} />
            <Route path="/admin/courses" element={<CurriculumAdminPage key="courses" />} />
            <Route path="/admin/courses/:courseId/lessons" element={<CurriculumAdminPage key="lessons" />} />
            <Route path="/admin/vocabulary" element={<VocabularyAdminPage />} />
            <Route path="/admin/lessons/:lessonId/content" element={<LessonContentAdminPage />} />
          </Route>
        </Route>
        <Route
          path="*"
          element={
            <div className="standalone">
              <Brand />
              <main id="main" tabIndex={-1}>
                <h1>Chưa tìm thấy trang này</h1>
                <p>Hãy quay lại góc học tập của bạn.</p>
                <a className="text-link" href="/">
                  Về Kotoba
                </a>
              </main>
            </div>
          }
        />
      </Routes>
    </>
  )
}
